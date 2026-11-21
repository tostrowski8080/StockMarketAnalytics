import { useEffect, useRef, useState } from 'react';
import { useParams, Link } from 'react-router-dom';
import {
  createChart,
  ColorType,
  CandlestickSeries,
  AreaSeries,
  HistogramSeries,
  type UTCTimestamp,
} from 'lightweight-charts';
import {
  ResponsiveContainer,
  BarChart,
  Bar,
  XAxis,
  YAxis,
  CartesianGrid,
  Tooltip,
  Legend,
} from 'recharts';
import {
  api,
  type CompanyProfileResponse,
  type ChartPoint,
  type FinancialReportItem,
  type Watchlist,
} from '../api';
import { useMarket } from '../context/MarketContext';

export default function CompanyProfilePage() {
  const { ticker } = useParams<{ ticker: string }>();
  const decodedTicker = decodeURIComponent(ticker || 'AAPL');

  const [profile, setProfile] = useState<CompanyProfileResponse | null>(null);
  const [chartData, setChartData] = useState<ChartPoint[]>([]);
  const [chartRange, setChartRange] = useState<string>('1y');
  const [chartType, setChartType] = useState<'Area' | 'Candlestick'>('Candlestick');

  const [financialPeriod, setFinancialPeriod] = useState<'Q' | 'FY'>('Q');
  const [financials, setFinancials] = useState<FinancialReportItem[]>([]);

  const [watchlists, setWatchlists] = useState<Watchlist[]>([]);
  const [watchMsg, setWatchMsg] = useState<string>('');

  const chartContainerRef = useRef<HTMLDivElement>(null);
  const { liveQuotes, token } = useMarket();

  useEffect(() => {
    api
      .get<CompanyProfileResponse>(`/companies/${encodeURIComponent(decodedTicker)}`)
      .then((res) => setProfile(res.data))
      .catch((err) => console.error('Błąd pobierania profilu spółki:', err));

    if (token) {
      api
        .get<Watchlist[]>('/watchlists')
        .then((res) => setWatchlists(res.data))
        .catch(() => {});
    }
  }, [decodedTicker, token]);

  useEffect(() => {
    api
      .get<ChartPoint[]>(`/companies/${encodeURIComponent(decodedTicker)}/chart?range=${chartRange}`)
      .then((res) => setChartData(res.data))
      .catch((err) => console.error('Błąd pobierania wykresu:', err));
  }, [decodedTicker, chartRange]);

  useEffect(() => {
    api
      .get<FinancialReportItem[]>(
        `/companies/${encodeURIComponent(decodedTicker)}/financials?period=${financialPeriod}`
      )
      .then((res) => setFinancials(res.data))
      .catch((err) => console.error('Błąd pobierania finansów:', err));
  }, [decodedTicker, financialPeriod]);

  // Renderowanie wykresu TradingView wraz z dolnym histogramem wolumenu
  useEffect(() => {
    if (!chartContainerRef.current || chartData.length === 0) return;

    const container = chartContainerRef.current;
    container.innerHTML = '';

    const chart = createChart(container, {
      width: container.clientWidth,
      height: 410,
      layout: {
        background: { type: ColorType.Solid, color: '#181b20' },
        textColor: '#adb5bd',
      },
      grid: {
        vertLines: { color: '#2b3035' },
        horzLines: { color: '#2b3035' },
      },
      timeScale: {
        timeVisible: chartRange === '1d' || chartRange === '5d',
        borderColor: '#495057',
      },
      rightPriceScale: {
        borderColor: '#495057',
        scaleMargins: {
          top: 0.08,
          bottom: 0.25, // miejsce na dole na histogram wolumenu
        },
      },
    });

    const isIntraday = chartRange === '1d' || chartRange === '5d';
    const effectiveType = isIntraday ? 'Area' : chartType;

    if (effectiveType === 'Candlestick') {
      const candleSeries = chart.addSeries(CandlestickSeries, {
        upColor: '#198754',
        downColor: '#dc3545',
        borderVisible: false,
        wickUpColor: '#198754',
        wickDownColor: '#dc3545',
      });

      candleSeries.setData(
        chartData.map((pt) => ({
          time: pt.unixTimestamp as UTCTimestamp,
          open: pt.open,
          high: pt.high,
          low: pt.low,
          close: pt.close,
        }))
      );
    } else {
      const areaSeries = chart.addSeries(AreaSeries, {
        lineColor: '#0dcaf0',
        topColor: 'rgba(13, 202, 240, 0.35)',
        bottomColor: 'rgba(13, 202, 240, 0.02)',
        lineWidth: 2,
      });

      areaSeries.setData(
        chartData.map((pt) => ({
          time: pt.unixTimestamp as UTCTimestamp,
          value: pt.close,
        }))
      );
    }

    // Dodanie dolnej serii Histogramu Wolumenu
    const volumeSeries = chart.addSeries(HistogramSeries, {
      priceFormat: { type: 'volume' },
      priceScaleId: '',
    });

    volumeSeries.priceScale().applyOptions({
      scaleMargins: {
        top: 0.78,
        bottom: 0,
      },
    });

    volumeSeries.setData(
      chartData.map((pt) => ({
        time: pt.unixTimestamp as UTCTimestamp,
        value: pt.volume,
        color: pt.close >= pt.open ? 'rgba(25, 135, 84, 0.45)' : 'rgba(220, 53, 69, 0.45)',
      }))
    );

    chart.timeScale().fitContent();

    const handleResize = () => {
      if (chartContainerRef.current) {
        chart.applyOptions({ width: chartContainerRef.current.clientWidth });
      }
    };

    window.addEventListener('resize', handleResize);
    return () => {
      window.removeEventListener('resize', handleResize);
      chart.remove();
    };
  }, [chartData, chartType, chartRange]);

  const handleAddToWatchlist = async (watchlistId: number) => {
    try {
      const res = await api.post(
        `/watchlists/${watchlistId}/items/${encodeURIComponent(decodedTicker)}`
      );
      setWatchMsg(res.data.message);
      setTimeout(() => setWatchMsg(''), 4000);
    } catch {
      setWatchMsg('Błąd dodawania do listy obserwowanych');
    }
  };

  if (!profile) {
    return <div className="text-center py-5 text-secondary">Ładowanie karty spółki {decodedTicker}...</div>;
  }

  const live = liveQuotes[profile.ticker];
  const currentPrice = live ? live.currentPrice : profile.currentPrice;
  const dailyChange = live ? live.dailyChangePct : profile.dailyChangePct;
  const dailyTurnover = live ? live.dailyTurnover : profile.dailyTurnover;
  const peRatio = live && live.peRatio ? live.peRatio : profile.peRatio;
  const isUp = dailyChange >= 0;

  const financialChartData = financials.map((f) => ({
    period: f.periodLabel,
    Przychody: Number((f.revenue / 1_000_000).toFixed(2)),
    ZyskNetto: Number((f.netIncome / 1_000_000).toFixed(2)),
    EBITDA: Number((f.ebitda / 1_000_000).toFixed(2)),
    Zadluzenie: Number((f.totalDebt / 1_000_000).toFixed(2)),
    KapitalWlasny: Number((f.totalEquity / 1_000_000).toFixed(2)),
  }));

  return (
    <div>
      {/* 1. Nagłówek Karty Spółki */}
      <div className="card bg-dark border-secondary text-light mb-4 shadow-sm">
        <div className="card-body">
          <div className="row align-items-center g-3">
            <div className="col-lg-6">
              <div className="d-flex align-items-center gap-2 mb-1">
                <span className="badge bg-primary fs-6">{profile.ticker}</span>
                <span className="badge bg-secondary">{profile.sector}</span>
                <span className="badge bg-dark border border-secondary">{profile.currency}</span>
              </div>
              <h3 className="fw-bold mb-1">{profile.name}</h3>
              <small className="text-secondary">
                Kapitalizacja:{' '}
                <strong className="text-light">
                  {profile.marketCap > 0
                    ? `${(profile.marketCap / 1_000_000_000).toFixed(2)} mld ${profile.currency}`
                    : '—'}
                </strong>{' '}
                | Obrót dziś:{' '}
                <strong className="text-info">
                  {(dailyTurnover / 1_000_000).toFixed(2)}M {profile.currency}
                </strong>
              </small>
            </div>

            <div className="col-lg-6 text-lg-end">
              <div className="d-inline-flex align-items-baseline gap-3">
                <span className="display-6 fw-bold">
                  {currentPrice.toFixed(2)}{' '}
                  <small className="fs-5 text-secondary">{profile.currency}</small>
                </span>
                <span className={`badge ${isUp ? 'bg-success' : 'bg-danger'} fs-5`}>
                  {isUp ? '+' : ''}
                  {dailyChange.toFixed(2)}% (1D)
                </span>
              </div>

              <div className="text-secondary small mt-2">
                Zakres dzienny:{' '}
                <strong className="text-light">
                  {profile.dailyLow.toFixed(2)} – {profile.dailyHigh.toFixed(2)}
                </strong>{' '}
                | Zakres 52W:{' '}
                <strong className="text-light">
                  {profile.low52Week.toFixed(2)} – {profile.high52Week.toFixed(2)}
                </strong>
              </div>

              <div className="mt-3 d-flex justify-content-lg-end gap-2 align-items-center">
                <Link
                  to={`/compare?tickers=${encodeURIComponent(profile.ticker)},AAPL,MSFT`}
                  className="btn btn-outline-info btn-sm"
                >
                  Porównaj na wykresie z innymi spółkami
                </Link>

                {token && watchlists.length > 0 && (
                  <button
                    className="btn btn-warning btn-sm fw-semibold"
                    type="button"
                    onClick={() => handleAddToWatchlist(watchlists[0].id)}
                  >
                    + Dodaj do obserwowanych ({watchlists[0].name})
                  </button>
                )}
                {watchMsg && <span className="badge bg-success">{watchMsg}</span>}
              </div>
            </div>
          </div>
        </div>
      </div>

      {/* 2. Wykres Notowań i Wolumenu (TradingView Lightweight Charts) */}
      <div className="card bg-dark border-secondary text-light mb-4">
        <div className="card-header border-secondary d-flex flex-wrap justify-content-between align-items-center gap-2">
          <span className="fw-bold">
            Interaktywny Wykres Notowań oraz Wolumenu Obrotu ({profile.ticker})
          </span>

          <div className="d-flex gap-3">
            <div className="btn-group btn-group-sm">
              <button
                className={`btn ${
                  chartType === 'Candlestick' ? 'btn-primary' : 'btn-outline-secondary text-light'
                }`}
                onClick={() => setChartType('Candlestick')}
                disabled={chartRange === '1d' || chartRange === '5d'}
              >
                Świecowy (OHLC + Wolumen)
              </button>
              <button
                className={`btn ${
                  chartType === 'Area' ? 'btn-primary' : 'btn-outline-secondary text-light'
                }`}
                onClick={() => setChartType('Area')}
              >
                Liniowy / Obszarowy (+ Wolumen)
              </button>
            </div>

            <div className="btn-group btn-group-sm">
              {['1d', '5d', '1m', '3m', '1y', '5y'].map((rng) => (
                <button
                  key={rng}
                  className={`btn ${
                    chartRange === rng ? 'btn-info text-dark fw-bold' : 'btn-outline-secondary text-light'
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
          <div ref={chartContainerRef} style={{ width: '100%', height: 410 }} />
        </div>
      </div>

      {/* 3. Wskaźniki Wyceny Rynkowej ORAZ Wyliczane Metryki Statystyczne i Ryzyka */}
      <div className="row g-4 mb-4">
        {!profile.isIndex && (
          <div className="col-lg-6">
            <h6 className="fw-bold mb-2">
              Wskaźniki Wyceny Rynkowej (Benchmark sektora:{' '}
              <span className="text-info">{profile.sector}</span>)
            </h6>
            <div className="row g-2">
              <div className="col-6">
                <div className="card bg-dark border-secondary text-light h-100">
                  <div className="card-body py-2">
                    <div className="text-secondary small">Wskaźnik C/Z (P/E)</div>
                    <div className="fs-4 fw-bold">{peRatio ? peRatio.toFixed(2) : 'N/A'}</div>
                    <div className="small text-secondary">
                      Sektor:{' '}
                      <strong className="text-info">
                        {profile.sectorBenchmark.avgPeRatio?.toFixed(2) ?? '—'}
                      </strong>
                    </div>
                  </div>
                </div>
              </div>
              <div className="col-6">
                <div className="card bg-dark border-secondary text-light h-100">
                  <div className="card-body py-2">
                    <div className="text-secondary small">Wskaźnik C/WK (P/BV)</div>
                    <div className="fs-4 fw-bold">
                      {profile.pbRatio ? profile.pbRatio.toFixed(2) : 'N/A'}
                    </div>
                    <div className="small text-secondary">
                      Sektor:{' '}
                      <strong className="text-info">
                        {profile.sectorBenchmark.avgPbRatio?.toFixed(2) ?? '—'}
                      </strong>
                    </div>
                  </div>
                </div>
              </div>
              <div className="col-6">
                <div className="card bg-dark border-secondary text-light h-100">
                  <div className="card-body py-2">
                    <div className="text-secondary small">EV / EBITDA</div>
                    <div className="fs-4 fw-bold">
                      {profile.evToEbitda ? profile.evToEbitda.toFixed(2) : 'N/A'}
                    </div>
                    <div className="small text-secondary">
                      Sektor:{' '}
                      <strong className="text-info">
                        {profile.sectorBenchmark.avgEvToEbitda?.toFixed(2) ?? '—'}
                      </strong>
                    </div>
                  </div>
                </div>
              </div>
              <div className="col-6">
                <div className="card bg-dark border-secondary text-light h-100">
                  <div className="card-body py-2">
                    <div className="text-secondary small">Stopa Dywidendy</div>
                    <div className="fs-4 fw-bold text-success">
                      {profile.dividendYield ? `${profile.dividendYield.toFixed(2)}%` : '0.00%'}
                    </div>
                    <div className="small text-secondary">
                      Sektor:{' '}
                      <strong className="text-info">
                        {profile.sectorBenchmark.avgDividendYield
                          ? `${profile.sectorBenchmark.avgDividendYield.toFixed(2)}%`
                          : '—'}
                      </strong>
                    </div>
                  </div>
                </div>
              </div>
            </div>
          </div>
        )}

        {/* Karta Metryk Statystycznych i Ryzyka (Zmienność, Beta, Maximum Drawdown, Zwrot 1Y) */}
        <div className={profile.isIndex ? 'col-12' : 'col-lg-6'}>
          <h6 className="fw-bold mb-2">
            Wyliczane Metryki Statystyczne i Miary Ryzyka (Horyzont 1Y względem{' '}
            <span className="text-warning">{profile.benchmarkTicker}</span>)
          </h6>
          <div className="row g-2">
            <div className="col-6">
              <div className="card bg-dark border-secondary text-light h-100">
                <div className="card-body py-2">
                  <div className="text-secondary small">Zmienność Historyczna (&sigma; roczna)</div>
                  <div className="fs-4 fw-bold text-warning">
                    {profile.volatilityPct.toFixed(2)}%
                  </div>
                  <div className="small text-secondary">Odch. std. zwrotów &times; &radic;252</div>
                </div>
              </div>
            </div>
            <div className="col-6">
              <div className="card bg-dark border-secondary text-light h-100">
                <div className="card-body py-2">
                  <div className="text-secondary small">Współczynnik Beta (&beta;)</div>
                  <div className="fs-4 fw-bold text-info">{profile.beta.toFixed(2)}</div>
                  <div className="small text-secondary">
                    Wrażliwość na wahania {profile.benchmarkTicker}
                  </div>
                </div>
              </div>
            </div>
            <div className="col-6">
              <div className="card bg-dark border-secondary text-light h-100">
                <div className="card-body py-2">
                  <div className="text-secondary small">Maksymalne Obsunięcie (Max Drawdown)</div>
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
                  <div className="text-secondary small">Roczna Stopa Zwrotu (1Y Return)</div>
                  <div
                    className={`fs-4 fw-bold ${
                      profile.return1YPct >= 0 ? 'text-success' : 'text-danger'
                    }`}
                  >
                    {profile.return1YPct > 0 ? '+' : ''}
                    {profile.return1YPct.toFixed(2)}%
                  </div>
                  <div className="small text-secondary">
                    Marża netto: {profile.netMarginPct !== null ? `${profile.netMarginPct}%` : '—'}
                  </div>
                </div>
              </div>
            </div>
          </div>
        </div>
      </div>

      {/* 4. Historyczne Sprawozdania Finansowe (Kwartalne Q vs Roczne FY) */}
      {!profile.isIndex && (
        <div className="card bg-dark border-secondary text-light">
          <div className="card-header border-secondary d-flex justify-content-between align-items-center">
            <span className="fw-bold">
              Historyczne Sprawozdania Finansowe (Przychody, Zysk Netto, Zadłużenie w mln{' '}
              {profile.currency})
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
            {financials.length === 0 ? (
              <div className="text-center py-4 text-secondary">
                Brak pobranych sprawozdań finansowych. Przejdź do zakładki Admin i pobierz dane
                historyczne.
              </div>
            ) : (
              <>
                <div className="row g-4 mb-4">
                  <div className="col-lg-6">
                    <h6 className="text-secondary small fw-semibold mb-2">
                      Przychody ze sprzedaży vs Zysk Netto vs EBITDA (mln {profile.currency})
                    </h6>
                    <div style={{ height: 280 }}>
                      <ResponsiveContainer width="100%" height="100%">
                        <BarChart data={financialChartData}>
                          <CartesianGrid strokeDasharray="3 3" stroke="#343a40" />
                          <XAxis dataKey="period" stroke="#adb5bd" />
                          <YAxis stroke="#adb5bd" />
                          <Tooltip
                            contentStyle={{
                              backgroundColor: '#212529',
                              borderColor: '#495057',
                              color: '#fff',
                            }}
                          />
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
                    <div style={{ height: 280 }}>
                      <ResponsiveContainer width="100%" height="100%">
                        <BarChart data={financialChartData}>
                          <CartesianGrid strokeDasharray="3 3" stroke="#343a40" />
                          <XAxis dataKey="period" stroke="#adb5bd" />
                          <YAxis stroke="#adb5bd" />
                          <Tooltip
                            contentStyle={{
                              backgroundColor: '#212529',
                              borderColor: '#495057',
                              color: '#fff',
                            }}
                          />
                          <Legend />
                          <Bar dataKey="Zadluzenie" name="Zadłużenie Całkowite" fill="#dc3545" />
                          <Bar dataKey="KapitalWlasny" name="Kapitał Własny" fill="#20c997" />
                        </BarChart>
                      </ResponsiveContainer>
                    </div>
                  </div>
                </div>

                <div className="table-responsive">
                  <table className="table table-dark table-hover table-sm align-middle mb-0">
                    <thead>
                      <tr className="text-secondary small">
                        <th>Okres</th>
                        <th>Data bilansu</th>
                        <th className="text-end">Przychody</th>
                        <th className="text-end">Dynamika r/r</th>
                        <th className="text-end">Zysk Netto</th>
                        <th className="text-end">Dynamika r/r</th>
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
                            {(rep.revenue / 1_000_000).toFixed(1)}M
                          </td>
                          <td
                            className={`text-end small ${
                              (rep.revenueYoYPct ?? 0) > 0
                                ? 'text-success'
                                : (rep.revenueYoYPct ?? 0) < 0
                                ? 'text-danger'
                                : 'text-secondary'
                            }`}
                          >
                            {rep.revenueYoYPct !== null
                              ? `${rep.revenueYoYPct > 0 ? '+' : ''}${rep.revenueYoYPct}%`
                              : '—'}
                          </td>
                          <td className="text-end fw-semibold">
                            {(rep.netIncome / 1_000_000).toFixed(1)}M
                          </td>
                          <td
                            className={`text-end small ${
                              (rep.netIncomeYoYPct ?? 0) > 0
                                ? 'text-success'
                                : (rep.netIncomeYoYPct ?? 0) < 0
                                ? 'text-danger'
                                : 'text-secondary'
                            }`}
                          >
                            {rep.netIncomeYoYPct !== null
                              ? `${rep.netIncomeYoYPct > 0 ? '+' : ''}${rep.netIncomeYoYPct}%`
                              : '—'}
                          </td>
                          <td className="text-end">{(rep.ebitda / 1_000_000).toFixed(1)}M</td>
                          <td className="text-end text-info">
                            {rep.netMarginPct !== null ? `${rep.netMarginPct}%` : '—'}
                          </td>
                          <td className="text-end text-warning">
                            {(rep.totalDebt / 1_000_000).toFixed(1)}M
                          </td>
                          <td className="text-end">
                            {rep.debtToEquityRatio !== null ? rep.debtToEquityRatio.toFixed(2) : '—'}
                          </td>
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