using System.Net;
using System.Text.Json;

namespace StockAnalytics.Api.Services;

public class YahooFinanceService
{
    private readonly ILogger<YahooFinanceService> _logger;
    private readonly HttpClient _httpClient;
    private readonly CookieContainer _cookieContainer = new();
    private string? _crumb;
    private DateTime _crumbFetchedAt = DateTime.MinValue;
    private readonly SemaphoreSlim _crumbLock = new(1, 1);

    public YahooFinanceService(ILogger<YahooFinanceService> logger)
    {
        _logger = logger;
        var handler = new HttpClientHandler
        {
            CookieContainer = _cookieContainer,
            UseCookies = true,
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
        };

        _httpClient = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(15)
        };
        _httpClient.DefaultRequestHeaders.Add("User-Agent",
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36");
        _httpClient.DefaultRequestHeaders.Add("Accept", "application/json,text/plain,*/*");
    }

    /// <summary>
    /// Pobiera bieżące notowanie spółki/indeksu oraz ostatnie punkty z dzisiejszej sesji.
    /// </summary>
    public async Task<(LiveQuoteData? Quote, List<IntradayPointData> TodayPoints)> GetLiveQuoteAndIntradayAsync(
        string ticker, CancellationToken ct = default)
    {
        try
        {
            var encoded = Uri.EscapeDataString(ticker);
            var url = $"https://query1.finance.yahoo.com/v8/finance/chart/{encoded}?range=1d&interval=5m";

            using var response = await _httpClient.GetAsync(url, ct);
            if (!response.IsSuccessStatusCode)
                return (null, []);

            using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            var result = doc.RootElement.GetProperty("chart").GetProperty("result");
            if (result.ValueKind != JsonValueKind.Array || result.GetArrayLength() == 0)
                return (null, []);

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

            return (liveQuote, points);
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Yahoo Finance (Live Quote) błąd dla {Ticker}: {Message}", ticker, ex.Message);
            return (null, []);
        }
    }

    /// <summary>
    /// Pobiera wieloletnie dzienne świece historyczne OHLCV (np. z 5 lat).
    /// </summary>
    public async Task<List<CandleData>> GetHistoricalCandlesAsync(
        string ticker, int years = 5, CancellationToken ct = default)
    {
        var candles = new List<CandleData>();
        try
        {
            var encoded = Uri.EscapeDataString(ticker);
            var url = $"https://query1.finance.yahoo.com/v8/finance/chart/{encoded}?range={years}y&interval=1d";

            using var response = await _httpClient.GetAsync(url, ct);
            if (!response.IsSuccessStatusCode)
                return candles;

            using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            var result = doc.RootElement.GetProperty("chart").GetProperty("result");
            if (result.ValueKind != JsonValueKind.Array || result.GetArrayLength() == 0)
                return candles;

            var item = result[0];
            if (!item.TryGetProperty("timestamp", out var timestamps) || timestamps.ValueKind != JsonValueKind.Array)
                return candles;

            var quoteObj = item.GetProperty("indicators").GetProperty("quote")[0];
            var opens = quoteObj.GetProperty("open");
            var highs = quoteObj.GetProperty("high");
            var lows = quoteObj.GetProperty("low");
            var closes = quoteObj.GetProperty("close");
            var volumes = quoteObj.GetProperty("volume");

            int len = timestamps.GetArrayLength();
            for (int i = 0; i < len; i++)
            {
                if (closes[i].ValueKind == JsonValueKind.Null)
                    continue;

                decimal close = closes[i].GetDecimal();
                if (close <= 0) continue;

                decimal open = opens[i].ValueKind != JsonValueKind.Null ? opens[i].GetDecimal() : close;
                decimal high = highs[i].ValueKind != JsonValueKind.Null ? highs[i].GetDecimal() : close;
                decimal low = lows[i].ValueKind != JsonValueKind.Null ? lows[i].GetDecimal() : close;
                long vol = volumes[i].ValueKind != JsonValueKind.Null ? volumes[i].GetInt64() : 0L;

                long unixSec = timestamps[i].GetInt64();
                var date = DateOnly.FromDateTime(DateTimeOffset.FromUnixTimeSeconds(unixSec).UtcDateTime);

                candles.Add(new CandleData(
                    Date: date,
                    Open: Math.Round(open, 4),
                    High: Math.Round(high, 4),
                    Low: Math.Round(low, 4),
                    Close: Math.Round(close, 4),
                    Volume: vol
                ));
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Yahoo Finance (Historical Candles) błąd dla {Ticker}: {Message}", ticker, ex.Message);
        }

        // Grupowanie po dacie na wypadek pojedynczych duplikatów sesyjnych w API
        return candles
            .GroupBy(c => c.Date)
            .Select(g => g.Last())
            .OrderBy(c => c.Date)
            .ToList();
    }

    /// <summary>
    /// Pobiera przebieg ostatnich 5 sesji w interwale 5-minutowym (do inicjalizacji tabeli IntradayQuotes).
    /// </summary>
    public async Task<List<IntradayPointData>> GetRecentIntradayBackfillAsync(
        string ticker, CancellationToken ct = default)
    {
        try
        {
            var encoded = Uri.EscapeDataString(ticker);
            var url = $"https://query1.finance.yahoo.com/v8/finance/chart/{encoded}?range=5d&interval=5m";

            using var response = await _httpClient.GetAsync(url, ct);
            if (!response.IsSuccessStatusCode)
                return [];

            using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            var result = doc.RootElement.GetProperty("chart").GetProperty("result");
            if (result.ValueKind != JsonValueKind.Array || result.GetArrayLength() == 0)
                return [];

            return ParseIntradayPoints(result[0]);
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Yahoo Finance (5d Intraday) błąd dla {Ticker}: {Message}", ticker, ex.Message);
            return [];
        }
    }

    /// <summary>
    /// Pobiera wskaźniki wyceny (C/Z, C/WK, EV/EBITDA, dywidenda) oraz kwartalne i roczne sprawozdania finansowe.
    /// </summary>
    public async Task<CompanyFundamentalsBundle?> GetFundamentalsAndReportsAsync(
        string ticker, CancellationToken ct = default)
    {
        try
        {
            var crumb = await EnsureCrumbAsync(ct);
            var encoded = Uri.EscapeDataString(ticker);
            var modules = "price,summaryDetail,defaultKeyStatistics,financialData,incomeStatementHistory,incomeStatementHistoryQuarterly,balanceSheetHistory,balanceSheetHistoryQuarterly";
            var crumbQuery = string.IsNullOrEmpty(crumb) ? "" : $"&crumb={Uri.EscapeDataString(crumb)}";
            var url = $"https://query2.finance.yahoo.com/v10/finance/quoteSummary/{encoded}?modules={modules}{crumbQuery}";

            using var response = await _httpClient.GetAsync(url, ct);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Yahoo quoteSummary zwróciło {StatusCode} dla {Ticker}", response.StatusCode, ticker);
                return null;
            }

            using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            var resultArr = doc.RootElement.GetProperty("quoteSummary").GetProperty("result");
            if (resultArr.ValueKind != JsonValueKind.Array || resultArr.GetArrayLength() == 0)
                return null;

            var root = resultArr[0];

            long shares = GetRawLong(root, "defaultKeyStatistics", "sharesOutstanding");
            decimal marketCap = GetRawDecimal(root, "summaryDetail", "marketCap");
            if (marketCap <= 0) marketCap = GetRawDecimal(root, "price", "marketCap");

            decimal? pe = GetNullableRawDecimal(root, "summaryDetail", "trailingPE");
            decimal? pb = GetNullableRawDecimal(root, "defaultKeyStatistics", "priceToBook");
            decimal? evEbitda = GetNullableRawDecimal(root, "defaultKeyStatistics", "enterpriseToEbitda");
            decimal? divYield = GetNullableRawDecimal(root, "summaryDetail", "dividendYield");
            if (divYield.HasValue)
                divYield = Math.Round(divYield.Value * 100m, 4); // konwersja z ułamka 0.035 na 3.50%

            var reports = new List<FinancialReportData>();
            ParseFinancialStatements(root, "incomeStatementHistoryQuarterly", "balanceSheetHistoryQuarterly", "Q", reports);
            ParseFinancialStatements(root, "incomeStatementHistory", "balanceSheetHistory", "FY", reports);

            return new CompanyFundamentalsBundle(
                SharesOutstanding: shares,
                MarketCap: marketCap,
                PeRatio: pe,
                PbRatio: pb,
                EvToEbitda: evEbitda,
                DividendYield: divYield,
                Reports: reports
            );
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Yahoo Finance (Fundamentals) błąd dla {Ticker}: {Message}", ticker, ex.Message);
            return null;
        }
    }

    private async Task<string?> EnsureCrumbAsync(CancellationToken ct)
    {
        if (!string.IsNullOrEmpty(_crumb) && (DateTime.UtcNow - _crumbFetchedAt).TotalMinutes < 45)
            return _crumb;

        await _crumbLock.WaitAsync(ct);
        try
        {
            if (!string.IsNullOrEmpty(_crumb) && (DateTime.UtcNow - _crumbFetchedAt).TotalMinutes < 45)
                return _crumb;

            // Krok 1: Pobranie ciasteczka sesyjnego Yahoo
            using var cookieResp = await _httpClient.GetAsync("https://fc.yahoo.com", ct);

            // Krok 2: Pobranie tokenu Crumb
            using var crumbResp = await _httpClient.GetAsync("https://query1.finance.yahoo.com/v1/test/getcrumb", ct);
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
            _logger.LogDebug("Nie udało się pobrać tokenu Crumb z Yahoo: {Message}", ex.Message);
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

        var quoteObj = chartItem.GetProperty("indicators").GetProperty("quote")[0];
        var closes = quoteObj.GetProperty("close");
        var volumes = quoteObj.GetProperty("volume");

        int len = timestamps.GetArrayLength();
        for (int i = 0; i < len; i++)
        {
            if (closes[i].ValueKind == JsonValueKind.Null)
                continue;

            decimal price = closes[i].GetDecimal();
            if (price <= 0) continue;

            long vol = volumes[i].ValueKind != JsonValueKind.Null ? volumes[i].GetInt64() : 0L;
            long unixSec = timestamps[i].GetInt64();
            var dt = DateTimeOffset.FromUnixTimeSeconds(unixSec).UtcDateTime;

            points.Add(new IntradayPointData(dt, Math.Round(price, 4), vol));
        }

        return points
            .GroupBy(p => p.TimestampUtc)
            .Select(g => g.Last())
            .OrderBy(p => p.TimestampUtc)
            .ToList();
    }

    private static void ParseFinancialStatements(
        JsonElement root,
        string incomeModule,
        string balanceModule,
        string periodType,
        List<FinancialReportData> targetList)
    {
        var incomeByDate = new Dictionary<DateOnly, JsonElement>();
        var balanceByDate = new Dictionary<DateOnly, JsonElement>();

        if (root.TryGetProperty(incomeModule, out var incMod) &&
            incMod.TryGetProperty("incomeStatementHistory", out var incArr) &&
            incArr.ValueKind == JsonValueKind.Array)
        {
            foreach (var el in incArr.EnumerateArray())
            {
                var date = ExtractStatementDate(el);
                if (date.HasValue) incomeByDate[date.Value] = el;
            }
        }

        if (root.TryGetProperty(balanceModule, out var balMod) &&
            balMod.TryGetProperty("balanceSheetStatements", out var balArr) &&
            balArr.ValueKind == JsonValueKind.Array)
        {
            foreach (var el in balArr.EnumerateArray())
            {
                var date = ExtractStatementDate(el);
                if (date.HasValue) balanceByDate[date.Value] = el;
            }
        }

        var allDates = incomeByDate.Keys.Union(balanceByDate.Keys).OrderByDescending(d => d).ToList();
        foreach (var reportDate in allDates)
        {
            incomeByDate.TryGetValue(reportDate, out var incEl);
            balanceByDate.TryGetValue(reportDate, out var balEl);

            decimal revenue = incEl.ValueKind == JsonValueKind.Object ? GetRawValue(incEl, "totalRevenue") : 0m;
            decimal netIncome = incEl.ValueKind == JsonValueKind.Object ? GetRawValue(incEl, "netIncome") : 0m;
            decimal ebit = incEl.ValueKind == JsonValueKind.Object ? GetRawValue(incEl, "ebit") : 0m;

            decimal cash = balEl.ValueKind == JsonValueKind.Object ? GetRawValue(balEl, "cash") : 0m;
            decimal shortDebt = balEl.ValueKind == JsonValueKind.Object ? GetRawValue(balEl, "shortLongTermDebt") : 0m;
            decimal longDebt = balEl.ValueKind == JsonValueKind.Object ? GetRawValue(balEl, "longTermDebt") : 0m;
            decimal equity = balEl.ValueKind == JsonValueKind.Object ? GetRawValue(balEl, "totalStockholderEquity") : 0m;

            if (revenue == 0m && netIncome == 0m && equity == 0m)
                continue;

            int? quarter = periodType == "Q" ? ((reportDate.Month - 1) / 3) + 1 : null;

            targetList.Add(new FinancialReportData(
                PeriodType: periodType,
                FiscalYear: reportDate.Year,
                FiscalQuarter: quarter,
                ReportDate: reportDate,
                Revenue: revenue,
                NetIncome: netIncome,
                Ebitda: ebit > 0 ? Math.Round(ebit * 1.15m, 2) : Math.Max(0m, netIncome),
                TotalDebt: shortDebt + longDebt,
                CashAndEquiv: cash,
                TotalEquity: equity
            ));
        }
    }

    private static DateOnly? ExtractStatementDate(JsonElement statementEl)
    {
        if (statementEl.TryGetProperty("endDate", out var endDateObj) &&
            endDateObj.TryGetProperty("raw", out var rawUnix) &&
            rawUnix.ValueKind == JsonValueKind.Number)
        {
            return DateOnly.FromDateTime(DateTimeOffset.FromUnixTimeSeconds(rawUnix.GetInt64()).UtcDateTime);
        }
        return null;
    }

    private static decimal GetDecimal(JsonElement el, string prop)
        => el.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.Number ? Math.Round(v.GetDecimal(), 4) : 0m;

    private static long GetLong(JsonElement el, string prop)
        => el.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt64() : 0L;

    private static decimal GetRawValue(JsonElement el, string prop)
        => el.TryGetProperty(prop, out var obj) && obj.ValueKind == JsonValueKind.Object &&
           obj.TryGetProperty("raw", out var raw) && raw.ValueKind == JsonValueKind.Number
            ? Math.Round(raw.GetDecimal(), 2)
            : 0m;

    private static decimal GetRawDecimal(JsonElement root, string module, string prop)
        => root.TryGetProperty(module, out var mod) && mod.ValueKind == JsonValueKind.Object
            ? GetRawValue(mod, prop)
            : 0m;

    private static decimal? GetNullableRawDecimal(JsonElement root, string module, string prop)
    {
        if (root.TryGetProperty(module, out var mod) && mod.ValueKind == JsonValueKind.Object &&
            mod.TryGetProperty(prop, out var obj) && obj.ValueKind == JsonValueKind.Object &&
            obj.TryGetProperty("raw", out var raw) && raw.ValueKind == JsonValueKind.Number)
        {
            return Math.Round(raw.GetDecimal(), 4);
        }
        return null;
    }

    private static long GetRawLong(JsonElement root, string module, string prop)
    {
        if (root.TryGetProperty(module, out var mod) && mod.ValueKind == JsonValueKind.Object &&
            mod.TryGetProperty(prop, out var obj) && obj.ValueKind == JsonValueKind.Object &&
            obj.TryGetProperty("raw", out var raw) && raw.ValueKind == JsonValueKind.Number)
        {
            return raw.GetInt64();
        }
        return 0L;
    }
}