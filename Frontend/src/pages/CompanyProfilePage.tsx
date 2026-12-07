/* eslint-disable react-hooks/set-state-in-effect */
import { useEffect, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import {
  Bar,
  BarChart,
  CartesianGrid,
  Legend,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from 'recharts';
import { companiesApi } from '../api/companiesApi';
import { watchlistsApi } from '../api/watchlistsApi';
import { StockPriceChart } from '../components/charts/StockPriceChart';
import { PercentChange } from '../components/common/PercentChange';
import { PriceCell } from '../components/common/PriceCell';
import { StatusView } from '../components/common/StatusView';
import { DARK_TOOLTIP_STYLE } from '../constants/charts';
import { useAuth } from '../context/AuthContext';
import { useMarketStream } from '../context/MarketStreamContext';
import { useApiData } from '../hooks/useApiData';
import type { ChartPoint, CompanyProfileResponse, FinancialReportItem, Watchlist } from '../types';
import { formatCompactMoney, formatPrice, formatRatio, getApiErrorMessage } from '../utils/formatters';
import { CompanyQuickSearch } from '../components/company/CompanyQuickSearch';

export default function CompanyProfilePage() {
  const { ticker } = useParams<{ ticker: string }>();
  const decodedTicker = decodeURIComponent(ticker || 'AAPL');

  const [chartRange, setChartRange] = useState<string>('1y');
  const [chartType, setChartType] = useState<'Area' | 'Candlestick'>('Candlestick');
  const [financialPeriod, setFinancialPeriod] = useState<'Q' | 'FY'>('Q');

  const [watchlists, setWatchlists] = useState<Watchlist[]>([]);
  const [selectedWatchlistId, setSelectedWatchlistId] = useState<number>(0);
  const [watchMsg, setWatchMsg] = useState<string>('');

  const isIntradayRange = chartRange === '1d' || chartRange === '5d';
  const effectiveChartType = isIntradayRange ? 'Area' : chartType;

  const { token } = useAuth();
  const { liveQuotes } = useMarketStream();

  const {
    data: profile,
    loading: profileLoading,
    error: profileError,
    refetch: refetchProfile,
  } = useApiData<CompanyProfileResponse>(
    (signal) => companiesApi.getProfile(decodedTicker, signal),
    [decodedTicker]
  );


  const { data: chartData } = useApiData<ChartPoint[]>(
    (signal) => companiesApi.getChart(decodedTicker, chartRange, signal),
    [decodedTicker, chartRange]
  );

  const { data: financials } = useApiData<FinancialReportItem[]>(
    (signal) => companiesApi.getFinancials(decodedTicker, financialPeriod, signal),
    [decodedTicker, financialPeriod]
  );

  useEffect(() => {
    if (!token) {
      setWatchlists([]);
      return;
    }
    const controller = new AbortController();
    watchlistsApi
      .getAll(controller.signal)
      .then((lists) => {
        setWatchlists(lists);
        if (lists.length > 0) {
          setSelectedWatchlistId((prev) =>
            lists.some((l) => l.id === prev) ? prev : lists[0].id
          );
        }
      })
      .catch(() => {});
    return () => controller.abort();
  }, [token, decodedTicker]);

  const handleAddToWatchlist = async () => {
    if (!selectedWatchlistId) return;
    try {
      const res = await watchlistsApi.addCompany(selectedWatchlistId, decodedTicker);
      setWatchMsg(res.message);
      const updated = await watchlistsApi.getAll();
      setWatchlists(updated);
      window.setTimeout(() => setWatchMsg(''), 3500);
    } catch (err) {
      setWatchMsg(getApiErrorMessage(err));
    }
  };

  if (profileLoading && !profile) return <StatusView loading />;
  if (profileError && !profile) return <StatusView error={profileError} onRetry={refetchProfile} />;
  if (!profile) return null;

  const defaultComparePeers = ['AAPL', 'MSFT', 'NVDA'];
  const compareTickers = [
    profile.ticker,
    ...defaultComparePeers.filter((t) => t.toLowerCase() !== profile.ticker.toLowerCase()),
  ].slice(0, 3);

  const live = liveQuotes[profile.ticker];
  const currentPrice = live ? live.currentPrice : profile.currentPrice;
  const dailyChange = live ? live.dailyChangePct : profile.dailyChangePct;
  const dailyTurnover = live ? live.dailyTurnover : profile.dailyTurnover;
  const peRatio = live && live.peRatio ? live.peRatio : profile.peRatio;

  const selectedWatchlist = watchlists.find((w) => w.id === selectedWatchlistId);
  const alreadyInSelectedList = selectedWatchlist?.items.some(
    (i) => i.ticker.toLowerCase() === profile.ticker.toLowerCase()
  );

  const financialChartData = (financials ?? []).map((f) => ({
    period: f.periodLabel,
    Przychody: Number((f.revenue / 1_000_000).toFixed(2)),
    ZyskNetto: Number((f.netIncome / 1_000_000).toFixed(2)),
    EBITDA: Number((f.ebitda / 1_000_000).toFixed(2)),
    Zadluzenie: Number((f.totalDebt / 1_000_000).toFixed(2)),
    KapitalWlasny: Number((f.totalEquity / 1_000_000).toFixed(2)),
  }));

  return (
    <div>
      <div className="d-flex flex-wrap align-items-center justify-content-between gap-3 mb-3">
        <Link to="/company" className="btn btn-outline-secondary btn-sm text-light text-nowrap">
          &larr; Katalog spółek
        </Link>
        <div className="flex-grow-1" style={{ maxWidth: 520 }}>
          <CompanyQuickSearch currentTicker={profile.ticker} />
        </div>
      </div>
      <div className="card bg-dark border-secondary text-light mb-4 shadow-sm">
        <div className="card-body">
          <div className="row align-items-center g-3">
            <div className="col-lg-6">
              <div className="d-flex align-items-center gap-2 mb-1">
                <span className={`badge fs-6 ${profile.isIndex ? 'bg-warning text-dark' : 'bg-primary'}`}>
                  {profile.ticker}
                </span>
                <span className="badge bg-secondary">{profile.sector}</span>
                <span className="badge bg-dark border border-secondary">{profile.currency}</span>
              </div>
              <h3 className="fw-bold mb-1">{profile.name}</h3>
              <small className="text-secondary">
                Kapitalizacja:{' '}
                <strong className="text-light">
                  {formatCompactMoney(profile.marketCap, profile.currency)}
                </strong>{' '}
                | Obrót dziś:{' '}
                <strong className="text-info">
                  {formatCompactMoney(dailyTurnover, profile.currency)}
                </strong>
              </small>
            </div>

            <div className="col-lg-6 text-lg-end">
              <div className="d-inline-flex align-items-baseline gap-3">
                <span className="display-6 fw-bold">
                  <PriceCell price={currentPrice} />{' '}
                  <small className="fs-5 text-secondary">{profile.currency}</small>
                </span>
                <PercentChange value={dailyChange} badge className="fs-5" />
              </div>

              <div className="text-secondary small mt-2">
                Zakres dzienny:{' '}
                <strong className="text-light">
                  {formatPrice(profile.dailyLow)} – {formatPrice(profile.dailyHigh)}
                </strong>{' '}
                | Zakres 52W:{' '}
                <strong className="text-light">
                  {formatPrice(profile.low52Week)} – {formatPrice(profile.high52Week)}
                </strong>
              </div>

              <div className="mt-3 d-flex flex-wrap justify-content-lg-end gap-2 align-items-center">
                <Link
                  to={`/compare?tickers=${compareTickers.map(encodeURIComponent).join(',')}`}
                  className="btn btn-outline-info btn-sm"
                >
                  Porównaj na wykresie
                </Link>

                {token && watchlists.length > 0 && (
                  <div className="input-group input-group-sm" style={{ width: 'auto' }}>
                    {watchlists.length > 1 && (
                      <select
                        className="form-select bg-black text-light border-secondary"
                        value={selectedWatchlistId}
                        onChange={(e) => setSelectedWatchlistId(Number(e.target.value))}
                      >
                        {watchlists.map((wl) => (
                          <option key={wl.id} value={wl.id}>
                            {wl.name}
                          </option>
                        ))}
                      </select>
                    )}
                    <button
                      className={`btn fw-semibold ${
                        alreadyInSelectedList ? 'btn-outline-success' : 'btn-warning text-dark'
                      }`}
                      type="button"
                      disabled={alreadyInSelectedList}
                      onClick={handleAddToWatchlist}
                    >
                      {alreadyInSelectedList
                        ? '✓ Na liście'
                        : `+ Dodaj${watchlists.length === 1 ? ` (${watchlists[0].name})` : ''}`}
                    </button>
                  </div>
                )}
                {watchMsg && <span className="badge bg-success">{watchMsg}</span>}
              </div>
            </div>
          </div>
        </div>
      </div>

      <div className="card bg-dark border-secondary text-light mb-4">
        <div className="card-header border-secondary d-flex flex-wrap justify-content-between align-items-center gap-2">
          <span className="fw-bold">
            Wykres Notowań oraz Wolumenu Obrotu ({profile.ticker})
          </span>

          <div className="d-flex gap-3">
            <div className="btn-group btn-group-sm">
              <button
                className={`btn ${
                  effectiveChartType === 'Candlestick' ? 'btn-primary' : 'btn-outline-secondary text-light'
                }`}
                onClick={() => setChartType('Candlestick')}
                disabled={chartRange === '1d' || chartRange === '5d'}
              >
                Świecowy (OHLC + Wolumen)
              </button>
              <button
                className={`btn ${
                  effectiveChartType === 'Area' ? 'btn-primary' : 'btn-outline-secondary text-light'
                }`}
                onClick={() => setChartType('Area')}
              >
                Liniowy / Obszarowy
              </button>
            </div>

            <div className="btn-group btn-group-sm">
              {['1d', '5d', '1m', '3m', '1y', '5y'].map((rng) => (
                <button
                  key={rng}
                  className={`btn ${
                    chartRange === rng
                      ? 'btn-info text-dark fw-bold'
                      : 'btn-outline-secondary text-light'
                  }`}
                  onClick={() => setChartRange(rng)}
                >
                  {rng.toUpperCase()}
                </button>
              ))}
            </div>
          </div>
        </div>
        <div className="card-body">
          {chartData && chartData.length > 0 ? (
            <StockPriceChart data={chartData} chartType={chartType} range={chartRange} />
          ) : (
            <StatusView
              empty
              emptyMessage="Brak danych wykresu dla wybranego zakresu. Zsynchronizuj historię w panelu Admina."
            />
          )}
        </div>
      </div>

      <div className="row g-4 mb-4">
        {!profile.isIndex && (
          <div className="col-lg-6">
            <h6 className="fw-bold mb-2">
              Wskaźniki Wyceny Rynkowej (Benchmark sektora:{' '}
              <span className="text-info">{profile.sector}</span>)
            </h6>
            <div className="row g-2">
              <div className="col-6">
                <div
                  className="card bg-dark border-secondary text-light h-100"
                  title="Cena do Zysku (Price / Earnings TTM) – ile jednostek waluty rynek płaci za 1 jednostkę zysku netto."
                >
                  <div className="card-body py-2">
                    <div className="text-secondary small">Wskaźnik C/Z (P/E) &#9432;</div>
                    <div className="fs-4 fw-bold">{formatRatio(peRatio)}</div>
                    <div className="small text-secondary">
                      Sektor:{' '}
                      <strong className="text-info">
                        {formatRatio(profile.sectorBenchmark.avgPeRatio)}
                      </strong>
                    </div>
                  </div>
                </div>
              </div>
              <div className="col-6">
                <div
                  className="card bg-dark border-secondary text-light h-100"
                  title="Cena do Wartości Księgowej (Price / Book Value) – relacja kapitalizacji rynkowej do kapitału własnego spółki."
                >
                  <div className="card-body py-2">
                    <div className="text-secondary small">Wskaźnik C/WK (P/BV) &#9432;</div>
                    <div className="fs-4 fw-bold">{formatRatio(profile.pbRatio)}</div>
                    <div className="small text-secondary">
                      Sektor:{' '}
                      <strong className="text-info">
                        {formatRatio(profile.sectorBenchmark.avgPbRatio)}
                      </strong>
                    </div>
                  </div>
                </div>
              </div>
              <div className="col-6">
                <div
                  className="card bg-dark border-secondary text-light h-100"
                  title="Wartość Przedsiębiorstwa (Kapitalizacja + Dług - Gotówka) do wyniku operacyjnego EBITDA. Pozwala porównywać spółki o różnym zadłużeniu."
                >
                  <div className="card-body py-2">
                    <div className="text-secondary small">EV / EBITDA &#9432;</div>
                    <div className="fs-4 fw-bold">{formatRatio(profile.evToEbitda)}</div>
                    <div className="small text-secondary">
                      Sektor:{' '}
                      <strong className="text-info">
                        {formatRatio(profile.sectorBenchmark.avgEvToEbitda)}
                      </strong>
                    </div>
                  </div>
                </div>
              </div>
              <div className="col-6">
                <div
                  className="card bg-dark border-secondary text-light h-100"
                  title="Stopa Dywidendy (Dividend Yield) – procentowy stosunek rocznej dywidendy na akcję do bieżącego kursu."
                >
                  <div className="card-body py-2">
                    <div className="text-secondary small">Stopa Dywidendy &#9432;</div>
                    <div className="fs-4 fw-bold text-success">
                      {profile.dividendYield ? `${profile.dividendYield.toFixed(2)}%` : '0.00%'}
                    </div>
                    <div className="small text-secondary">
                      Sektor:{' '}
                      <strong className="text-info">
                        {formatRatio(profile.sectorBenchmark.avgDividendYield, '%')}
                      </strong>
                    </div>
                  </div>
                </div>
              </div>
            </div>
          </div>
        )}

        <div className={profile.isIndex ? 'col-12' : 'col-lg-6'}>
          <h6 className="fw-bold mb-2">
            Wyliczane Metryki Statystyczne i Miary Ryzyka (1Y względem{' '}
            <span className="text-warning">{profile.benchmarkTicker}</span>)
          </h6>
          <div className="row g-2">
            <div className="col-6">
              <div
                className="card bg-dark border-secondary text-light h-100"
                title="Zannualizowane odchylenie standardowe dziennych stóp zwrotu (pomnożone przez pierwiastek z 252 sesji). Wyższa wartość oznacza większe ryzyko cenowe."
              >
                <div className="card-body py-2">
                  <div className="text-secondary small">Zmienność Historyczna (&sigma;) &#9432;</div>
                  <div className="fs-4 fw-bold text-warning">
                    {profile.volatilityPct.toFixed(2)}%
                  </div>
                  <div className="small text-secondary">Odch. std. zwrotów &times; &radic;252</div>
                </div>
              </div>
            </div>
            <div className="col-6">
              <div
                className="card bg-dark border-secondary text-light h-100"
                title="Współczynnik Beta mierzy wrażliwość akcji na ruchy indeksu. Beta > 1 oznacza większą zmienność niż rynek, Beta < 1 mniejszą."
              >
                <div className="card-body py-2">
                  <div className="text-secondary small">Współczynnik Beta (&beta;) &#9432;</div>
                  <div className="fs-4 fw-bold text-info">{profile.beta.toFixed(2)}</div>
                  <div className="small text-secondary">
                    Wrażliwość na {profile.benchmarkTicker}
                  </div>
                </div>
              </div>
            </div>
            <div className="col-6">
              <div
                className="card bg-dark border-secondary text-light h-100"
                title="Maximum Drawdown (MDD) – największy procentowy spadek wartości inwestycji od lokalnego szczytu do kolejnego dołka w badanym roku."
              >
                <div className="card-body py-2">
                  <div className="text-secondary small">Maks. Obsunięcie (MDD) &#9432;</div>
                  <div className="fs-4 fw-bold text-danger">
                    {profile.maxDrawdownPct.toFixed(2)}%
                  </div>
                  <div className="small text-secondary">Największy spadek od szczytu (1Y)</div>
                </div>
              </div>
            </div>
            <div className="col-6">
              <div className="card bg-dark border-secondary text-light h-100">
                <div className="card-body py-2">
                  <div className="text-secondary small">Roczna Stopa Zwrotu (1Y)</div>
                  <div className="fs-4 fw-bold">
                    <PercentChange value={profile.return1YPct} />
                  </div>
                  <div className="small text-secondary">
                    Marża netto: {formatRatio(profile.netMarginPct, '%')}
                  </div>
                </div>
              </div>
            </div>
          </div>
        </div>
      </div>

      {!profile.isIndex && (
        <div className="card bg-dark border-secondary text-light">
          <div className="card-header border-secondary d-flex justify-content-between align-items-center">
            <span className="fw-bold">
              Historyczne Sprawozdania Finansowe (w mln {profile.currency})
            </span>

            <div className="btn-group btn-group-sm">
              <button
                className={`btn ${
                  financialPeriod === 'Q'
                    ? 'btn-info text-dark fw-bold'
                    : 'btn-outline-secondary text-light'
                }`}
                onClick={() => setFinancialPeriod('Q')}
              >
                Kwartalne (Q)
              </button>
              <button
                className={`btn ${
                  financialPeriod === 'FY'
                    ? 'btn-info text-dark fw-bold'
                    : 'btn-outline-secondary text-light'
                }`}
                onClick={() => setFinancialPeriod('FY')}
              >
                Roczne (FY)
              </button>
            </div>
          </div>

          <div className="card-body">
            {!financials || financials.length === 0 ? (
              <StatusView
                empty
                emptyMessage="Brak pobranych sprawozdań finansowych. Zsynchronizuj historię w panelu Admina."
              />
            ) : (
              <>
                <div className="row g-4 mb-4">
                  <div className="col-lg-6">
                    <h6 className="text-secondary small fw-semibold mb-2">
                      Przychody vs Zysk Netto vs EBITDA (mln {profile.currency})
                    </h6>
                    <div style={{ height: 270 }}>
                      <ResponsiveContainer width="100%" height="100%">
                        <BarChart data={financialChartData}>
                          <CartesianGrid strokeDasharray="3 3" stroke="#343a40" />
                          <XAxis dataKey="period" stroke="#adb5bd" />
                          <YAxis stroke="#adb5bd" />
                          <Tooltip contentStyle={DARK_TOOLTIP_STYLE} />
                          <Legend />
                          <Bar dataKey="Przychody" fill="#0d6efd" />
                          <Bar dataKey="EBITDA" fill="#ffc107" />
                          <Bar dataKey="ZyskNetto" name="Zysk Netto" fill="#198754" />
                        </BarChart>
                      </ResponsiveContainer>
                    </div>
                  </div>

                  <div className="col-lg-6">
                    <h6 className="text-secondary small fw-semibold mb-2">
                      Poziom Zadłużenia vs Kapitał Własny (mln {profile.currency})
                    </h6>
                    <div style={{ height: 270 }}>
                      <ResponsiveContainer width="100%" height="100%">
                        <BarChart data={financialChartData}>
                          <CartesianGrid strokeDasharray="3 3" stroke="#343a40" />
                          <XAxis dataKey="period" stroke="#adb5bd" />
                          <YAxis stroke="#adb5bd" />
                          <Tooltip contentStyle={DARK_TOOLTIP_STYLE} />
                          <Legend />
                          <Bar dataKey="Zadluzenie" name="Zadłużenie Całkowite" fill="#dc3545" />
                          <Bar dataKey="KapitalWlasny" name="Kapitał Własny" fill="#20c997" />
                        </BarChart>
                      </ResponsiveContainer>
                    </div>
                  </div>
                </div>

                <div className="table-responsive">
                  <table className="table table-dark table-hover table-sm table-compact align-middle mb-0 w-100">
                    <thead>
                      <tr className="text-secondary small">
                        <th>Okres</th>
                        <th>Data bilansu</th>
                        <th className="text-end">Przychody</th>
                        <th className="text-end">Przychody r/r</th>
                        <th className="text-end">Zysk Netto</th>
                        <th className="text-end">Zysk r/r</th>
                        <th className="text-end">EBITDA</th>
                        <th className="text-end">Marża Netto</th>
                        <th className="text-end">Zadłużenie</th>
                        <th className="text-end">Dług / Kapitał</th>
                      </tr>
                    </thead>
                    <tbody>
                      {[...financials].reverse().map((rep) => (
                        <tr key={rep.periodLabel}>
                          <td className="fw-bold">{rep.periodLabel}</td>
                          <td className="text-secondary small">{rep.reportDate}</td>
                          <td className="text-end fw-semibold">
                            {formatCompactMoney(rep.revenue)}
                          </td>
                          <td className="text-end small">
                            <PercentChange value={rep.revenueYoYPct} />
                          </td>
                          <td className="text-end fw-semibold">
                            {formatCompactMoney(rep.netIncome)}
                          </td>
                          <td className="text-end small">
                            <PercentChange value={rep.netIncomeYoYPct} />
                          </td>
                          <td className="text-end">{formatCompactMoney(rep.ebitda)}</td>
                          <td className="text-end text-info">
                            {formatRatio(rep.netMarginPct, '%')}
                          </td>
                          <td className="text-end text-warning">
                            {formatCompactMoney(rep.totalDebt)}
                          </td>
                          <td className="text-end">{formatRatio(rep.debtToEquityRatio)}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              </>
            )}
          </div>
        </div>
      )}
    </div>
  );
}