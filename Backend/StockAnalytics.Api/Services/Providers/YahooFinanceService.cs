using System.Globalization;
using System.Net;
using System.Text.Json;
using StockAnalytics.Api.Configuration;
using StockAnalytics.Api.Dtos;
using StockAnalytics.Api.Entities;

namespace StockAnalytics.Api.Services.Providers;

public class YahooFinanceService(
    IHttpClientFactory httpClientFactory,
    ILogger<YahooFinanceService> logger)
    : IHistoricalCandleProvider, ILiveQuoteProvider, IFundamentalsProvider
{
    private string? _crumb;
    private DateTime _crumbFetchedAt = DateTime.MinValue;
    private readonly SemaphoreSlim _crumbLock = new(1, 1);

    private static readonly string[] TimeseriesMetricTypes =
    [
        "annualTotalRevenue", "quarterlyTotalRevenue",
        "annualNetIncome", "quarterlyNetIncome",
        "annualEBITDA", "quarterlyEBITDA",
        "annualNormalizedEBITDA", "quarterlyNormalizedEBITDA",
        "annualOperatingIncome", "quarterlyOperatingIncome",
        "annualTotalDebt", "quarterlyTotalDebt",
        "annualCashAndCashEquivalents", "quarterlyCashAndCashEquivalents",
        "annualStockholdersEquity", "quarterlyStockholdersEquity",
        "annualTotalEquityGrossMinorityInterest", "quarterlyTotalEquityGrossMinorityInterest"
    ];

    public string ProviderName => "yahoo";
    public bool IsAvailable => true;
    public bool SupportsBatch => false;
    public bool CanHandle(Company company) => true;

    private HttpClient CreateClient() => httpClientFactory.CreateClient(AppConstants.HttpClients.YahooFinance);

    private async Task<HttpResponseMessage> GetWithRateLimitRetryAsync(HttpClient client, string url, CancellationToken ct)
    {
        var response = await client.GetAsync(url, ct);
        if (response.StatusCode == HttpStatusCode.TooManyRequests)
        {
            response.Dispose();
            logger.LogWarning("Yahoo Finance HTTP 429 – odczekuję 3 sekundy przed ponowieniem...");
            await Task.Delay(3000, ct);
            response = await client.GetAsync(url, ct);
        }
        return response;
    }

    public async Task<Dictionary<string, LiveQuoteFetchResult>> GetLiveQuotesAsync(
        IEnumerable<string> tickers, CancellationToken ct = default)
    {
        var results = new Dictionary<string, LiveQuoteFetchResult>(StringComparer.OrdinalIgnoreCase);

        foreach (var ticker in tickers)
        {
            var result = await GetSingleLiveQuoteAsync(ticker, ct);
            if (result is not null)
                results[ticker] = result;
        }

        return results;
    }

    private async Task<LiveQuoteFetchResult?> GetSingleLiveQuoteAsync(string ticker, CancellationToken ct)
    {
        try
        {
            var client = CreateClient();
            var url = $"https://query1.finance.yahoo.com/v8/finance/chart/{Uri.EscapeDataString(ticker)}?range=1d&interval=5m";

            using var response = await GetWithRateLimitRetryAsync(client, url, ct);
            if (!response.IsSuccessStatusCode)
                return null;

            using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            var chart = doc.RootElement.GetProperty("chart");
            if (!chart.TryGetProperty("result", out var result) || result.ValueKind != JsonValueKind.Array || result.GetArrayLength() == 0)
                return null;

            var item = result[0];
            var meta = item.GetProperty("meta");

            decimal currentPrice = GetDecimal(meta, "regularMarketPrice");
            decimal prevClose = GetDecimal(meta, "chartPreviousClose");
            if (prevClose <= 0) prevClose = GetDecimal(meta, "previousClose");
            decimal dayHigh = GetDecimal(meta, "regularMarketDayHigh");
            decimal dayLow = GetDecimal(meta, "regularMarketDayLow");
            long volume = GetLong(meta, "regularMarketVolume");
            long marketTimeUnix = GetLong(meta, "regularMarketTime");

            var timestampUtc = marketTimeUnix > 0
                ? DateTimeOffset.FromUnixTimeSeconds(marketTimeUnix).UtcDateTime
                : DateTime.UtcNow;

            var points = ParseIntradayPoints(item);
            decimal dayOpen = points.FirstOrDefault()?.Price ?? currentPrice;
            if (currentPrice <= 0 && points.Count > 0)
                currentPrice = points.Last().Price;

            var liveQuote = new LiveQuoteData(
                Ticker: ticker,
                CurrentPrice: currentPrice,
                PreviousClose: prevClose > 0 ? prevClose : currentPrice,
                DailyOpen: dayOpen,
                DailyHigh: dayHigh > 0 ? dayHigh : currentPrice,
                DailyLow: dayLow > 0 ? dayLow : currentPrice,
                DailyVolume: volume,
                TimestampUtc: timestampUtc
            );

            return new LiveQuoteFetchResult(liveQuote, points);
        }
        catch (Exception ex)
        {
            logger.LogWarning("Yahoo Finance (Live Quote) błąd dla {Ticker}: {Message}", ticker, ex.Message);
            return null;
        }
    }

    public async Task<List<CandleData>> GetHistoricalCandlesAsync(
        string ticker, int years = 5, CancellationToken ct = default)
    {
        var client = CreateClient();
        string[] rangesToTry = years >= 5
            ? [$"{years}y", "2y", "1y"]
            : [$"{years}y", "1y"];

        foreach (var range in rangesToTry)
        {
            var candles = await FetchYahooCandlesForRangeAsync(client, ticker, range, ct);
            if (candles.Count > 0)
                return candles;
        }

        return [];
    }

    private async Task<List<CandleData>> FetchYahooCandlesForRangeAsync(
        HttpClient client, string ticker, string range, CancellationToken ct)
    {
        var candles = new List<CandleData>();
        try
        {
            var url = $"https://query1.finance.yahoo.com/v8/finance/chart/{Uri.EscapeDataString(ticker)}?range={range}&interval=1d";

            using var response = await GetWithRateLimitRetryAsync(client, url, ct);
            if (!response.IsSuccessStatusCode)
                return candles;

            using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            var chart = doc.RootElement.GetProperty("chart");
            if (!chart.TryGetProperty("result", out var result) || result.ValueKind != JsonValueKind.Array || result.GetArrayLength() == 0)
                return candles;

            var item = result[0];
            if (!item.TryGetProperty("timestamp", out var timestamps) || timestamps.ValueKind != JsonValueKind.Array)
                return candles;

            if (!item.TryGetProperty("indicators", out var indicators) ||
                !indicators.TryGetProperty("quote", out var quoteArr) ||
                quoteArr.ValueKind != JsonValueKind.Array ||
                quoteArr.GetArrayLength() == 0)
                return candles;

            var quoteObj = quoteArr[0];
            if (!quoteObj.TryGetProperty("close", out var closes) || closes.ValueKind != JsonValueKind.Array)
                return candles;

            bool hasOpen = quoteObj.TryGetProperty("open", out var opens) && opens.ValueKind == JsonValueKind.Array;
            bool hasHigh = quoteObj.TryGetProperty("high", out var highs) && highs.ValueKind == JsonValueKind.Array;
            bool hasLow = quoteObj.TryGetProperty("low", out var lows) && lows.ValueKind == JsonValueKind.Array;
            bool hasVol = quoteObj.TryGetProperty("volume", out var volumes) && volumes.ValueKind == JsonValueKind.Array;

            int len = timestamps.GetArrayLength();
            for (int i = 0; i < len; i++)
            {
                if (i >= closes.GetArrayLength() || closes[i].ValueKind != JsonValueKind.Number) continue;

                decimal close = closes[i].GetDecimal();
                if (close <= 0) continue;

                decimal open = hasOpen && i < opens.GetArrayLength() && opens[i].ValueKind == JsonValueKind.Number ? opens[i].GetDecimal() : close;
                decimal high = hasHigh && i < highs.GetArrayLength() && highs[i].ValueKind == JsonValueKind.Number ? highs[i].GetDecimal() : close;
                decimal low = hasLow && i < lows.GetArrayLength() && lows[i].ValueKind == JsonValueKind.Number ? lows[i].GetDecimal() : close;
                long vol = hasVol && i < volumes.GetArrayLength() && volumes[i].ValueKind == JsonValueKind.Number ? volumes[i].GetInt64() : 0L;

                var date = DateOnly.FromDateTime(DateTimeOffset.FromUnixTimeSeconds(timestamps[i].GetInt64()).UtcDateTime);
                candles.Add(new CandleData(date, Math.Round(open, 4), Math.Round(high, 4), Math.Round(low, 4), Math.Round(close, 4), vol));
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning("Yahoo Finance (Historical Candles, range={Range}) błąd dla {Ticker}: {Message}", range, ticker, ex.Message);
        }

        return candles
            .GroupBy(c => c.Date)
            .Select(g => g.Last())
            .OrderBy(c => c.Date)
            .ToList();
    }

    public async Task<List<IntradayPointData>> GetRecentIntradayBackfillAsync(
        string ticker, CancellationToken ct = default)
    {
        try
        {
            var client = CreateClient();
            var url = $"https://query1.finance.yahoo.com/v8/finance/chart/{Uri.EscapeDataString(ticker)}?range=5d&interval=5m";

            using var response = await GetWithRateLimitRetryAsync(client, url, ct);
            if (!response.IsSuccessStatusCode)
                return [];

            using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            var chart = doc.RootElement.GetProperty("chart");
            if (!chart.TryGetProperty("result", out var result) || result.ValueKind != JsonValueKind.Array || result.GetArrayLength() == 0)
                return [];

            return ParseIntradayPoints(result[0]);
        }
        catch (Exception ex)
        {
            logger.LogWarning("Yahoo Finance (5d Intraday) błąd dla {Ticker}: {Message}", ticker, ex.Message);
            return [];
        }
    }

    public async Task<CompanyFundamentalsBundle?> GetFundamentalsAndReportsAsync(
        string ticker, CancellationToken ct = default)
    {
        try
        {
            var client = CreateClient();

            var reports = await FetchTimeseriesReportsAsync(client, ticker, ct);

            long shares = 0;
            decimal marketCap = 0;
            decimal? pe = null, pb = null, evEbitda = null, divYield = null;

            var crumb = await EnsureCrumbAsync(client, ct);
            var modules = "price,summaryDetail,defaultKeyStatistics";
            var crumbQuery = string.IsNullOrEmpty(crumb) ? "" : $"&crumb={Uri.EscapeDataString(crumb)}";
            var url = $"https://query2.finance.yahoo.com/v10/finance/quoteSummary/{Uri.EscapeDataString(ticker)}?modules={modules}{crumbQuery}";

            using var response = await GetWithRateLimitRetryAsync(client, url, ct);
            if (response.IsSuccessStatusCode)
            {
                using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
                var resultArr = doc.RootElement.GetProperty("quoteSummary").GetProperty("result");
                if (resultArr.ValueKind == JsonValueKind.Array && resultArr.GetArrayLength() > 0)
                {
                    var root = resultArr[0];
                    shares = GetRawLong(root, "defaultKeyStatistics", "sharesOutstanding");
                    marketCap = GetRawDecimal(root, "summaryDetail", "marketCap");
                    if (marketCap <= 0) marketCap = GetRawDecimal(root, "price", "marketCap");

                    pe = GetNullableRawDecimal(root, "summaryDetail", "trailingPE");
                    pb = GetNullableRawDecimal(root, "defaultKeyStatistics", "priceToBook");
                    evEbitda = GetNullableRawDecimal(root, "defaultKeyStatistics", "enterpriseToEbitda");
                    divYield = GetNullableRawDecimal(root, "summaryDetail", "dividendYield");
                    if (divYield.HasValue)
                        divYield = Math.Round(divYield.Value * 100m, 4);
                }
            }
            else
            {
                logger.LogWarning("Yahoo quoteSummary zwróciło {StatusCode} dla {Ticker}", response.StatusCode, ticker);
            }

            return new CompanyFundamentalsBundle(shares, marketCap, pe, pb, evEbitda, divYield, reports);
        }
        catch (Exception ex)
        {
            logger.LogWarning("Yahoo Finance (Fundamentals) błąd dla {Ticker}: {Message}", ticker, ex.Message);
            return null;
        }
    }

    private async Task<List<FinancialReportData>> FetchTimeseriesReportsAsync(
        HttpClient client, string ticker, CancellationToken ct)
    {
        var reports = new List<FinancialReportData>();
        try
        {
            long period1 = DateTimeOffset.UtcNow.AddYears(-5).ToUnixTimeSeconds();
            long period2 = DateTimeOffset.UtcNow.AddDays(1).ToUnixTimeSeconds();
            var typesParam = string.Join(",", TimeseriesMetricTypes);

            var url = $"https://query1.finance.yahoo.com/ws/fundamentals-timeseries/v1/finance/timeseries/{Uri.EscapeDataString(ticker)}?type={typesParam}&period1={period1}&period2={period2}";

            using var response = await GetWithRateLimitRetryAsync(client, url, ct);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Yahoo fundamentals-timeseries zwróciło {StatusCode} dla {Ticker}", response.StatusCode, ticker);
                return reports;
            }

            using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            if (!doc.RootElement.TryGetProperty("timeseries", out var tsObj) ||
                !tsObj.TryGetProperty("result", out var resultArr) ||
                resultArr.ValueKind != JsonValueKind.Array)
            {
                return reports;
            }

            var bucket = new Dictionary<(string PeriodType, DateOnly Date), Dictionary<string, decimal>>();

            foreach (var seriesItem in resultArr.EnumerateArray())
            {
                if (!seriesItem.TryGetProperty("meta", out var meta) ||
                    !meta.TryGetProperty("type", out var typeArr) ||
                    typeArr.ValueKind != JsonValueKind.Array ||
                    typeArr.GetArrayLength() == 0)
                {
                    continue;
                }

                string fullType = typeArr[0].GetString() ?? string.Empty;
                if (string.IsNullOrEmpty(fullType)) continue;

                string periodType;
                string metricName;

                if (fullType.StartsWith("annual", StringComparison.Ordinal))
                {
                    periodType = AppConstants.Periods.Annual;
                    metricName = fullType["annual".Length..];
                }
                else if (fullType.StartsWith("quarterly", StringComparison.Ordinal))
                {
                    periodType = AppConstants.Periods.Quarterly;
                    metricName = fullType["quarterly".Length..];
                }
                else
                {
                    continue;
                }

                if (!seriesItem.TryGetProperty(fullType, out var dataArr) || dataArr.ValueKind != JsonValueKind.Array)
                    continue;

                foreach (var point in dataArr.EnumerateArray())
                {
                    if (point.ValueKind != JsonValueKind.Object) continue;
                    if (!point.TryGetProperty("asOfDate", out var dateProp) ||
                        !DateOnly.TryParseExact(dateProp.GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var reportDate))
                    {
                        continue;
                    }

                    if (!point.TryGetProperty("reportedValue", out var valObj) ||
                        valObj.ValueKind != JsonValueKind.Object ||
                        !valObj.TryGetProperty("raw", out var rawProp) ||
                        rawProp.ValueKind != JsonValueKind.Number)
                    {
                        continue;
                    }

                    var key = (periodType, reportDate);
                    if (!bucket.TryGetValue(key, out var metrics))
                    {
                        metrics = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
                        bucket[key] = metrics;
                    }

                    metrics[metricName] = Math.Round(rawProp.GetDecimal(), 2);
                }
            }

            foreach (var ((periodType, reportDate), m) in bucket.OrderByDescending(x => x.Key.Date))
            {
                decimal revenue = m.GetValueOrDefault("TotalRevenue");
                decimal netIncome = m.GetValueOrDefault("NetIncome");
                decimal ebitda = m.TryGetValue("EBITDA", out var eb) && eb != 0m
                    ? eb
                    : m.TryGetValue("NormalizedEBITDA", out var neb) && neb != 0m
                        ? neb
                        : m.GetValueOrDefault("OperatingIncome");

                decimal totalDebt = m.GetValueOrDefault("TotalDebt");
                decimal cash = m.GetValueOrDefault("CashAndCashEquivalents");
                decimal equity = m.TryGetValue("StockholdersEquity", out var eq) && eq != 0m
                    ? eq
                    : m.GetValueOrDefault("TotalEquityGrossMinorityInterest");

                if (revenue == 0m && netIncome == 0m && equity == 0m && totalDebt == 0m)
                    continue;

                int? quarter = periodType == AppConstants.Periods.Quarterly
                    ? ((reportDate.Month - 1) / 3) + 1
                    : null;

                reports.Add(new FinancialReportData(
                    PeriodType: periodType,
                    FiscalYear: reportDate.Year,
                    FiscalQuarter: quarter,
                    ReportDate: reportDate,
                    Revenue: revenue,
                    NetIncome: netIncome,
                    Ebitda: ebitda,
                    TotalDebt: totalDebt,
                    CashAndEquiv: cash,
                    TotalEquity: equity
                ));
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning("Błąd parsowania fundamentals-timeseries dla {Ticker}: {Message}", ticker, ex.Message);
        }

        return reports;
    }

    private async Task<string?> EnsureCrumbAsync(HttpClient client, CancellationToken ct)
    {
        if (!string.IsNullOrEmpty(_crumb) && (DateTime.UtcNow - _crumbFetchedAt).TotalMinutes < 45)
            return _crumb;

        await _crumbLock.WaitAsync(ct);
        try
        {
            if (!string.IsNullOrEmpty(_crumb) && (DateTime.UtcNow - _crumbFetchedAt).TotalMinutes < 45)
                return _crumb;

            using var _ = await client.GetAsync("https://fc.yahoo.com", ct);
            using var crumbResp = await client.GetAsync("https://query1.finance.yahoo.com/v1/test/getcrumb", ct);
            if (crumbResp.IsSuccessStatusCode)
            {
                var crumbText = (await crumbResp.Content.ReadAsStringAsync(ct)).Trim();
                if (!string.IsNullOrWhiteSpace(crumbText) && !crumbText.Contains('<'))
                {
                    _crumb = crumbText;
                    _crumbFetchedAt = DateTime.UtcNow;
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogDebug("Nie udało się pobrać tokenu Crumb z Yahoo: {Message}", ex.Message);
        }
        finally
        {
            _crumbLock.Release();
        }

        return _crumb;
    }

    private static List<IntradayPointData> ParseIntradayPoints(JsonElement chartItem)
    {
        var points = new List<IntradayPointData>();
        if (!chartItem.TryGetProperty("timestamp", out var timestamps) || timestamps.ValueKind != JsonValueKind.Array)
            return points;

        if (!chartItem.TryGetProperty("indicators", out var indicators) ||
            !indicators.TryGetProperty("quote", out var quoteArr) ||
            quoteArr.ValueKind != JsonValueKind.Array ||
            quoteArr.GetArrayLength() == 0)
            return points;

        var quoteObj = quoteArr[0];
        if (!quoteObj.TryGetProperty("close", out var closes) || closes.ValueKind != JsonValueKind.Array)
            return points;

        bool hasVol = quoteObj.TryGetProperty("volume", out var volumes) && volumes.ValueKind == JsonValueKind.Array;

        int len = timestamps.GetArrayLength();
        for (int i = 0; i < len; i++)
        {
            if (i >= closes.GetArrayLength() || closes[i].ValueKind != JsonValueKind.Number) continue;
            decimal price = closes[i].GetDecimal();
            if (price <= 0) continue;

            long vol = hasVol && i < volumes.GetArrayLength() && volumes[i].ValueKind == JsonValueKind.Number ? volumes[i].GetInt64() : 0L;
            var dt = DateTimeOffset.FromUnixTimeSeconds(timestamps[i].GetInt64()).UtcDateTime;
            points.Add(new IntradayPointData(dt, Math.Round(price, 4), vol));
        }

        return points.GroupBy(p => p.TimestampUtc).Select(g => g.Last()).OrderBy(p => p.TimestampUtc).ToList();
    }

    private static decimal GetDecimal(JsonElement el, string prop) =>
        el.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.Number ? Math.Round(v.GetDecimal(), 4) : 0m;

    private static long GetLong(JsonElement el, string prop) =>
        el.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt64() : 0L;

    private static decimal GetRawValue(JsonElement el, string prop) =>
        el.TryGetProperty(prop, out var obj) && obj.ValueKind == JsonValueKind.Object &&
        obj.TryGetProperty("raw", out var raw) && raw.ValueKind == JsonValueKind.Number
            ? Math.Round(raw.GetDecimal(), 2)
            : 0m;

    private static decimal GetRawDecimal(JsonElement root, string module, string prop) =>
        root.TryGetProperty(module, out var mod) && mod.ValueKind == JsonValueKind.Object ? GetRawValue(mod, prop) : 0m;

    private static decimal? GetNullableRawDecimal(JsonElement root, string module, string prop) =>
        root.TryGetProperty(module, out var mod) && mod.ValueKind == JsonValueKind.Object &&
        mod.TryGetProperty(prop, out var obj) && obj.ValueKind == JsonValueKind.Object &&
        obj.TryGetProperty("raw", out var raw) && raw.ValueKind == JsonValueKind.Number
            ? Math.Round(raw.GetDecimal(), 4)
            : null;

    private static long GetRawLong(JsonElement root, string module, string prop) =>
        root.TryGetProperty(module, out var mod) && mod.ValueKind == JsonValueKind.Object &&
        mod.TryGetProperty(prop, out var obj) && obj.ValueKind == JsonValueKind.Object &&
        obj.TryGetProperty("raw", out var raw) && raw.ValueKind == JsonValueKind.Number
            ? raw.GetInt64()
            : 0L;
}