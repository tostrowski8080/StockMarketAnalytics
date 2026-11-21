/* eslint-disable @typescript-eslint/no-explicit-any */
import { useEffect, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import {
  ResponsiveContainer,
  LineChart,
  Line,
  BarChart,
  Bar,
  XAxis,
  YAxis,
  CartesianGrid,
  Tooltip,
  Legend,
  ReferenceLine,
} from 'recharts';
import { api, type ComparisonResponse, type CompanyBasicItem } from '../api';

const SERIES_COLORS = ['#0dcaf0', '#ffc107', '#20c997', '#fd7e14', '#d63384', '#6f42c1'];

export default function ComparisonPage() {
  const [searchParams] = useSearchParams();
  const initialTickers = (searchParams.get('tickers') || 'AAPL,MSFT,NVDA').split(',');

  const [selectedTickers, setSelectedTickers] = useState<string[]>(initialTickers);
  const [allCompanies, setAllCompanies] = useState<CompanyBasicItem[]>([]);
  const [tickerToAdd, setTickerToAdd] = useState<string>('PKO.WA');

  const [range, setRange] = useState<string>('1y');
  const [indexBase, setIndexBase] = useState<'100' | '0'>('100');
  const [financialPeriod, setFinancialPeriod] = useState<'FY' | 'Q'>('FY');
  const [finMetric, setFinMetric] = useState<'revenue' | 'netIncome' | 'debt' | 'netMargin'>(
    'revenue'
  );

  const [data, setData] = useState<ComparisonResponse | null>(null);

  useEffect(() => {
    api.get<CompanyBasicItem[]>('/companies?includeIndices=false').then((res) => {
      setAllCompanies(res.data);
    });
  }, []);

  useEffect(() => {
    if (selectedTickers.length === 0) return;
    const param = selectedTickers.map(encodeURIComponent).join(',');
    api
      .get<ComparisonResponse>(
        `/comparison?tickers=${param}&range=${range}&financialPeriod=${financialPeriod}`
      )
      .then((res) => setData(res.data))
      .catch((err) => console.error('Błąd porównywarki:', err));
  }, [selectedTickers, range, financialPeriod]);

  const addTicker = () => {
    if (!tickerToAdd || selectedTickers.includes(tickerToAdd) || selectedTickers.length >= 5) return;
    setSelectedTickers([...selectedTickers, tickerToAdd]);
  };

  const removeTicker = (t: string) => {
    if (selectedTickers.length <= 1) return;
    setSelectedTickers(selectedTickers.filter((x) => x !== t));
  };

  const chartSeries =
    indexBase === '100' ? data?.indexed100PriceSeries : data?.normalizedPriceSeries;
  const referenceY = indexBase === '100' ? 100 : 0;

  return (
    <div>
      <div className="mb-4">
        <h4 className="fw-bold mb-1">Moduł Porównywarki Spółek (Peer Comparison)</h4>
        <small className="text-secondary">
          Zestawienie wybranych podmiotów na jednym znormalizowanym wykresie stóp zwrotu oraz
          porównanie wskaźników finansowych i statystyk ryzyka
        </small>
      </div>

      {/* Panel wyboru spółek */}
      <div className="card bg-dark border-secondary text-light mb-4">
        <div className="card-body d-flex flex-wrap justify-content-between align-items-center gap-3">
          <div className="d-flex flex-wrap align-items-center gap-2">
            <span className="text-secondary small me-1">Porównywane spółki (2–5):</span>
            {selectedTickers.map((t, idx) => (
              <span
                key={t}
                className="badge d-flex align-items-center gap-2 fs-6 py-2 px-3"
                style={{ backgroundColor: SERIES_COLORS[idx % SERIES_COLORS.length], color: '#000' }}
              >
                {t}
                {selectedTickers.length > 1 && (
                  <button
                    type="button"
                    className="btn-close btn-close-dark"
                    style={{ fontSize: '0.65rem' }}
                    onClick={() => removeTicker(t)}
                  />
                )}
              </span>
            ))}
          </div>

          <div className="d-flex gap-2">
            <select
              className="form-select form-select-sm bg-dark text-light border-secondary"
              style={{ width: 240 }}
              value={tickerToAdd}
              onChange={(e) => setTickerToAdd(e.target.value)}
            >
              {allCompanies.map((c) => (
                <option key={c.ticker} value={c.ticker}>
                  {c.ticker} – {c.name} ({c.currency})
                </option>
              ))}
            </select>
            <button
              className="btn btn-info btn-sm text-dark fw-bold"
              onClick={addTicker}
              disabled={selectedTickers.length >= 5}
            >
              + Dodaj do porównania
            </button>
          </div>
        </div>
      </div>

      {data && (
        <>
          {/* 1. Wspólny wykres znormalizowanej stopy zwrotu (Indeksowany do 100% lub 0%) */}
          <div className="card bg-dark border-secondary text-light mb-4">
            <div className="card-header border-secondary d-flex flex-wrap justify-content-between align-items-center gap-2">
              <span className="fw-bold">
                Porównanie Notowań na Jednym Wykresie (
                {indexBase === '100'
                  ? 'Indeksowane do 100% w punkcie początkowym'
                  : 'Względna zmiana procentowa od 0%'}
                )
              </span>

              <div className="d-flex gap-3">
                <div className="btn-group btn-group-sm">
                  <button
                    className={`btn ${
                      indexBase === '100'
                        ? 'btn-primary fw-bold'
                        : 'btn-outline-secondary text-light'
                    }`}
                    onClick={() => setIndexBase('100')}
                  >
                    Indeks 100% (Baza = 100)
                  </button>
                  <button
                    className={`btn ${
                      indexBase === '0' ? 'btn-primary fw-bold' : 'btn-outline-secondary text-light'
                    }`}
                    onClick={() => setIndexBase('0')}
                  >
                    Zmiana % (Baza = 0%)
                  </button>
                </div>

                <div className="btn-group btn-group-sm">
                  {['1m', '3m', '1y', '5y'].map((r) => (
                    <button
                      key={r}
                      className={`btn ${
                        range === r
                          ? 'btn-info text-dark fw-bold'
                          : 'btn-outline-secondary text-light'
                      }`}
                      onClick={() => setRange(r)}
                    >
                      {r.toUpperCase()}
                    </button>
                  ))}
                </div>
              </div>
            </div>
            <div className="card-body">
              <div style={{ height: 360 }}>
                <ResponsiveContainer width="100%" height="100%">
                  <LineChart data={chartSeries}>
                    <CartesianGrid strokeDasharray="3 3" stroke="#343a40" />
                    <XAxis dataKey="date" stroke="#adb5bd" minTickGap={35} />
                    <YAxis stroke="#adb5bd" domain={['auto', 'auto']} unit="%" />
                    <ReferenceLine y={referenceY} stroke="#6c757d" strokeDasharray="3 3" />
                    <Tooltip
                      formatter={(val: any) => [
                        `${val}%`,
                        indexBase === '100' ? 'Indeks (start=100%)' : 'Zwrot od startu',
                      ]}
                      contentStyle={{
                        backgroundColor: '#212529',
                        borderColor: '#495057',
                        color: '#fff',
                      }}
                    />
                    <Legend />
                    {selectedTickers.map((t, idx) => (
                      <Line
                        key={t}
                        type="monotone"
                        dataKey={t}
                        stroke={SERIES_COLORS[idx % SERIES_COLORS.length]}
                        strokeWidth={2.5}
                        dot={false}
                      />
                    ))}
                  </LineChart>
                </ResponsiveContainer>
              </div>
            </div>
          </div>

          {/* 2. Wspólny wykres wybranych danych finansowych */}
          <div className="card bg-dark border-secondary text-light mb-4">
            <div className="card-header border-secondary d-flex flex-wrap justify-content-between align-items-center gap-2">
              <span className="fw-bold">Porównanie Danych Finansowych na jednym wykresie</span>
              <div className="d-flex gap-2">
                <select
                  className="form-select form-select-sm bg-dark text-light border-secondary"
                  value={finMetric}
                  onChange={(e) => setFinMetric(e.target.value as any)}
                >
                  <option value="revenue">Przychody ze sprzedaży (mln)</option>
                  <option value="netIncome">Zysk netto (mln)</option>
                  <option value="debt">Poziom zadłużenia (mln)</option>
                  <option value="netMargin">Marża zysku netto (%)</option>
                </select>

                <div className="btn-group btn-group-sm">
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
                </div>
              </div>
            </div>
            <div className="card-body">
              <div style={{ height: 310 }}>
                <ResponsiveContainer width="100%" height="100%">
                  <BarChart data={data.financialSeries}>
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
                    {selectedTickers.map((t, idx) => (
                      <Bar
                        key={t}
                        dataKey={`${t}_${finMetric}`}
                        name={t}
                        fill={SERIES_COLORS[idx % SERIES_COLORS.length]}
                      />
                    ))}
                  </BarChart>
                </ResponsiveContainer>
              </div>
            </div>
          </div>

          {/* 3. Tabela porównawcza wskaźników finansowych i statystyk ryzyka */}
          <div className="card bg-dark border-secondary text-light">
            <div className="card-header border-secondary fw-bold">
              Tabela Porównawcza Wskaźników Finansowych oraz Statystyk Ryzyka
            </div>
            <div className="card-body p-0">
              <div className="table-responsive">
                <table className="table table-dark table-hover align-middle mb-0">
                  <thead>
                    <tr className="text-secondary small">
                      <th className="ps-3">Ticker</th>
                      <th>Spółka</th>
                      <th>Sektor</th>
                      <th className="text-end">Kurs</th>
                      <th className="text-end">Zwrot ({range.toUpperCase()})</th>
                      <th className="text-end">C/Z</th>
                      <th className="text-end">C/WK</th>
                      <th className="text-end">EV/EBITDA</th>
                      <th className="text-end">Dywidenda</th>
                      <th className="text-end">Marża Netto</th>
                      <th className="text-end">Zmienność &sigma;</th>
                      <th className="text-end">Beta &beta;</th>
                      <th className="text-end pe-3">Max Drawdown</th>
                    </tr>
                  </thead>
                  <tbody>
                    {data.companies.map((c) => (
                      <tr key={c.ticker}>
                        <td className="ps-3">
                          <span className="badge bg-primary">{c.ticker}</span>
                        </td>
                        <td className="fw-semibold">{c.name}</td>
                        <td className="text-secondary small">{c.sector}</td>
                        <td className="text-end fw-bold">
                          {c.currentPrice.toFixed(2)} {c.currency}
                        </td>
                        <td
                          className={`text-end fw-bold ${
                            c.periodReturnPct > 0
                              ? 'text-success'
                              : c.periodReturnPct < 0
                              ? 'text-danger'
                              : ''
                          }`}
                        >
                          {c.periodReturnPct > 0 ? '+' : ''}
                          {c.periodReturnPct.toFixed(2)}%
                        </td>
                        <td className="text-end">{c.peRatio ? c.peRatio.toFixed(2) : '—'}</td>
                        <td className="text-end">{c.pbRatio ? c.pbRatio.toFixed(2) : '—'}</td>
                        <td className="text-end">{c.evToEbitda ? c.evToEbitda.toFixed(2) : '—'}</td>
                        <td className="text-end text-success">
                          {c.dividendYield ? `${c.dividendYield.toFixed(2)}%` : '0.00%'}
                        </td>
                        <td className="text-end text-info">
                          {c.netMarginPct !== null ? `${c.netMarginPct.toFixed(1)}%` : '—'}
                        </td>
                        <td className="text-end text-warning">{c.volatilityPct.toFixed(1)}%</td>
                        <td className="text-end fw-semibold">{c.beta.toFixed(2)}</td>
                        <td className="text-end pe-3 text-danger">
                          {c.maxDrawdownPct.toFixed(1)}%
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </div>
          </div>
        </>
      )}
    </div>
  );
}