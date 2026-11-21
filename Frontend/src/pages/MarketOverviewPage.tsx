/* eslint-disable @typescript-eslint/no-explicit-any */
import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import {
  ResponsiveContainer,
  AreaChart,
  Area,
  PieChart,
  Pie,
  Cell,
  Tooltip,
  Legend,
  BarChart,
  Bar,
  XAxis,
  YAxis,
  CartesianGrid,
  ReferenceLine,
} from 'recharts';
import { api, type MarketOverviewResponse } from '../api';
import { useMarket } from '../context/MarketContext';

const SECTOR_COLORS = ['#0d6efd', '#20c997', '#ffc107', '#fd7e14', '#6f42c1', '#0dcaf0', '#d63384'];

export default function MarketOverviewPage() {
  const [data, setData] = useState<MarketOverviewResponse | null>(null);
  const [loading, setLoading] = useState(true);
  const { liveQuotes } = useMarket();

  useEffect(() => {
    const load = () => {
      api
        .get<MarketOverviewResponse>('/market/overview')
        .then((res) => setData(res.data))
        .catch((err) => console.error('Błąd ładowania Market Overview:', err))
        .finally(() => setLoading(false));
    };
    load();
    const interval = setInterval(load, 20000);
    return () => clearInterval(interval);
  }, []);

  if (loading || !data) {
    return <div className="text-center py-5 text-secondary">Ładowanie przeglądu rynku...</div>;
  }

  const { breadth } = data;
  const total = Math.max(1, breadth.totalCompanies);
  const advPct = (breadth.advancing / total) * 100;
  const uncPct = (breadth.unchanged / total) * 100;
  const decPct = (breadth.declining / total) * 100;

  return (
    <div>
      <div className="d-flex justify-content-between align-items-center mb-3">
        <h4 className="mb-0 fw-bold">Główny Pulpit Rynkowy (Market Dashboard)</h4>
        <span className="text-secondary small">
          Kliknij dowolny indeks lub spółkę, aby otworzyć pełną kartę analityczną
        </span>
      </div>

      {/* 1. Kafelki głównych indeksów giełdowych ze Sparkline */}
      <div className="row g-3 mb-4">
        {data.indices.map((idx) => {
          const live = liveQuotes[idx.ticker];
          const price = live ? live.currentPrice : idx.currentPrice;
          const change = live ? live.dailyChangePct : idx.dailyChangePct;
          const isUp = change >= 0;
          const strokeColor = isUp ? '#198754' : '#dc3545';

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
                      <span className={`badge ${isUp ? 'bg-success' : 'bg-danger'} fs-6`}>
                        {isUp ? '+' : ''}
                        {change.toFixed(2)}%
                      </span>
                    </div>

                    <div className="fs-4 fw-bold my-2">
                      {price > 0
                        ? price.toLocaleString(undefined, {
                            minimumFractionDigits: 2,
                            maximumFractionDigits: 2,
                          })
                        : '—'}{' '}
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
                      <span>Min: {idx.dailyLow > 0 ? idx.dailyLow.toFixed(2) : '—'}</span>
                      <span>Max: {idx.dailyHigh > 0 ? idx.dailyHigh.toFixed(2) : '—'}</span>
                    </div>
                  </div>
                </div>
              </Link>
            </div>
          );
        })}
      </div>

      {/* 2. Pasek Szerokości Rynku (Market Breadth) */}
      <div className="card bg-dark border-secondary text-light mb-4">
        <div className="card-body">
          <div className="d-flex justify-content-between align-items-center mb-2">
            <h6 className="mb-0 fw-semibold">
              Szerokość Rynku (Rozkład zmian wszystkich monitorowanych spółek)
            </h6>
            <div className="small">
              <span className="text-success fw-bold me-3">Wzrosty: {breadth.advancing}</span>
              <span className="text-secondary me-3">Bez zmian: {breadth.unchanged}</span>
              <span className="text-danger fw-bold">Spadki: {breadth.declining}</span>
            </div>
          </div>
          <div className="progress bg-secondary" style={{ height: '14px' }}>
            <div className="progress-bar bg-success" style={{ width: `${advPct}%` }} />
            <div className="progress-bar bg-secondary" style={{ width: `${uncPct}%` }} />
            <div className="progress-bar bg-danger" style={{ width: `${decPct}%` }} />
          </div>
        </div>
      </div>

      {/* 3. Zagregowane Widoki Sektorowe (Średnia stopa zwrotu i kondycja sektorów) */}
      <div className="card bg-dark border-secondary text-light mb-4">
        <div className="card-header border-secondary fw-bold">
          Zagregowana Kondycja Sektorów Gospodarki (Średnia Stopa Zwrotu 1D oraz Udział w Obrotach)
        </div>
        <div className="card-body">
          <div className="row g-4 align-items-center">
            <div className="col-lg-6">
              <h6 className="text-secondary small mb-2">
                Średnia dzienna zmiana procentowa wg sektora (Rynek USA)
              </h6>
              <div style={{ height: 230 }}>
                <ResponsiveContainer width="100%" height="100%">
                  <BarChart data={data.sectorTurnoverUsd} layout="vertical">
                    <CartesianGrid strokeDasharray="3 3" stroke="#343a40" />
                    <XAxis type="number" stroke="#adb5bd" unit="%" />
                    <YAxis type="category" dataKey="sector" stroke="#adb5bd" width={150} />
                    <ReferenceLine x={0} stroke="#6c757d" />
                    <Tooltip
                      formatter={(val: any) => [`${Number(val) > 0 ? '+' : ''}${val}%`, 'Średnia zmiana 1D']}
                      contentStyle={{ backgroundColor: '#212529', borderColor: '#495057', color: '#fff' }}
                    />
                    <Bar dataKey="avgChangePct" name="Średnia zmiana 1D (%)">
                      {data.sectorTurnoverUsd.map((entry, idx) => (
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
                <table className="table table-dark table-sm align-middle mb-0">
                  <thead>
                    <tr className="text-secondary small">
                      <th>Sektor (USA & GPW)</th>
                      <th>Rynek</th>
                      <th className="text-center">Liczba Spółek</th>
                      <th className="text-end">Średnia Zmiana 1D</th>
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
                        <td
                          className={`text-end fw-bold ${
                            sec.avgChangePct > 0
                              ? 'text-success'
                              : sec.avgChangePct < 0
                              ? 'text-danger'
                              : ''
                          }`}
                        >
                          {sec.avgChangePct > 0 ? '+' : ''}
                          {sec.avgChangePct.toFixed(2)}%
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

      {/* 4. Rozkład obrotów sesyjnych wg sektorów (USD oraz PLN) */}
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
                      formatter={(val: any) => [`$${(Number(val) / 1_000_000).toFixed(1)}M`, 'Obrót']}
                      contentStyle={{ backgroundColor: '#212529', borderColor: '#495057', color: '#fff' }}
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
                      formatter={(val: any) => [`${(Number(val) / 1_000_000).toFixed(2)}M PLN`, 'Obrót']}
                      contentStyle={{ backgroundColor: '#212529', borderColor: '#495057', color: '#fff' }}
                    />
                    <Legend />
                  </PieChart>
                </ResponsiveContainer>
              </div>
            </div>
          </div>
        </div>
      </div>

      {/* 5. Liderzy obrotu sesyjnego */}
      <div className="card bg-dark border-secondary text-light">
        <div className="card-body">
          <div className="d-flex justify-content-between align-items-center mb-3">
            <h6 className="mb-0 fw-bold">Najbardziej aktywne spółki sesji (Liderzy obrotu)</h6>
            <Link to="/rankings" className="btn btn-outline-info btn-sm">
              Pełne rankingi rynkowe (1D / 1W) &rarr;
            </Link>
          </div>
          <div className="table-responsive">
            <table className="table table-dark table-hover table-sm align-middle mb-0">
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
                        <Link
                          to={`/company/${encodeURIComponent(item.ticker)}`}
                          className="badge bg-primary text-decoration-none"
                        >
                          {item.ticker}
                        </Link>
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
                        {price.toFixed(2)} {item.currency}
                      </td>
                      <td
                        className={`text-end fw-semibold ${
                          change > 0 ? 'text-success' : change < 0 ? 'text-danger' : ''
                        }`}
                      >
                        {change > 0 ? '+' : ''}
                        {change.toFixed(2)}%
                      </td>
                      <td className="text-end">{item.volume.toLocaleString()}</td>
                      <td className="text-end fw-semibold text-info">
                        {(turnover / 1_000_000).toFixed(2)}M {item.currency}
                      </td>
                      <td className="text-end">{item.peRatio ? item.peRatio.toFixed(2) : '—'}</td>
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