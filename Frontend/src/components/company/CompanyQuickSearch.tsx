import React, { useEffect, useMemo, useRef, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { companiesApi } from '../../api/companiesApi';
import { PercentChange } from '../common/PercentChange';
import { useMarketStream } from '../../context/MarketStreamContext';
import type { CompanySummary } from '../../types';
import { formatPrice } from '../../utils/formatters';

interface CompanyQuickSearchProps {
  currentTicker?: string;
  placeholder?: string;
  autoFocus?: boolean;
}

export function CompanyQuickSearch({
  currentTicker,
  placeholder = 'Przełącz spółkę lub indeks (np. PKO, NVDA, DAX)...',
  autoFocus = false,
}: CompanyQuickSearchProps) {
  const navigate = useNavigate();
  const { liveQuotes } = useMarketStream();

  const [companies, setCompanies] = useState<CompanySummary[]>([]);
  const [query, setQuery] = useState('');
  const [isOpen, setIsOpen] = useState(false);
  const [activeIndex, setActiveIndex] = useState(0);
  const boxRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    const controller = new AbortController();
    companiesApi
      .getAll(true, controller.signal)
      .then(setCompanies)
      .catch(() => {});
    return () => controller.abort();
  }, []);

  useEffect(() => {
    const onClickOutside = (e: MouseEvent) => {
      if (boxRef.current && !boxRef.current.contains(e.target as Node)) {
        setIsOpen(false);
      }
    };
    document.addEventListener('mousedown', onClickOutside);
    return () => document.removeEventListener('mousedown', onClickOutside);
  }, []);

  const suggestions = useMemo(() => {
    const term = query.trim().toLowerCase();
    const filtered = term
      ? companies.filter(
          (c) =>
            c.ticker.toLowerCase().includes(term) ||
            c.name.toLowerCase().includes(term) ||
            c.sector.toLowerCase().includes(term)
        )
      : companies;

    return filtered.slice(0, 10);
  }, [companies, query]);

  const selectCompany = (ticker: string) => {
    setQuery('');
    setIsOpen(false);
    setActiveIndex(0);
    navigate(`/company/${encodeURIComponent(ticker)}`);
  };

  const handleKeyDown = (e: React.KeyboardEvent<HTMLInputElement>) => {
    if (!isOpen || suggestions.length === 0) return;

    if (e.key === 'ArrowDown') {
      e.preventDefault();
      setActiveIndex((prev) => (prev + 1) % suggestions.length);
    } else if (e.key === 'ArrowUp') {
      e.preventDefault();
      setActiveIndex((prev) => (prev - 1 + suggestions.length) % suggestions.length);
    } else if (e.key === 'Enter') {
      e.preventDefault();
      selectCompany(suggestions[activeIndex].ticker);
    } else if (e.key === 'Escape') {
      setIsOpen(false);
    }
  };

  return (
    <div className="position-relative w-100" ref={boxRef}>
      <div className="input-group">
        <span className="input-group-text bg-black text-info border-secondary fw-semibold">
          Szukaj
        </span>
        <input
          type="text"
          className="form-control bg-black text-light border-secondary"
          placeholder={placeholder}
          value={query}
          autoFocus={autoFocus}
          onFocus={() => setIsOpen(true)}
          onChange={(e) => {
            setQuery(e.target.value);
            setActiveIndex(0);
            setIsOpen(true);
          }}
          onKeyDown={handleKeyDown}
        />
        {query && (
          <button
            type="button"
            className="btn btn-outline-secondary text-light"
            onClick={() => {
              setQuery('');
              setActiveIndex(0);
            }}
          >
            &times;
          </button>
        )}
      </div>

      {isOpen && suggestions.length > 0 && (
        <div
          className="list-group position-absolute start-0 end-0 shadow-lg border border-secondary mt-1"
          style={{ zIndex: 1050, maxHeight: 340, overflowY: 'auto' }}
        >
          {suggestions.map((c, idx) => {
            const live = liveQuotes[c.ticker];
            const price = live ? live.currentPrice : c.currentPrice;
            const change = live ? live.dailyChangePct : c.dailyChangePct;
            const isCurrent =
              currentTicker && c.ticker.toLowerCase() === currentTicker.toLowerCase();

            return (
              <button
                key={c.ticker}
                type="button"
                className={`list-group-item list-group-item-action bg-dark text-light border-secondary py-2 px-3 text-start search-dropdown-item ${
                  idx === activeIndex ? 'active' : ''
                }`}
                onMouseDown={() => selectCompany(c.ticker)}
              >
                <div className="d-flex justify-content-between align-items-center gap-2">
                  <div className="d-flex align-items-center gap-2 text-truncate">
                    <span
                      className={`badge ${
                        c.isIndex ? 'bg-warning text-dark' : 'bg-primary'
                      }`}
                    >
                      {c.ticker}
                    </span>
                    <span className="fw-semibold text-truncate">{c.name}</span>
                    {isCurrent && (
                      <span className="badge bg-secondary" style={{ fontSize: '0.68rem' }}>
                        Otwarta
                      </span>
                    )}
                  </div>
                  <div className="d-flex align-items-center gap-2 text-nowrap small">
                    <span className="opacity-75 d-none d-sm-inline">{c.sector}</span>
                    <strong className="ms-1">{formatPrice(price, c.currency)}</strong>
                    <PercentChange value={change} />
                  </div>
                </div>
              </button>
            );
          })}
        </div>
      )}
    </div>
  );
}