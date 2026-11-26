import { useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import { companiesApi } from '../api/companiesApi';
import { PercentChange } from '../components/common/PercentChange';
import { PriceCell } from '../components/common/PriceCell';
import { StatusView } from '../components/common/StatusView';
import { useMarketStream } from '../context/MarketStreamContext';
import { useApiData } from '../hooks/useApiData';
import type { CompanySummary } from '../types';
import { formatCompactMoney, formatRatio } from '../utils/formatters';

type CategoryFilter = 'ALL' | 'INDEX' | 'US' | 'PL';

export default function CompanyDirectoryPage() {
  const { data: companies, loading, error, refetch } = useApiData<CompanySummary[]>(
    (signal) => companiesApi.getAll(true, signal),
    []
  );
  const { liveQuotes } = useMarketStream();

  const [query, setQuery] = useState('');
  const [category, setCategory] = useState<CategoryFilter>('ALL');
  const [sector, setSector] = useState<string>('ALL');

  const sectors = useMemo(() => {
    return Array.from(
      new Set((companies ?? []).filter((c) => !c.isIndex).map((c) => c.sector))
    ).sort();
  }, [companies]);

  const filtered = useMemo(() => {
    const term = query.trim().toLowerCase();
    return (companies ?? []).filter((c) => {
      if (category === 'INDEX' && !c.isIndex) return false;
      if (category === 'US' && (c.isIndex || c.currency !== 'USD')) return false;
      if (category === 'PL' && (c.isIndex || c.currency !== 'PLN')) return false;
      if (sector !== 'ALL' && c.sector !== sector) return false;

      if (term) {
        return (
          c.ticker.toLowerCase().includes(term) ||
          c.name.toLowerCase().includes(term) ||
          c.sector.toLowerCase().includes(term)
        );
      }
      return true;
    });
  }, [companies, query, category, sector]);

  if (loading && !companies) return <StatusView loading />;
  if (error && !companies) return <StatusView error={error} onRetry={refetch} />;

  return (
    <div>
      <div className="card bg-dark border-secondary text-light mb-4 shadow-sm">
        <div className="card-body p-4">
          <div className="row align-items-center g-3">
            <div className="col-lg-5">
              <h4 className="fw-bold mb-1">Wybierz Spółkę lub Indeks do Analizy</h4>
              <p className="text-secondary small mb-0">
                Wyszukaj po symbolu (tickerze), pełnej nazwie lub sektorze gospodarki, aby otworzyć
                szczegółową kartę notowań, wskaźników i sprawozdań finansowych.
              </p>
            </div>

            <div className="col-lg-7">
              <div className="input-group input-group-lg">
                <input
                  type="text"
                  className="form-control bg-black text-light border-secondary"
                  placeholder="Wpisz ticker lub nazwę (np. AAPL, NVIDIA, PKO, CD Projekt)..."
                  value={query}
                  onChange={(e) => setQuery(e.target.value)}
                  autoFocus
                />
                {query && (
                  <button
                    type="button"
                    className="btn btn-outline-secondary text-light"
                    onClick={() => setQuery('')}
                  >
                    Wyczyść
                  </button>
                )}
              </div>
            </div>
          </div>

          <div className="d-flex flex-wrap justify-content-between align-items-center gap-3 mt-3 pt-3 border-top border-secondary">
            <div className="btn-group btn-group-sm">
              <button
                className={`btn ${
                  category === 'ALL'
                    ? 'btn-info text-dark fw-bold'
                    : 'btn-outline-secondary text-light'
                }`}
                onClick={() => setCategory('ALL')}
              >
                Wszystkie ({(companies ?? []).length})
              </button>
              <button
                className={`btn ${
                  category === 'INDEX'
                    ? 'btn-warning text-dark fw-bold'
                    : 'btn-outline-secondary text-light'
                }`}
                onClick={() => {
                  setCategory('INDEX');
                  setSector('ALL');
                }}
              >
                Indeksy
              </button>
              <button
                className={`btn ${
                  category === 'US'
                    ? 'btn-info text-dark fw-bold'
                    : 'btn-outline-secondary text-light'
                }`}
                onClick={() => setCategory('US')}
              >
                USA (NYSE / NASDAQ)
              </button>
              <button
                className={`btn ${
                  category === 'PL'
                    ? 'btn-info text-dark fw-bold'
                    : 'btn-outline-secondary text-light'
                }`}
                onClick={() => setCategory('PL')}
              >
                Polska (GPW)
              </button>
            </div>

            <div className="d-flex align-items-center gap-3">
              <div className="d-flex align-items-center gap-2">
                <label className="small text-secondary text-nowrap mb-0" htmlFor="dir-sector">
                  Sektor:
                </label>
                <select
                  id="dir-sector"
                  className="form-select form-select-sm bg-black text-light border-secondary"
                  style={{ width: 200 }}
                  value={sector}
                  disabled={category === 'INDEX'}
                  onChange={(e) => setSector(e.target.value)}
                >
                  <option value="ALL">Wszystkie sektory</option>
                  {sectors.map((s) => (
                    <option key={s} value={s}>
                      {s}
                    </option>
                  ))}
                </select>
              </div>

              <span className="small text-secondary">
                Znaleziono: <strong className="text-info">{filtered.length}</strong>
              </span>
            </div>
          </div>
        </div>
      </div>

      {filtered.length === 0 ? (
        <StatusView
          empty
          emptyMessage="Brak spółek pasujących do wpisanej frazy lub wybranych filtrów."
        />
      ) : (
        <div className="row row-cols-1 row-cols-md-2 row-cols-lg-3 row-cols-xl-4 g-3">
          {filtered.map((c) => {
            const live = liveQuotes[c.ticker];
            const price = live ? live.currentPrice : c.currentPrice;
            const change = live ? live.dailyChangePct : c.dailyChangePct;
            const turnover = live ? live.dailyTurnover : c.dailyTurnover;

            return (
              <div className="col" key={c.ticker}>
                <Link
                  to={`/company/${encodeURIComponent(c.ticker)}`}
                  className="text-decoration-none"
                >
                  <div className="card bg-dark border-secondary text-light h-100 shadow-sm">
                    <div className="card-body d-flex flex-column justify-content-between">
                      <div>
                        <div className="d-flex justify-content-between align-items-start gap-2 mb-2">
                          <div>
                            <span
                              className={`badge me-2 ${
                                c.isIndex ? 'bg-warning text-dark' : 'bg-primary'
                              }`}
                            >
                              {c.ticker}
                            </span>
                            <span className="badge bg-black border border-secondary text-secondary">
                              {c.currency}
                            </span>
                          </div>
                          <PercentChange value={change} badge />
                        </div>

                        <h6 className="fw-bold mb-1 text-truncate" title={c.name}>
                          {c.name}
                        </h6>
                        <div className="small text-secondary mb-3">{c.sector}</div>
                      </div>

                      <div>
                        <div className="fs-5 fw-bold mb-2">
                          <PriceCell price={price} currency={c.currency} />
                        </div>
                        <div className="d-flex justify-content-between small text-secondary border-top border-secondary pt-2">
                          <span>Obrót 1D: {formatCompactMoney(turnover, c.currency)}</span>
                          <span>C/Z: {c.isIndex ? '—' : formatRatio(c.peRatio)}</span>
                        </div>
                      </div>
                    </div>
                  </div>
                </Link>
              </div>
            );
          })}
        </div>
      )}
    </div>
  );
}