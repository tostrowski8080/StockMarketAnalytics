using StockAnalytics.Api.Entities;

namespace StockAnalytics.Api.Services;

public record CompanyRiskMetrics(
    decimal Return1YPct,
    decimal VolatilityPct,
    decimal Beta,
    decimal MaxDrawdownPct
);

public static class RiskStatisticsCalculator
{
    /// <summary>
    /// Wylicza z 1-rocznych świec dziennych: stopę zwrotu 1Y, zmienność zannualizowaną,
    /// współczynnik Beta względem indeksu referencyjnego oraz Maximum Drawdown (MDD).
    /// </summary>
    public static CompanyRiskMetrics Calculate(
        IReadOnlyList<HistoricalCandle> stockCandles,
        IReadOnlyList<HistoricalCandle> benchmarkCandles)
    {
        if (stockCandles.Count < 5)
            return new CompanyRiskMetrics(0m, 0m, 1.00m, 0m);

        var ordered = stockCandles.OrderBy(c => c.Date).ToList();

        // 1. Roczna stopa zwrotu (1Y Return %)
        decimal firstClose = ordered.First().Close;
        decimal lastClose = ordered.Last().Close;
        decimal return1Y = firstClose > 0
            ? Math.Round(((lastClose - firstClose) / firstClose) * 100m, 2)
            : 0m;

        // 2. Maximum Drawdown (MDD %) - największy spadek od szczytu do kolejnego dołka
        decimal peak = ordered[0].Close;
        decimal maxDrawdown = 0m;

        foreach (var c in ordered)
        {
            if (c.Close > peak)
                peak = c.Close;

            if (peak > 0)
            {
                decimal dd = ((c.Close - peak) / peak) * 100m; // wartość ujemna lub 0
                if (dd < maxDrawdown)
                    maxDrawdown = dd;
            }
        }

        // 3. Dzienne stopy zwrotu spółki oraz zmienność historyczna (Odchylenie std * sqrt(252))
        var dailyReturns = new List<double>(ordered.Count - 1);
        var returnByDate = new Dictionary<DateOnly, double>();

        for (int i = 1; i < ordered.Count; i++)
        {
            if (ordered[i - 1].Close > 0)
            {
                double r = (double)((ordered[i].Close - ordered[i - 1].Close) / ordered[i - 1].Close);
                dailyReturns.Add(r);
                returnByDate[ordered[i].Date] = r;
            }
        }

        double volatilityAnnualized = 0.0;
        if (dailyReturns.Count > 2)
        {
            double avg = dailyReturns.Average();
            double sumSq = dailyReturns.Sum(r => (r - avg) * (r - avg));
            double stdDevDaily = Math.Sqrt(sumSq / (dailyReturns.Count - 1));
            volatilityAnnualized = stdDevDaily * Math.Sqrt(252.0) * 100.0;
        }

        // 4. Współczynnik Beta = Cov(R_stock, R_market) / Var(R_market)
        double beta = 1.0;
        if (benchmarkCandles.Count >= 5)
        {
            var benchOrdered = benchmarkCandles.OrderBy(c => c.Date).ToList();
            var pairs = new List<(double StockRet, double BenchRet)>();

            for (int i = 1; i < benchOrdered.Count; i++)
            {
                if (benchOrdered[i - 1].Close > 0 && returnByDate.TryGetValue(benchOrdered[i].Date, out double sRet))
                {
                    double bRet = (double)((benchOrdered[i].Close - benchOrdered[i - 1].Close) / benchOrdered[i - 1].Close);
                    pairs.Add((sRet, bRet));
                }
            }

            if (pairs.Count >= 10)
            {
                double avgS = pairs.Average(p => p.StockRet);
                double avgB = pairs.Average(p => p.BenchRet);

                double cov = 0.0;
                double varB = 0.0;

                foreach (var (s, b) in pairs)
                {
                    cov += (s - avgS) * (b - avgB);
                    varB += (b - avgB) * (b - avgB);
                }

                if (varB > 1e-10)
                {
                    beta = cov / varB;
                }
            }
        }

        return new CompanyRiskMetrics(
            Return1YPct: return1Y,
            VolatilityPct: Math.Round((decimal)volatilityAnnualized, 2),
            Beta: Math.Round((decimal)beta, 2),
            MaxDrawdownPct: Math.Round(maxDrawdown, 2)
        );
    }
}