import React, { useMemo, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { companiesApi } from '../api/companiesApi';
import { PercentChange } from '../components/common/PercentChange';
import { PriceCell } from '../components/common/PriceCell';
import { StatusView } from '../components/common/StatusView';
import { TickerBadge } from '../components/common/TickerBadge';
import { useMarketStream } from '../context/MarketStreamContext';
import { useApiData } from '../hooks/useApiData';
import type { ScreenerItem } from '../types';
import { formatRatio, formatCompactMoney } from '../utils/formatters';

type SortKey = keyof ScreenerItem;

interface SortConfig {
  key: SortKey;
  direction: 'asc' | 'desc';
}

export default function ScreenerPage() {
  const navigate = useNavigate();
  const { data: items, loading, error, refetch } = useApiData<ScreenerItem[]>(
    (signal) => companiesApi.getScreener(signal),
    []
  );
  const { liveQuotes } = useMarketStream();

  const [searchText, setSearchText] = useState('');
  const [marketFilter, setMarketFilter] = useState<'ALL' | 'USD' | 'PLN'>('ALL');
  const [sectorFilter, setSectorFilter] = useState<string>('ALL');
  const [maxPe, setMaxPe] = useState<string>('');
  const [maxPb, setMaxPb] = useState<string>('');
  const [maxEvEbitda, setMaxEvEbitda] = useState<string>('');
  const [minDivYield, setMinDivYield] = useState<string>('');
  const [minNetMargin, setMinNetMargin] = useState<string>('');
  const [minReturn1Y, setMinReturn1Y] = useState<string>('');
  const [maxBeta, setMaxBeta] = useState<string>('');
  const [selectedTickers, setSelectedTickers] = useState<string[]>([]);
  const [sorts, setSorts] = useState<SortConfig[]>([{ key: 'marketCap', direction: 'desc' }]);

  const sectors = useMemo(
    () => Array.from(new Set((items ?? []).map((i) => i.sector))).sort(),
    [items]
  );

  const toggleSelectTicker = (ticker: string) => {
    setSelectedTickers((prev) => {
      if (prev.includes(ticker)) return prev.filter((t) => t !== ticker);
      if (prev.length >= 5) return prev;
      return [...prev, ticker];
    });
  };

  const handleColumnSort = (key: SortKey, e: React.MouseEvent) => {
    setSorts((prev) => {
      const existingIdx = prev.findIndex((s) => s.key === key);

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

      if (existingIdx === 0 && prev.length === 1) {
        return [{ key, direction: prev[0].direction === 'asc' ? 'desc' : 'asc' }];
      }
      return [{ key, direction: 'desc' }];
    });
  };

  const resetFilters = () => {
    setSearchText('');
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
    const source = items ?? [];
    const term = searchText.trim().toLowerCase();

    const merged = source.map((item) => {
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
      if (term && !i.ticker.toLowerCase().includes(term) && !i.name.toLowerCase().includes(term))
        return false;
      if (marketFilter !== 'ALL' && i.currency !== marketFilter) return false;
      if (sectorFilter !== 'ALL' && i.sector !== sectorFilter) return false;
      if (maxPe !== '' && (i.peRatio === null || i.peRatio <= 0 || i.peRatio > Number(maxPe)))
        return false;
      if (maxPb !== '' && (i.pbRatio === null || i.pbRatio <= 0 || i.pbRatio > Number(maxPb)))
        return false;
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

        if (cmp !== 0) return s.direction === 'asc' ? cmp : -cmp;
      }
      return 0;
    });
  }, [
    items,
    liveQuotes,
    searchText,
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
          <h4 className="fw-bold mb-0">Skaner Spółek</h4>
          <small className="text-secondary">
            Przytrzymaj <kbd>Shift</kbd> i kliknij nagłówki, aby sortować po wielu kolumnach naraz.
          </small>
        </div>

        <div className="d-flex flex-wrap gap-2">
          <button className="btn btn-outline-info btn-sm" onClick={() => applyPreset('value')}>
            Niska Wycena (C/Z &lt; 20)
          </button>
          <button className="btn btn-outline-success btn-sm" onClick={() => applyPreset('growth_it')}>
            Liderzy IT (Marża &gt; 15%, 1Y &gt; 10%)
          </button>
          <button className="btn btn-outline-warning btn-sm" onClick={() => applyPreset('dividend')}>
            Dywidendowe (DY &gt; 2.5%)
          </button>
          <button className="btn btn-outline-light btn-sm" onClick={() => applyPreset('low_risk')}>
            Niska Beta (&beta; &le; 1.0)
          </button>
          <button className="btn btn-secondary btn-sm" onClick={resetFilters}>
            Wyczyść
          </button>
        </div>
      </div>

      <div className="card bg-dark border-secondary text-light mb-3">
        <div className="card-body py-3">
          <div className="row g-2">
            <div className="col-md-2">
              <label className="form-label small text-secondary mb-1">Nazwa / Ticker</label>
              <input
                type="text"
                className="form-control form-control-sm bg-black text-light border-secondary"
                placeholder="Filtruj..."
                value={searchText}
                onChange={(e) => setSearchText(e.target.value)}
              />
            </div>

            <div className="col-md-1">
              <label className="form-label small text-secondary mb-1">Rynek</label>
              <select
                className="form-select form-select-sm bg-black text-light border-secondary"
                value={marketFilter}
                onChange={(e) => setMarketFilter(e.target.value as 'ALL' | 'USD' | 'PLN')}
              >
                <option value="ALL">Wszystkie</option>
                <option value="USD">USA</option>
                <option value="PLN">GPW</option>
              </select>
            </div>

            <div className="col-md-2">
              <label className="form-label small text-secondary mb-1">Sektor</label>
              <select
                className="form-select form-select-sm bg-black text-light border-secondary"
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
                className="form-control form-control-sm bg-black text-light border-secondary"
                placeholder="20"
                value={maxPe}
                onChange={(e) => setMaxPe(e.target.value)}
              />
            </div>

            <div className="col-md-1">
              <label className="form-label small text-secondary mb-1">Maks. C/WK</label>
              <input
                type="number"
                className="form-control form-control-sm bg-black text-light border-secondary"
                placeholder="5"
                value={maxPb}
                onChange={(e) => setMaxPb(e.target.value)}
              />
            </div>

            <div className="col-md-1">
              <label className="form-label small text-secondary mb-1">EV/EBITDA</label>
              <input
                type="number"
                className="form-control form-control-sm bg-black text-light border-secondary"
                placeholder="15"
                value={maxEvEbitda}
                onChange={(e) => setMaxEvEbitda(e.target.value)}
              />
            </div>

            <div className="col-md-1">
              <label className="form-label small text-secondary mb-1">Min. Dyw.%</label>
              <input
                type="number"
                step="0.5"
                className="form-control form-control-sm bg-black text-light border-secondary"
                placeholder="2"
                value={minDivYield}
                onChange={(e) => setMinDivYield(e.target.value)}
              />
            </div>

            <div className="col-md-1">
              <label className="form-label small text-secondary mb-1">Marża %</label>
              <input
                type="number"
                className="form-control form-control-sm bg-black text-light border-secondary"
                placeholder="15"
                value={minNetMargin}
                onChange={(e) => setMinNetMargin(e.target.value)}
              />
            </div>

            <div className="col-md-1">
              <label className="form-label small text-secondary mb-1">Zwrot 1Y%</label>
              <input
                type="number"
                className="form-control form-control-sm bg-black text-light border-secondary"
                placeholder="10"
                value={minReturn1Y}
                onChange={(e) => setMinReturn1Y(e.target.value)}
              />
            </div>

            <div className="col-md-1">
              <label className="form-label small text-secondary mb-1">Maks. &beta;</label>
              <input
                type="number"
                step="0.1"
                className="form-control form-control-sm bg-black text-light border-secondary"
                placeholder="1.2"
                value={maxBeta}
                onChange={(e) => setMaxBeta(e.target.value)}
              />
            </div>
          </div>
        </div>
      </div>

      <div className="card bg-dark border-secondary text-light">
        <div className="card-header border-secondary d-flex flex-wrap justify-content-between align-items-center gap-2">
          <div className="d-flex align-items-center gap-3">
            <span className="fw-bold">
              Wyniki: <span className="text-info">{filteredAndSorted.length}</span> /{' '}
              {(items ?? []).length}
            </span>

            {selectedTickers.length > 0 && (
              <div className="d-flex align-items-center gap-2">
                <button
                  className="btn btn-info btn-sm text-dark fw-bold py-0"
                  disabled={selectedTickers.length < 2}
                  onClick={() =>
                    navigate(`/compare?tickers=${selectedTickers.map(encodeURIComponent).join(',')}`)
                  }
                >
                  Porównaj zaznaczone ({selectedTickers.length}/5)
                </button>
                <button
                  className="btn btn-link btn-sm text-secondary py-0 text-decoration-none"
                  onClick={() => setSelectedTickers([])}
                >
                  Odznacz
                </button>
              </div>
            )}
          </div>

          <span className="small text-secondary">
            Sortowanie:{' '}
            {sorts.map((s, idx) => (
              <span key={s.key} className="badge bg-secondary ms-1">
                {idx + 1}. {s.key} ({s.direction.toUpperCase()})
              </span>
            ))}
          </span>
        </div>

        <div className="card-body p-0">
          {loading && !items ? (
            <StatusView loading />
          ) : error && !items ? (
            <StatusView error={error} onRetry={refetch} />
          ) : (
            <div className="table-responsive">
              <table className="table table-dark table-hover table-sm table-compact align-middle mb-0 w-100">
                <thead>
                  <tr className="text-secondary small user-select-none">
                    <th className="ps-2 text-center" title="Zaznacz 2-5 spółek do porównywarki">
                      Por.
                    </th>
                    <th style={{ cursor: 'pointer' }} onClick={(e) => handleColumnSort('ticker', e)}>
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
                    <th className="text-end" style={{ cursor: 'pointer' }} onClick={(e) => handleColumnSort('marketCap', e)}>
                      Kapit. {renderSortBadge('marketCap')}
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
                      Dyw.% {renderSortBadge('dividendYield')}
                    </th>
                    <th
                      className="text-end"
                      style={{ cursor: 'pointer' }}
                      onClick={(e) => handleColumnSort('netMarginPct', e)}
                    >
                      Marża {renderSortBadge('netMarginPct')}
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
                      MDD {renderSortBadge('maxDrawdownPct')}
                    </th>
                  </tr>
                </thead>
                <tbody>
                  {filteredAndSorted.map((item) => {
                    const checked = selectedTickers.includes(item.ticker);
                    return (
                      <tr key={item.ticker}>
                        <td className="ps-2 text-center">
                          <input
                            type="checkbox"
                            className="form-check-input"
                            checked={checked}
                            disabled={!checked && selectedTickers.length >= 5}
                            onChange={() => toggleSelectTicker(item.ticker)}
                          />
                        </td>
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
                          <PriceCell price={item.currentPrice} currency={item.currency} />
                        </td>
                        <td className="text-end text-secondary">{formatCompactMoney(item.marketCap, item.currency)}</td>
                        <td className="text-end fw-semibold">
                          <PercentChange value={item.dailyChangePct} />
                        </td>
                        <td className="text-end fw-bold">
                          <PercentChange value={item.return1YPct} digits={1} />
                        </td>
                        <td className="text-end">{formatRatio(item.peRatio)}</td>
                        <td className="text-end">{formatRatio(item.pbRatio)}</td>
                        <td className="text-end">{formatRatio(item.evToEbitda)}</td>
                        <td className="text-end text-success">
                          {item.dividendYield ? `${item.dividendYield.toFixed(2)}%` : '0.00%'}
                        </td>
                        <td className="text-end text-info">
                          {formatRatio(item.netMarginPct, '%')}
                        </td>
                        <td className="text-end">{item.volatilityPct.toFixed(1)}%</td>
                        <td className="text-end fw-semibold">{item.beta.toFixed(2)}</td>
                        <td className="text-end pe-3 text-danger">
                          {item.maxDrawdownPct.toFixed(1)}%
                        </td>
                      </tr>
                    );
                  })}
                </tbody>
              </table>
            </div>
          )}
        </div>
      </div>
    </div>
  );
}