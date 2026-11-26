using StockAnalytics.Api.Dtos;
using StockAnalytics.Api.Entities;

namespace StockAnalytics.Api.Services.Providers;

public interface IHistoricalCandleProvider
{
    string ProviderName { get; }
    bool IsAvailable { get; }
    bool CanHandle(Company company);
    Task<List<CandleData>> GetHistoricalCandlesAsync(string ticker, int years = 5, CancellationToken ct = default);
}

public interface ILiveQuoteProvider
{
    string ProviderName { get; }
    bool IsAvailable { get; }
    bool SupportsBatch { get; }
    bool CanHandle(Company company);
    Task<Dictionary<string, LiveQuoteFetchResult>> GetLiveQuotesAsync(
        IEnumerable<string> tickers, CancellationToken ct = default);
}

public interface IFundamentalsProvider
{
    Task<List<IntradayPointData>> GetRecentIntradayBackfillAsync(string ticker, CancellationToken ct = default);
    Task<CompanyFundamentalsBundle?> GetFundamentalsAndReportsAsync(string ticker, CancellationToken ct = default);
}