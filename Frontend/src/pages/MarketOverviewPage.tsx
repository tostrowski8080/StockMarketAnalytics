import { useState } from 'react';
import { Link } from 'react-router-dom';
import {
  Area,
  AreaChart,
  Bar,
  BarChart,
  CartesianGrid,
  Cell,
  Legend,
  Pie,
  PieChart,
  ReferenceLine,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from 'recharts';
import { marketApi } from '../api/marketApi';
import { PercentChange } from '../components/common/PercentChange';
import { PriceCell } from '../components/common/PriceCell';
import { StatusView } from '../components/common/StatusView';
import { TickerBadge } from '../components/common/TickerBadge';
import { DARK_TOOLTIP_STYLE, SECTOR_COLORS } from '../constants/charts';
import { useMarketStream } from '../context/MarketStreamContext';
import { useApiData } from '../hooks/useApiData';
import type { MarketOverviewResponse } from '../types';
import { formatCompactMoney, formatPrice, formatRatio } from '../utils/formatters';

export default function MarketOverviewPage() {
  const { data, loading, error, refetch } = useApiData<MarketOverviewResponse>(
    (signal) => marketApi.getOverview(signal),
    [],
    20000
  );
  const { liveQuotes } = useMarketStream();
  const [sectorChartMarket, setSectorChartMarket] = useState<'USD' | 'PLN'>('USD');

  if (loading && !data) return <StatusView loading />;
  if (error && !data) return <StatusView error={error} onRetry={refetch} />;
  if (!data) return null;

  const { breadth } = data;
  const total = Math.max(1, breadth.totalCompanies);
  const advPct = (breadth.advancing / total) * 100;
  const uncPct = (breadth.unchanged / total) * 100;
  const decPct = (breadth.declining / total) * 100;

  const activeSectorBarData =
    sectorChartMarket === 'USD' ? data.sectorTurnoverUsd : data.sectorTurnoverPln;

  return (
    <div>
      <div className="d-flex justify-content-between align-items-center mb-3">
        <h4 className="mb-0 fw-bold">Market Dashboard</h4>
        <span className="text-secondary small">
          Kliknij dowolny indeks lub spółkę, aby otworzyć pełną kartę analityczną
        </span>
      </div>

      <div className="row g-3 mb-4">
        {data.indices.map((idx) => {
          const live = liveQuotes[idx.ticker];
          const price = live ? live.currentPrice : idx.currentPrice;
          const change = live ? live.dailyChangePct : idx.dailyChangePct;
          const strokeColor = change >= 0 ? '#198754' : '#dc3545';

          return (
            <div className="col-md-6 col-xl-3" key={idx.ticker}>
              <Link
                to={`/company/${encodeURIComponent(idx.ticker)}`}
                className="text-decoration-none"
              >
                <div className="card bg-dark border-secondary text-light h-100 shadow-sm">
                  <div className="card-body">
                    <div className="d-flex justify-content-between align-items-start mb-1">
                      <div>
                        <span className="badge bg-warning text-dark me-2">{idx.ticker}</span>
                        <div className="fw-semibold mt-1">{idx.name}</div>
                      </div>
                      <PercentChange value={change} badge className="fs-6" />
                    </div>

                    <div className="fs-4 fw-bold my-2">
                      <PriceCell price={price} />{' '}
                      <small className="fs-6 text-secondary">{idx.currency}</small>
                    </div>

                    <div style={{ height: 65 }}>
                      <ResponsiveContainer width="100%" height="100%">
                        <AreaChart data={idx.sparkline}>
                          <Area
                            type="monotone"
                            dataKey="price"
                            stroke={strokeColor}
                            fill={strokeColor}
                            fillOpacity={0.2}
                            strokeWidth={2}
                            isAnimationActive={false}
                          />
                        </AreaChart>
                      </ResponsiveContainer>
                    </div>

                    <div className="d-flex justify-content-between text-secondary small mt-2">
                      <span>Min: {formatPrice(idx.dailyLow)}</span>
                      <span>Max: {formatPrice(idx.dailyHigh)}</span>
                    </div>
                  </div>
                </div>
              </Link>
            </div>
          );
        })}
      </div>

      <div className="card bg-dark border-secondary text-light mb-4">
        <div className="card-body">
          <div className="d-flex justify-content-between align-items-center mb-2">
            <h6 className="mb-0 fw-semibold">
              Rozkład zmian wszystkich monitorowanych spółek
            </h6>
            <div className="small">
              <span className="text-success fw-bold me-3">Wzrosty: {breadth.advancing}</span>
              <span className="text-secondary me-3">Bez zmian: {breadth.unchanged}</span>
              <span className="text-danger fw-bold">Spadki: {breadth.declining}</span>
            </div>
          </div>
          <div className="progress bg-secondary" style={{ height: 14 }}>
            <div className="progress-bar bg-success" style={{ width: `${advPct}%` }} />
            <div className="progress-bar bg-secondary" style={{ width: `${uncPct}%` }} />
            <div className="progress-bar bg-danger" style={{ width: `${decPct}%` }} />
          </div>
        </div>
      </div>

      <div className="card bg-dark border-secondary text-light mb-4">
        <div className="card-header border-secondary d-flex flex-wrap justify-content-between align-items-center gap-2">
          <span className="fw-bold">
            Kondycja Sektorów Gospodarki
          </span>
          <div className="btn-group btn-group-sm">
            <button
              className={`btn ${
                sectorChartMarket === 'USD'
                  ? 'btn-info text-dark fw-bold'
                  : 'btn-outline-secondary text-light'
              }`}
              onClick={() => setSectorChartMarket('USD')}
            >
              Wykres: USA (USD)
            </button>
            <button
              className={`btn ${
                sectorChartMarket === 'PLN'
                  ? 'btn-info text-dark fw-bold'
                  : 'btn-outline-secondary text-light'
              }`}
              onClick={() => setSectorChartMarket('PLN')}
            >
              Wykres: Polska GPW (PLN)
            </button>
          </div>
        </div>
        <div className="card-body">
          <div className="row g-4 align-items-center">
            <div className="col-lg-6">
              <h6 className="text-secondary small mb-2">
                Średnia dzienna zmiana procentowa wg sektora (
                {sectorChartMarket === 'USD' ? 'Rynek USA' : 'Polska GPW'})
              </h6>
              <div style={{ height: 230 }}>
                <ResponsiveContainer width="100%" height="100%">
                  <BarChart data={activeSectorBarData} layout="vertical">
                    <CartesianGrid strokeDasharray="3 3" stroke="#343a40" />
                    <XAxis type="number" stroke="#adb5bd" unit="%" />
                    <YAxis type="category" dataKey="sector" stroke="#adb5bd" width={150} />
                    <ReferenceLine x={0} stroke="#6c757d" />
                    <Tooltip
                      formatter={(val) => {
                        const num = Number(val ?? 0);
                        return [`${num > 0 ? '+' : ''}${num.toFixed(2)}%`, 'Średnia zmiana 1D'];
                      }}
                      contentStyle={DARK_TOOLTIP_STYLE}
                    />
                    <Bar dataKey="avgChangePct" name="Średnia zmiana 1D (%)">
                      {activeSectorBarData.map((entry, idx) => (
                        <Cell
                          key={idx}
                          fill={entry.avgChangePct >= 0 ? '#198754' : '#dc3545'}
                        />
                      ))}
                    </Bar>
                  </BarChart>
                </ResponsiveContainer>
              </div>
            </div>

            <div className="col-lg-6">
              <div className="table-responsive">
                <table className="table table-dark table-sm table-compact align-middle mb-0 w-100">
                  <thead>
                    <tr className="text-secondary small">
                      <th>Sektor (USA & GPW)</th>
                      <th>Rynek</th>
                      <th className="text-center">Spółki</th>
                      <th className="text-end">Średnia 1D</th>
                      <th className="text-end">Udział w Obrocie</th>
                    </tr>
                  </thead>
                  <tbody>
                    {[...data.sectorTurnoverUsd, ...data.sectorTurnoverPln].map((sec, i) => (
                      <tr key={`${sec.sector}_${sec.currency}_${i}`}>
                        <td className="fw-semibold">{sec.sector}</td>
                        <td>
                          <span className="badge bg-secondary">{sec.currency}</span>
                        </td>
                        <td className="text-center">{sec.companiesCount}</td>
                        <td className="text-end fw-bold">
                          <PercentChange value={sec.avgChangePct} />
                        </td>
                        <td className="text-end text-info">{sec.sharePct.toFixed(1)}%</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </div>
          </div>
        </div>
      </div>

      <div className="row g-4 mb-4">
        <div className="col-lg-6">
          <div className="card bg-dark border-secondary text-light h-100">
            <div className="card-body">
              <h6 className="card-title fw-bold mb-3">
                Rozkład Obrotów Sesyjnych – Rynek USA (USD)
              </h6>
              <div style={{ height: 250 }}>
                <ResponsiveContainer width="100%" height="100%">
                  <PieChart>
                    <Pie
                      data={data.sectorTurnoverUsd}
                      dataKey="totalTurnover"
                      nameKey="sector"
                      cx="50%"
                      cy="50%"
                      innerRadius={55}
                      outerRadius={85}
                      paddingAngle={2}
                    >
                      {data.sectorTurnoverUsd.map((_, index) => (
                        <Cell key={index} fill={SECTOR_COLORS[index % SECTOR_COLORS.length]} />
                      ))}
                    </Pie>
                    <Tooltip
                      formatter={(val) => [formatCompactMoney(Number(val ?? 0), 'USD'), 'Obrót']}
                      contentStyle={DARK_TOOLTIP_STYLE}
                    />
                    <Legend />
                  </PieChart>
                </ResponsiveContainer>
              </div>
            </div>
          </div>
        </div>

        <div className="col-lg-6">
          <div className="card bg-dark border-secondary text-light h-100">
            <div className="card-body">
              <h6 className="card-title fw-bold mb-3">
                Rozkład Obrotów Sesyjnych – Polska GPW (PLN)
              </h6>
              <div style={{ height: 250 }}>
                <ResponsiveContainer width="100%" height="100%">
                  <PieChart>
                    <Pie
                      data={data.sectorTurnoverPln}
                      dataKey="totalTurnover"
                      nameKey="sector"
                      cx="50%"
                      cy="50%"
                      innerRadius={55}
                      outerRadius={85}
                      paddingAngle={2}
                    >
                      {data.sectorTurnoverPln.map((_, index) => (
                        <Cell key={index} fill={SECTOR_COLORS[index % SECTOR_COLORS.length]} />
                      ))}
                    </Pie>
                    <Tooltip
                      formatter={(val) => [formatCompactMoney(Number(val ?? 0), 'PLN'), 'Obrót']}
                      contentStyle={DARK_TOOLTIP_STYLE}
                    />
                    <Legend />
                  </PieChart>
                </ResponsiveContainer>
              </div>
            </div>
          </div>
        </div>
      </div>

      <div className="card bg-dark border-secondary text-light">
        <div className="card-body">
          <div className="d-flex justify-content-between align-items-center mb-3">
            <h6 className="mb-0 fw-bold">Najbardziej aktywne spółki sesji</h6>
            <Link to="/rankings" className="btn btn-outline-info btn-sm">
              Pełne rankingi rynkowe (1D / 1W) &rarr;
            </Link>
          </div>
          <div className="table-responsive">
            <table className="table table-dark table-hover table-sm table-compact align-middle mb-0 w-100">
              <thead>
                <tr className="text-secondary">
                  <th>Ticker</th>
                  <th>Spółka</th>
                  <th>Sektor</th>
                  <th className="text-end">Kurs</th>
                  <th className="text-end">Zmiana 1D</th>
                  <th className="text-end">Wolumen</th>
                  <th className="text-end">Wartość Obrotu</th>
                  <th className="text-end">Wskaźnik C/Z</th>
                </tr>
              </thead>
              <tbody>
                {data.topTurnoverLeaders.map((item) => {
                  const live = liveQuotes[item.ticker];
                  const price = live ? live.currentPrice : item.currentPrice;
                  const change = live ? live.dailyChangePct : item.changePct;
                  const turnover = live ? live.dailyTurnover : item.turnover;

                  return (
                    <tr key={item.ticker}>
                      <td>
                        <TickerBadge ticker={item.ticker} />
                      </td>
                      <td className="fw-semibold">
                        <Link
                          to={`/company/${encodeURIComponent(item.ticker)}`}
                          className="text-light text-decoration-none"
                        >
                          {item.name}
                        </Link>
                      </td>
                      <td className="text-secondary small">{item.sector}</td>
                      <td className="text-end fw-bold">
                        <PriceCell price={price} currency={item.currency} />
                      </td>
                      <td className="text-end fw-semibold">
                        <PercentChange value={change} />
                      </td>
                      <td className="text-end">{item.volume.toLocaleString()}</td>
                      <td className="text-end fw-semibold text-info">
                        {formatCompactMoney(turnover, item.currency)}
                      </td>
                      <td className="text-end">{formatRatio(item.peRatio)}</td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        </div>
      </div>
    </div>
  );
}