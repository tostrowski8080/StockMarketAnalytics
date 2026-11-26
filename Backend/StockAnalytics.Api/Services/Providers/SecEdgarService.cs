using System.Globalization;
using System.Text.Json;
using StockAnalytics.Api.Configuration;
using StockAnalytics.Api.Dtos;

namespace StockAnalytics.Api.Services.Providers;

public class SecEdgarService(
    IHttpClientFactory httpClientFactory,
    ILogger<SecEdgarService> logger)
{
    private Dictionary<string, string>? _tickerToCik;
    private readonly SemaphoreSlim _cikLock = new(1, 1);

    private static readonly string[] RevenueTags =
    [
        "RevenueFromContractWithCustomerExcludingAssessedTax",
        "Revenues",
        "SalesRevenueNet",
        "RevenueFromContractWithCustomerIncludingAssessedTax",
        "InterestAndDividendIncomeOperating"
    ];

    private static readonly string[] NetIncomeTags =
    [
        "NetIncomeLoss",
        "ProfitLoss"
    ];

    private static readonly string[] OperatingIncomeTags =
    [
        "OperatingIncomeLoss",
        "IncomeLossFromContinuingOperationsBeforeIncomeTaxesExtraordinaryItemsNoncontrollingInterest"
    ];

    private static readonly string[] DepreciationTags =
    [
        "DepreciationDepletionAndAmortization",
        "DepreciationAndAmortization",
        "Depreciation"
    ];

    private static readonly string[] EquityTags =
    [
        "StockholdersEquity",
        "StockholdersEquityIncludingPortionAttributableToNoncontrollingInterest"
    ];

    private static readonly string[] LongDebtTags =
    [
        "LongTermDebtAndCapitalLeaseObligations",
        "LongTermDebt",
        "LongTermDebtNoncurrent"
    ];

    private static readonly string[] ShortDebtTags =
    [
        "ShortTermBorrowings",
        "LongTermDebtCurrent",
        "DebtCurrent"
    ];

    private static readonly string[] CashTags =
    [
        "CashAndCashEquivalentsAtCarryingValue",
        "CashCashEquivalentsRestrictedCashAndRestrictedCashEquivalents"
    ];

    public async Task<List<FinancialReportData>> GetExtendedUsReportsAsync(string ticker, CancellationToken ct = default)
    {
        var results = new List<FinancialReportData>();
        if (ticker.EndsWith(".WA", StringComparison.OrdinalIgnoreCase) || ticker.StartsWith('^'))
            return results;

        try
        {
            var cik = await ResolveCikAsync(ticker, ct);
            if (cik is null)
                return results;

            var client = httpClientFactory.CreateClient(AppConstants.HttpClients.SecEdgar);
            var url = $"https://data.sec.gov/api/xbrl/companyfacts/CIK{cik}.json";

            using var response = await client.GetAsync(url, ct);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("SEC EDGAR zwrócił {StatusCode} dla {Ticker} (CIK {Cik})", response.StatusCode, ticker, cik);
                return results;
            }

            using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            if (!doc.RootElement.TryGetProperty("facts", out var facts) ||
                !facts.TryGetProperty("us-gaap", out var usGaap))
            {
                return results;
            }

            var minAnnualDate = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-8));
            var minQuarterDate = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-5));

            var fyRev = ExtractDurationSeries(usGaap, RevenueTags, isAnnual: true, minAnnualDate);
            var fyNet = ExtractDurationSeries(usGaap, NetIncomeTags, isAnnual: true, minAnnualDate);
            var fyOp = ExtractDurationSeries(usGaap, OperatingIncomeTags, isAnnual: true, minAnnualDate);
            var fyDa = ExtractDurationSeries(usGaap, DepreciationTags, isAnnual: true, minAnnualDate);
            var fyEq = ExtractInstantSeries(usGaap, EquityTags, annualOnly: true, minAnnualDate);
            var fyLongDebt = ExtractInstantSeries(usGaap, LongDebtTags, annualOnly: true, minAnnualDate);
            var fyShortDebt = ExtractInstantSeries(usGaap, ShortDebtTags, annualOnly: true, minAnnualDate);
            var fyCash = ExtractInstantSeries(usGaap, CashTags, annualOnly: true, minAnnualDate);

            foreach (var date in fyRev.Keys.Union(fyNet.Keys).OrderByDescending(d => d).Take(8))
            {
                decimal rev = fyRev.GetValueOrDefault(date);
                decimal net = fyNet.GetValueOrDefault(date);
                decimal op = fyOp.GetValueOrDefault(date);
                decimal da = fyDa.GetValueOrDefault(date);
                decimal ebitda = op != 0m ? op + da : 0m;
                decimal debt = fyLongDebt.GetValueOrDefault(date) + fyShortDebt.GetValueOrDefault(date);
                decimal cash = fyCash.GetValueOrDefault(date);
                decimal eq = fyEq.GetValueOrDefault(date);

                if (rev == 0m && net == 0m) continue;

                results.Add(new FinancialReportData(
                    AppConstants.Periods.Annual, date.Year, null, date,
                    rev, net, ebitda, debt, cash, eq));
            }

            var qRev = ExtractDurationSeries(usGaap, RevenueTags, isAnnual: false, minQuarterDate);
            var qNet = ExtractDurationSeries(usGaap, NetIncomeTags, isAnnual: false, minQuarterDate);
            var qOp = ExtractDurationSeries(usGaap, OperatingIncomeTags, isAnnual: false, minQuarterDate);
            var qDa = ExtractDurationSeries(usGaap, DepreciationTags, isAnnual: false, minQuarterDate);
            var qEq = ExtractInstantSeries(usGaap, EquityTags, annualOnly: false, minQuarterDate);
            var qLongDebt = ExtractInstantSeries(usGaap, LongDebtTags, annualOnly: false, minQuarterDate);
            var qShortDebt = ExtractInstantSeries(usGaap, ShortDebtTags, annualOnly: false, minQuarterDate);
            var qCash = ExtractInstantSeries(usGaap, CashTags, annualOnly: false, minQuarterDate);

            foreach (var date in qRev.Keys.Union(qNet.Keys).OrderByDescending(d => d).Take(20))
            {
                decimal rev = qRev.GetValueOrDefault(date);
                decimal net = qNet.GetValueOrDefault(date);
                decimal op = qOp.GetValueOrDefault(date);
                decimal da = qDa.GetValueOrDefault(date);
                decimal ebitda = op != 0m ? op + da : 0m;
                decimal debt = qLongDebt.GetValueOrDefault(date) + qShortDebt.GetValueOrDefault(date);
                decimal cash = qCash.GetValueOrDefault(date);
                decimal eq = qEq.GetValueOrDefault(date);

                if (rev == 0m && net == 0m) continue;

                int quarter = ((date.Month - 1) / 3) + 1;
                results.Add(new FinancialReportData(
                    AppConstants.Periods.Quarterly, date.Year, quarter, date,
                    rev, net, ebitda, debt, cash, eq));
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning("SEC EDGAR błąd przetwarzania dla {Ticker}: {Message}", ticker, ex.Message);
        }

        return results;
    }

    private async Task<string?> ResolveCikAsync(string ticker, CancellationToken ct)
    {
        if (_tickerToCik is null)
        {
            await _cikLock.WaitAsync(ct);
            try
            {
                if (_tickerToCik is null)
                {
                    var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    var client = httpClientFactory.CreateClient(AppConstants.HttpClients.SecEdgar);
                    using var resp = await client.GetAsync("https://www.sec.gov/files/company_tickers.json", ct);
                    if (resp.IsSuccessStatusCode)
                    {
                        using var doc = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
                        foreach (var prop in doc.RootElement.EnumerateObject())
                        {
                            var entry = prop.Value;
                            if (entry.TryGetProperty("ticker", out var tProp) &&
                                entry.TryGetProperty("cik_str", out var cProp))
                            {
                                var t = tProp.GetString();
                                if (!string.IsNullOrEmpty(t))
                                {
                                    long cikNum = cProp.ValueKind == JsonValueKind.Number
                                        ? cProp.GetInt64()
                                        : long.TryParse(cProp.GetString(), out var parsed) ? parsed : 0;
                                    if (cikNum > 0)
                                        map[t] = cikNum.ToString().PadLeft(10, '0');
                                }
                            }
                        }
                    }
                    _tickerToCik = map;
                }
            }
            finally
            {
                _cikLock.Release();
            }
        }

        return _tickerToCik.TryGetValue(ticker, out var cik) ? cik : null;
    }

    private static Dictionary<DateOnly, decimal> ExtractDurationSeries(
        JsonElement usGaap, string[] tagPriority, bool isAnnual, DateOnly minDate)
    {
        var bestByDate = new Dictionary<DateOnly, (DateOnly Filed, decimal Value)>();

        foreach (var tag in tagPriority.Reverse())
        {
            if (!TryGetUsdFacts(usGaap, tag, out var items)) continue;

            foreach (var item in items.EnumerateArray())
            {
                string form = item.TryGetProperty("form", out var fProp) ? fProp.GetString() ?? "" : "";
                if (isAnnual && form != "10-K") continue;
                if (!isAnnual && form != "10-Q" && form != "10-K") continue;

                if (!TryParseDate(item, "start", out var start) ||
                    !TryParseDate(item, "end", out var end) ||
                    !TryParseDate(item, "filed", out var filed) ||
                    end < minDate)
                    continue;

                int days = end.DayNumber - start.DayNumber;
                if (isAnnual && (days < 330 || days > 390)) continue;
                if (!isAnnual && (days < 70 || days > 110)) continue;

                if (!item.TryGetProperty("val", out var valProp) || valProp.ValueKind != JsonValueKind.Number)
                    continue;

                decimal val = Math.Round(valProp.GetDecimal(), 2);
                if (!bestByDate.TryGetValue(end, out var curr) || filed >= curr.Filed)
                {
                    bestByDate[end] = (filed, val);
                }
            }
        }

        return bestByDate.ToDictionary(kv => kv.Key, kv => kv.Value.Value);
    }

    private static Dictionary<DateOnly, decimal> ExtractInstantSeries(
        JsonElement usGaap, string[] tagPriority, bool annualOnly, DateOnly minDate)
    {
        var bestByDate = new Dictionary<DateOnly, (DateOnly Filed, decimal Value)>();

        foreach (var tag in tagPriority.Reverse())
        {
            if (!TryGetUsdFacts(usGaap, tag, out var items)) continue;

            foreach (var item in items.EnumerateArray())
            {
                string form = item.TryGetProperty("form", out var fProp) ? fProp.GetString() ?? "" : "";
                if (annualOnly && form != "10-K") continue;
                if (!annualOnly && form != "10-Q" && form != "10-K") continue;

                if (!TryParseDate(item, "end", out var end) ||
                    !TryParseDate(item, "filed", out var filed) ||
                    end < minDate)
                    continue;

                if (!item.TryGetProperty("val", out var valProp) || valProp.ValueKind != JsonValueKind.Number)
                    continue;

                decimal val = Math.Round(valProp.GetDecimal(), 2);
                if (!bestByDate.TryGetValue(end, out var curr) || filed >= curr.Filed)
                {
                    bestByDate[end] = (filed, val);
                }
            }
        }

        return bestByDate.ToDictionary(kv => kv.Key, kv => kv.Value.Value);
    }

    private static bool TryGetUsdFacts(JsonElement usGaap, string tag, out JsonElement usdArray)
    {
        usdArray = default;
        return usGaap.TryGetProperty(tag, out var tagObj) &&
               tagObj.TryGetProperty("units", out var units) &&
               units.TryGetProperty("USD", out usdArray) &&
               usdArray.ValueKind == JsonValueKind.Array;
    }

    private static bool TryParseDate(JsonElement obj, string prop, out DateOnly date)
    {
        date = default;
        return obj.TryGetProperty(prop, out var p) &&
               DateOnly.TryParseExact(p.GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
    }
}