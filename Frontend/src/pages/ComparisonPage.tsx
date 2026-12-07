/* eslint-disable react-hooks/set-state-in-effect */
import { useEffect, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import {
  Bar,
  BarChart,
  CartesianGrid,
  Legend,
  Line,
  LineChart,
  ReferenceLine,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from 'recharts';
import { companiesApi } from '../api/companiesApi';
import { comparisonApi } from '../api/comparisonApi';
import { PercentChange } from '../components/common/PercentChange';
import { StatusView } from '../components/common/StatusView';
import { TickerBadge } from '../components/common/TickerBadge';
import { DARK_TOOLTIP_STYLE, SERIES_COLORS } from '../constants/charts';
import { useApiData } from '../hooks/useApiData';
import type { CompanySummary, ComparisonResponse } from '../types';
import { formatPrice, formatRatio } from '../utils/formatters';

type FinancialMetricKey = 'revenue' | 'netIncome' | 'debt' | 'netMargin';

export default function ComparisonPage() {
  const [searchParams] = useSearchParams();
  const urlTickersParam = searchParams.get('tickers') || 'AAPL,MSFT,NVDA';

  const [selectedTickers, setSelectedTickers] = useState<string[]>(() =>
    parseUniqueTickers(urlTickersParam)
  );
  const [allCompanies, setAllCompanies] = useState<CompanySummary[]>([]);
  const [tickerToAdd, setTickerToAdd] = useState<string>('PKO.WA');

  const [range, setRange] = useState<string>('1y');
  const [indexBase, setIndexBase] = useState<'100' | '0'>('100');
  const [financialPeriod, setFinancialPeriod] = useState<'FY' | 'Q'>('FY');
  const [finMetric, setFinMetric] = useState<FinancialMetricKey>('revenue');

  function parseUniqueTickers(param: string): string[] {
      const seen = new Set<string>();
      const result: string[] = [];
      for (const raw of param.split(',').map((s) => s.trim()).filter(Boolean)) {
        const key = raw.toLowerCase();
        if (!seen.has(key)) {
          seen.add(key);
          result.push(raw);
        }
        if (result.length >= 5) break;
      }
      return result;
  }

  useEffect(() => {
    const parsed = parseUniqueTickers(urlTickersParam);
    if (parsed.length > 0) setSelectedTickers(parsed);
  }, [urlTickersParam]);

  useEffect(() => {
    const controller = new AbortController();
    companiesApi
      .getAll(false, controller.signal)
      .then(setAllCompanies)
      .catch(() => {});
    return () => controller.abort();
  }, []);

  const tickersKey = selectedTickers.join(',');
  const { data, loading, error, refetch } = useApiData<ComparisonResponse>(
    (signal) => comparisonApi.compare(selectedTickers, range, financialPeriod, signal),
    [tickersKey, range, financialPeriod]
  );

  const distinctCurrencies = data ? Array.from(new Set(data.companies.map((c) => c.currency))) : [];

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
      <div className="mb-3">
        <h4 className="fw-bold mb-1">Porównywarka Spółek</h4>
        <small className="text-secondary">
          Zestawienie wybranych podmiotów na znormalizowanym wykresie stóp zwrotu oraz
          porównanie wskaźników finansowych i statystyk ryzyka
        </small>
      </div>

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
              className="form-select form-select-sm bg-black text-light border-secondary"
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
              + Dodaj
            </button>
          </div>
        </div>
      </div>

      {loading && !data ? (
        <StatusView loading />
      ) : error && !data ? (
        <StatusView error={error} onRetry={refetch} />
      ) : data ? (
        <>
          <div className="card bg-dark border-secondary text-light mb-4">
            <div className="card-header border-secondary d-flex flex-wrap justify-content-between align-items-center gap-2">
              <span className="fw-bold">
                Porównanie Notowań ({indexBase === '100' ? 'Indeks 100% na starcie' : 'Zmiana % od 0%'})
              </span>

              <div className="d-flex gap-3">
                <div className="btn-group btn-group-sm">
                  <button
                    className={`btn ${
                      indexBase === '100' ? 'btn-primary fw-bold' : 'btn-outline-secondary text-light'
                    }`}
                    onClick={() => setIndexBase('100')}
                  >
                    Indeks 100%
                  </button>
                  <button
                    className={`btn ${
                      indexBase === '0' ? 'btn-primary fw-bold' : 'btn-outline-secondary text-light'
                    }`}
                    onClick={() => setIndexBase('0')}
                  >
                    Zmiana 0%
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
              <div style={{ height: 350 }}>
                <ResponsiveContainer width="100%" height="100%">
                  <LineChart data={chartSeries}>
                    <CartesianGrid strokeDasharray="3 3" stroke="#343a40" />
                    <XAxis dataKey="date" stroke="#adb5bd" minTickGap={35} />
                    <YAxis stroke="#adb5bd" domain={['auto', 'auto']} unit="%" />
                    <ReferenceLine y={referenceY} stroke="#6c757d" strokeDasharray="3 3" />
                    <Tooltip
                      formatter={(val) => [
                        `${Number(val ?? 0).toFixed(2)}%`,
                        indexBase === '100' ? 'Indeks (start=100%)' : 'Zwrot od startu',
                      ]}
                      contentStyle={DARK_TOOLTIP_STYLE}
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

          <div className="card bg-dark border-secondary text-light mb-4">
            <div className="card-header border-secondary d-flex flex-wrap justify-content-between align-items-center gap-2">
              <span className="fw-bold">Porównanie Danych Finansowych</span>
              <div className="d-flex gap-2">
                <select
                  className="form-select form-select-sm bg-black text-light border-secondary"
                  value={finMetric}
                  onChange={(e) => setFinMetric(e.target.value as FinancialMetricKey)}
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
                {distinctCurrencies.length > 1 && finMetric !== 'netMargin' && (
                  <div className="alert alert-warning py-1 px-2 small mb-3">
                    Porównywane spółki raportują w różnych walutach ({distinctCurrencies.join(', ')}). Wartości bezwzględne prezentowane są w walutach oryginalnych bez przeliczenia kursowego — do bezpośredniego porównania użyj metryki „Marża zysku netto (%)”.
                  </div>
                )}{distinctCurrencies.length > 1 && finMetric !== 'netMargin' && (
                  <div className="alert alert-warning py-1 px-2 small mb-3">
                    Porównywane spółki raportują w różnych walutach ({distinctCurrencies.join(', ')}). Wartości bezwzględne prezentowane są w walutach oryginalnych bez przeliczenia kursowego — do bezpośredniego porównania użyj metryki „Marża zysku netto (%)”.
                  </div>
                )}
              <div style={{ height: 300 }}>
                <ResponsiveContainer width="100%" height="100%">
                  <BarChart data={data.financialSeries}>
                    <CartesianGrid strokeDasharray="3 3" stroke="#343a40" />
                    <XAxis dataKey="period" stroke="#adb5bd" />
                    <YAxis stroke="#adb5bd" />
                    <Tooltip contentStyle={DARK_TOOLTIP_STYLE} />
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

          <div className="card bg-dark border-secondary text-light">
            <div className="card-header border-secondary fw-bold">
              Tabela Porównawcza Wskaźników Finansowych oraz Statystyk Ryzyka
            </div>
            <div className="card-body p-0">
              <div className="table-responsive">
                <table className="table table-dark table-hover table-sm table-compact align-middle mb-0 w-100">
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
                      <th className="text-end pe-3">MDD</th>
                    </tr>
                  </thead>
                  <tbody>
                    {data.companies.map((c) => (
                      <tr key={c.ticker}>
                        <td className="ps-3">
                          <TickerBadge ticker={c.ticker} />
                        </td>
                        <td className="fw-semibold">{c.name}</td>
                        <td className="text-secondary small">{c.sector}</td>
                        <td className="text-end fw-bold">{formatPrice(c.currentPrice, c.currency)}</td>
                        <td className="text-end fw-bold">
                          <PercentChange value={c.periodReturnPct} />
                        </td>
                        <td className="text-end">{formatRatio(c.peRatio)}</td>
                        <td className="text-end">{formatRatio(c.pbRatio)}</td>
                        <td className="text-end">{formatRatio(c.evToEbitda)}</td>
                        <td className="text-end text-success">
                          {c.dividendYield ? `${c.dividendYield.toFixed(2)}%` : '0.00%'}
                        </td>
                        <td className="text-end text-info">{formatRatio(c.netMarginPct, '%')}</td>
                        <td className="text-end text-warning">{c.volatilityPct.toFixed(1)}%</td>
                        <td className="text-end fw-semibold">{c.beta.toFixed(2)}</td>
                        <td className="text-end pe-3 text-danger">{c.maxDrawdownPct.toFixed(1)}%</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </div>
          </div>
        </>
      ) : null}
    </div>
  );
}