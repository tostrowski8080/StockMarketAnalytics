/* eslint-disable @typescript-eslint/no-explicit-any */
import React, { useEffect, useState, useMemo } from 'react';
import { Link } from 'react-router-dom';
import { api, type ScreenerItem } from '../api';
import { useMarket } from '../context/MarketContext';

type SortKey = keyof ScreenerItem;

interface SortConfig {
  key: SortKey;
  direction: 'asc' | 'desc';
}

export default function ScreenerPage() {
  const [items, setItems] = useState<ScreenerItem[]>([]);
  const [loading, setLoading] = useState(true);
  const { liveQuotes } = useMarket();

  // Filtry wieloparametrowe
  const [marketFilter, setMarketFilter] = useState<'ALL' | 'USD' | 'PLN'>('ALL');
  const [sectorFilter, setSectorFilter] = useState<string>('ALL');
  const [maxPe, setMaxPe] = useState<string>('');
  const [maxPb, setMaxPb] = useState<string>('');
  const [maxEvEbitda, setMaxEvEbitda] = useState<string>('');
  const [minDivYield, setMinDivYield] = useState<string>('');
  const [minNetMargin, setMinNetMargin] = useState<string>('');
  const [minReturn1Y, setMinReturn1Y] = useState<string>('');
  const [maxBeta, setMaxBeta] = useState<string>('');

  // Sortowanie wielokolumnowe
  const [sorts, setSorts] = useState<SortConfig[]>([{ key: 'marketCap', direction: 'desc' }]);

  useEffect(() => {
    api
      .get<ScreenerItem[]>('/companies/screener')
      .then((res) => setItems(res.data))
      .catch((err) => console.error('Błąd ładowania skanera spółek:', err))
      .finally(() => setLoading(false));
  }, []);

  const sectors = useMemo(() => {
    return Array.from(new Set(items.map((i) => i.sector))).sort();
  }, [items]);

  const handleColumnSort = (key: SortKey, e: React.MouseEvent) => {
    setSorts((prev) => {
      const existingIdx = prev.findIndex((s) => s.key === key);

      // Jeśli przytrzymano klawisz Shift -> sortowanie wielokolumnowe
      if (e.shiftKey) {
        if (existingIdx > -1) {
          const updated = [...prev];
          updated[existingIdx] = {
            key,
            direction: updated[existingIdx].direction === 'asc' ? 'desc' : 'asc',
          };
          return updated;
        }
        return [...prev, { key, direction: 'desc' }];
      }

      // Pojedyncze kliknięcie
      if (existingIdx === 0 && prev.length === 1) {
        return [{ key, direction: prev[0].direction === 'asc' ? 'desc' : 'asc' }];
      }
      return [{ key, direction: 'desc' }];
    });
  };

  const resetFilters = () => {
    setMarketFilter('ALL');
    setSectorFilter('ALL');
    setMaxPe('');
    setMaxPb('');
    setMaxEvEbitda('');
    setMinDivYield('');
    setMinNetMargin('');
    setMinReturn1Y('');
    setMaxBeta('');
  };

  const applyPreset = (preset: 'value' | 'growth_it' | 'dividend' | 'low_risk') => {
    resetFilters();
    if (preset === 'value') {
      setMaxPe('20');
      setMinNetMargin('10');
    } else if (preset === 'growth_it') {
      setSectorFilter('Technology');
      setMinNetMargin('15');
      setMinReturn1Y('10');
    } else if (preset === 'dividend') {
      setMinDivYield('2.5');
      setMaxPe('25');
    } else if (preset === 'low_risk') {
      setMaxBeta('1.0');
      setMinNetMargin('10');
    }
  };

  const filteredAndSorted = useMemo(() => {
    const merged = items.map((item) => {
      const live = liveQuotes[item.ticker];
      return live
        ? {
            ...item,
            currentPrice: live.currentPrice,
            dailyChangePct: live.dailyChangePct,
            weeklyChangePct: live.weeklyChangePct,
            dailyTurnover: live.dailyTurnover,
            peRatio: live.peRatio ?? item.peRatio,
          }
        : item;
    });

    const filtered = merged.filter((i) => {
      if (marketFilter !== 'ALL' && i.currency !== marketFilter) return false;
      if (sectorFilter !== 'ALL' && i.sector !== sectorFilter) return false;
      if (maxPe !== '' && (i.peRatio === null || i.peRatio <= 0 || i.peRatio > Number(maxPe))) return false;
      if (maxPb !== '' && (i.pbRatio === null || i.pbRatio <= 0 || i.pbRatio > Number(maxPb))) return false;
      if (
        maxEvEbitda !== '' &&
        (i.evToEbitda === null || i.evToEbitda <= 0 || i.evToEbitda > Number(maxEvEbitda))
      )
        return false;
      if (minDivYield !== '' && (i.dividendYield ?? 0) < Number(minDivYield)) return false;
      if (minNetMargin !== '' && (i.netMarginPct === null || i.netMarginPct < Number(minNetMargin)))
        return false;
      if (minReturn1Y !== '' && i.return1YPct < Number(minReturn1Y)) return false;
      if (maxBeta !== '' && i.beta > Number(maxBeta)) return false;
      return true;
    });

    return [...filtered].sort((a, b) => {
      for (const s of sorts) {
        const valA = a[s.key];
        const valB = b[s.key];

        if (valA === valB) continue;
        if (valA === null || valA === undefined) return 1;
        if (valB === null || valB === undefined) return -1;

        const cmp =
          typeof valA === 'string' && typeof valB === 'string'
            ? valA.localeCompare(valB)
            : Number(valA) - Number(valB);

        if (cmp !== 0) {
          return s.direction === 'asc' ? cmp : -cmp;
        }
      }
      return 0;
    });
  }, [
    items,
    liveQuotes,
    marketFilter,
    sectorFilter,
    maxPe,
    maxPb,
    maxEvEbitda,
    minDivYield,
    minNetMargin,
    minReturn1Y,
    maxBeta,
    sorts,
  ]);

  const renderSortBadge = (key: SortKey) => {
    const idx = sorts.findIndex((s) => s.key === key);
    if (idx === -1) return null;
    const arrow = sorts[idx].direction === 'asc' ? '▲' : '▼';
    return (
      <span className="ms-1 text-info small">
        {arrow}
        {sorts.length > 1 ? idx + 1 : ''}
      </span>
    );
  };

  return (
    <div>
      <div className="d-flex flex-wrap justify-content-between align-items-center mb-3 gap-2">
        <div>
          <h4 className="fw-bold mb-0">Wielokryterialny Skaner Spółek (Stock Screener)</h4>
          <small className="text-secondary">
            Przeszukuj uniwersum spółek wg wskaźników wyceny, rentowności i ryzyka.{' '}
            <strong className="text-info">Wskazówka:</strong> Przytrzymaj klawisz <kbd>Shift</kbd> i kliknij nagłówki, aby sortować po wielu kolumnach naraz.
          </small>
        </div>

        <div className="d-flex flex-wrap gap-2">
          <button className="btn btn-outline-info btn-sm" onClick={() => applyPreset('value')}>
            Preset: Niska Wycena (C/Z &lt; 20, Marża &gt; 10%)
          </button>
          <button className="btn btn-outline-success btn-sm" onClick={() => applyPreset('growth_it')}>
            Preset: Liderzy IT (Marża &gt; 15%, 1Y &gt; 10%)
          </button>
          <button className="btn btn-outline-warning btn-sm" onClick={() => applyPreset('dividend')}>
            Preset: Spółki Dywidendowe (DY &gt; 2.5%)
          </button>
          <button className="btn btn-outline-light btn-sm" onClick={() => applyPreset('low_risk')}>
            Preset: Niska Beta (&beta; &le; 1.0)
          </button>
          <button className="btn btn-secondary btn-sm" onClick={resetFilters}>
            Wyczyść filtry
          </button>
        </div>
      </div>

      {/* Panel filtrów wieloparametrowych */}
      <div className="card bg-dark border-secondary text-light mb-4">
        <div className="card-body">
          <div className="row g-3">
            <div className="col-md-2">
              <label className="form-label small text-secondary mb-1">Rynek / Waluta</label>
              <select
                className="form-select form-select-sm bg-dark text-light border-secondary"
                value={marketFilter}
                onChange={(e) => setMarketFilter(e.target.value as any)}
              >
                <option value="ALL">Wszystkie (USA + GPW)</option>
                <option value="USD">USA (USD)</option>
                <option value="PLN">Polska GPW (PLN)</option>
              </select>
            </div>

            <div className="col-md-2">
              <label className="form-label small text-secondary mb-1">Sektor gospodarki</label>
              <select
                className="form-select form-select-sm bg-dark text-light border-secondary"
                value={sectorFilter}
                onChange={(e) => setSectorFilter(e.target.value)}
              >
                <option value="ALL">Wszystkie sektory</option>
                {sectors.map((sec) => (
                  <option key={sec} value={sec}>
                    {sec}
                  </option>
                ))}
              </select>
            </div>

            <div className="col-md-1">
              <label className="form-label small text-secondary mb-1">Maks. C/Z</label>
              <input
                type="number"
                className="form-control form-control-sm bg-dark text-light border-secondary"
                placeholder="np. 20"
                value={maxPe}
                onChange={(e) => setMaxPe(e.target.value)}
              />
            </div>

            <div className="col-md-1">
              <label className="form-label small text-secondary mb-1">Maks. C/WK</label>
              <input
                type="number"
                className="form-control form-control-sm bg-dark text-light border-secondary"
                placeholder="np. 5"
                value={maxPb}
                onChange={(e) => setMaxPb(e.target.value)}
              />
            </div>

            <div className="col-md-1">
              <label className="form-label small text-secondary mb-1">Maks. EV/EBITDA</label>
              <input
                type="number"
                className="form-control form-control-sm bg-dark text-light border-secondary"
                placeholder="np. 15"
                value={maxEvEbitda}
                onChange={(e) => setMaxEvEbitda(e.target.value)}
              />
            </div>

            <div className="col-md-1">
              <label className="form-label small text-secondary mb-1">Min. Dyw. (%)</label>
              <input
                type="number"
                step="0.5"
                className="form-control form-control-sm bg-dark text-light border-secondary"
                placeholder="np. 2"
                value={minDivYield}
                onChange={(e) => setMinDivYield(e.target.value)}
              />
            </div>

            <div className="col-md-2">
              <label className="form-label small text-secondary mb-1">Min. Marża Netto (%)</label>
              <input
                type="number"
                className="form-control form-control-sm bg-dark text-light border-secondary"
                placeholder="np. 15"
                value={minNetMargin}
                onChange={(e) => setMinNetMargin(e.target.value)}
              />
            </div>

            <div className="col-md-1">
              <label className="form-label small text-secondary mb-1">Min. Zwrot 1Y (%)</label>
              <input
                type="number"
                className="form-control form-control-sm bg-dark text-light border-secondary"
                placeholder="np. 10"
                value={minReturn1Y}
                onChange={(e) => setMinReturn1Y(e.target.value)}
              />
            </div>

            <div className="col-md-1">
              <label className="form-label small text-secondary mb-1">Maks. Beta (&beta;)</label>
              <input
                type="number"
                step="0.1"
                className="form-control form-control-sm bg-dark text-light border-secondary"
                placeholder="np. 1.2"
                value={maxBeta}
                onChange={(e) => setMaxBeta(e.target.value)}
              />
            </div>
          </div>
        </div>
      </div>

      {/* Tabela wyników z dynamicznym sortowaniem wielokolumnowym */}
      <div className="card bg-dark border-secondary text-light">
        <div className="card-header border-secondary d-flex justify-content-between align-items-center">
          <span className="fw-bold">
            Znalezione spółki spełniające kryteria: <span className="text-info">{filteredAndSorted.length}</span> / {items.length}
          </span>
          <span className="small text-secondary">
            Aktywne sortowanie:{' '}
            {sorts.map((s, idx) => (
              <span key={s.key} className="badge bg-secondary ms-1">
                {idx + 1}. {s.key} ({s.direction.toUpperCase()})
              </span>
            ))}
          </span>
        </div>

        <div className="card-body p-0">
          {loading ? (
            <div className="text-center py-5 text-secondary">Przeliczanie metryk skanera...</div>
          ) : (
            <div className="table-responsive">
              <table className="table table-dark table-hover table-sm align-middle mb-0">
                <thead>
                  <tr className="text-secondary small user-select-none">
                    <th
                      className="ps-3"
                      style={{ cursor: 'pointer' }}
                      onClick={(e) => handleColumnSort('ticker', e)}
                    >
                      Ticker {renderSortBadge('ticker')}
                    </th>
                    <th style={{ cursor: 'pointer' }} onClick={(e) => handleColumnSort('name', e)}>
                      Spółka {renderSortBadge('name')}
                    </th>
                    <th style={{ cursor: 'pointer' }} onClick={(e) => handleColumnSort('sector', e)}>
                      Sektor {renderSortBadge('sector')}
                    </th>
                    <th
                      className="text-end"
                      style={{ cursor: 'pointer' }}
                      onClick={(e) => handleColumnSort('currentPrice', e)}
                    >
                      Kurs {renderSortBadge('currentPrice')}
                    </th>
                    <th
                      className="text-end"
                      style={{ cursor: 'pointer' }}
                      onClick={(e) => handleColumnSort('dailyChangePct', e)}
                    >
                      1D % {renderSortBadge('dailyChangePct')}
                    </th>
                    <th
                      className="text-end"
                      style={{ cursor: 'pointer' }}
                      onClick={(e) => handleColumnSort('return1YPct', e)}
                    >
                      Zwrot 1Y {renderSortBadge('return1YPct')}
                    </th>
                    <th
                      className="text-end"
                      style={{ cursor: 'pointer' }}
                      onClick={(e) => handleColumnSort('peRatio', e)}
                    >
                      C/Z {renderSortBadge('peRatio')}
                    </th>
                    <th
                      className="text-end"
                      style={{ cursor: 'pointer' }}
                      onClick={(e) => handleColumnSort('pbRatio', e)}
                    >
                      C/WK {renderSortBadge('pbRatio')}
                    </th>
                    <th
                      className="text-end"
                      style={{ cursor: 'pointer' }}
                      onClick={(e) => handleColumnSort('evToEbitda', e)}
                    >
                      EV/EBITDA {renderSortBadge('evToEbitda')}
                    </th>
                    <th
                      className="text-end"
                      style={{ cursor: 'pointer' }}
                      onClick={(e) => handleColumnSort('dividendYield', e)}
                    >
                      Dyw. % {renderSortBadge('dividendYield')}
                    </th>
                    <th
                      className="text-end"
                      style={{ cursor: 'pointer' }}
                      onClick={(e) => handleColumnSort('netMarginPct', e)}
                    >
                      Marża Netto {renderSortBadge('netMarginPct')}
                    </th>
                    <th
                      className="text-end"
                      style={{ cursor: 'pointer' }}
                      onClick={(e) => handleColumnSort('volatilityPct', e)}
                    >
                      Zmienność &sigma; {renderSortBadge('volatilityPct')}
                    </th>
                    <th
                      className="text-end"
                      style={{ cursor: 'pointer' }}
                      onClick={(e) => handleColumnSort('beta', e)}
                    >
                      Beta &beta; {renderSortBadge('beta')}
                    </th>
                    <th
                      className="text-end pe-3"
                      style={{ cursor: 'pointer' }}
                      onClick={(e) => handleColumnSort('maxDrawdownPct', e)}
                    >
                      Max Drawdown {renderSortBadge('maxDrawdownPct')}
                    </th>
                  </tr>
                </thead>
                <tbody>
                  {filteredAndSorted.map((item) => (
                    <tr key={item.ticker}>
                      <td className="ps-3">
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
                        {item.currentPrice.toFixed(2)}{' '}
                        <small className="text-secondary">{item.currency}</small>
                      </td>
                      <td
                        className={`text-end fw-semibold ${
                          item.dailyChangePct > 0
                            ? 'text-success'
                            : item.dailyChangePct < 0
                            ? 'text-danger'
                            : ''
                        }`}
                      >
                        {item.dailyChangePct > 0 ? '+' : ''}
                        {item.dailyChangePct.toFixed(2)}%
                      </td>
                      <td
                        className={`text-end fw-bold ${
                          item.return1YPct > 0
                            ? 'text-success'
                            : item.return1YPct < 0
                            ? 'text-danger'
                            : ''
                        }`}
                      >
                        {item.return1YPct > 0 ? '+' : ''}
                        {item.return1YPct.toFixed(1)}%
                      </td>
                      <td className="text-end">{item.peRatio ? item.peRatio.toFixed(2) : '—'}</td>
                      <td className="text-end">{item.pbRatio ? item.pbRatio.toFixed(2) : '—'}</td>
                      <td className="text-end">
                        {item.evToEbitda ? item.evToEbitda.toFixed(2) : '—'}
                      </td>
                      <td className="text-end text-success">
                        {item.dividendYield ? `${item.dividendYield.toFixed(2)}%` : '0.00%'}
                      </td>
                      <td className="text-end text-info">
                        {item.netMarginPct !== null ? `${item.netMarginPct.toFixed(1)}%` : '—'}
                      </td>
                      <td className="text-end">{item.volatilityPct.toFixed(1)}%</td>
                      <td className="text-end fw-semibold">{item.beta.toFixed(2)}</td>
                      <td className="text-end pe-3 text-danger">
                        {item.maxDrawdownPct.toFixed(1)}%
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </div>
      </div>
    </div>
  );
}