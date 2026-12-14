import React, { useEffect, useMemo, useRef, useState } from 'react';
import { Link, NavLink, useNavigate } from 'react-router-dom';
import { companiesApi } from '../../api/companiesApi';
import { useAuth } from '../../context/AuthContext';
import type { CompanySummary } from '../../types';
import { useMarketStream } from '../../context/MarketStreamContext';

export function TopNavbar() {
  const { token, username, isAdmin, logout } = useAuth();
  const navigate = useNavigate();

  const { wsConnected, liveFeedEnabled, lastTickTime } = useMarketStream();
  const isLiveActive = wsConnected && liveFeedEnabled;

  const [companies, setCompanies] = useState<CompanySummary[]>([]);
  const [query, setQuery] = useState('');
  const [isOpen, setIsOpen] = useState(false);
  const [activeIndex, setActiveIndex] = useState(0);
  const searchBoxRef = useRef<HTMLDivElement>(null);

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
      if (searchBoxRef.current && !searchBoxRef.current.contains(e.target as Node)) {
        setIsOpen(false);
      }
    };
    document.addEventListener('mousedown', onClickOutside);
    return () => document.removeEventListener('mousedown', onClickOutside);
  }, []);

  const suggestions = useMemo(() => {
    const term = query.trim().toLowerCase();
    if (!term) return companies.slice(0, 8);
    return companies
      .filter(
        (c) =>
          c.ticker.toLowerCase().includes(term) ||
          c.name.toLowerCase().includes(term) ||
          c.sector.toLowerCase().includes(term)
      )
      .slice(0, 8);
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
    <header className="bg-black border-bottom border-secondary sticky-top">
      <div className="d-flex align-items-center justify-content-between px-3 py-2 flex-wrap flex-lg-nowrap gap-2 gap-lg-3">
        <div className="top-navbar-left d-flex align-items-center flex-wrap flex-lg-nowrap gap-2 gap-lg-3">
          <NavLink
            className="text-decoration-none fw-bold d-flex align-items-center gap-2 text-light me-1"
            to="/"
          >
            <span className="fs-6 text-nowrap">StockAnalytics</span>
          </NavLink>

          <nav className="top-navbar-nav d-flex align-items-center flex-nowrap gap-3 small">
            <NavLink
              to="/"
              end
              className={({ isActive }) =>
                `text-decoration-none text-nowrap ${isActive ? 'text-info fw-bold' : 'text-light'}`
              }
            >
              Pulpit Rynku
            </NavLink>
            <NavLink
              to="/rankings"
              className={({ isActive }) =>
                `text-decoration-none text-nowrap ${isActive ? 'text-info fw-bold' : 'text-light'}`
              }
            >
              Rankingi
            </NavLink>
            <NavLink
              to="/company"
              className={({ isActive }) =>
                `text-decoration-none text-nowrap ${isActive ? 'text-info fw-bold' : 'text-light'}`
              }
            >
              Karta Spółki
            </NavLink>
            <NavLink
              to="/screener"
              className={({ isActive }) =>
                `text-decoration-none text-nowrap ${isActive ? 'text-info fw-bold' : 'text-light'}`
              }
            >
              Skaner Spółek
            </NavLink>
            <NavLink
              to="/compare"
              className={({ isActive }) =>
                `text-decoration-none text-nowrap ${isActive ? 'text-info fw-bold' : 'text-light'}`
              }
            >
              Porównywarka
            </NavLink>
            <NavLink
              to="/watchlists"
              className={({ isActive }) =>
                `text-decoration-none text-nowrap ${isActive ? 'text-info fw-bold' : 'text-light'}`
              }
            >
              Obserwowane
            </NavLink>
            {isAdmin && (
              <NavLink
                to="/admin"
                className={({ isActive }) =>
                  `text-decoration-none text-nowrap ${isActive ? 'text-info fw-bold' : 'text-light'}`
                }
              >
                Admin
              </NavLink>
            )}
          </nav>
        </div>

        <div className="top-navbar-right d-flex align-items-center flex-wrap flex-lg-nowrap gap-2">
          <div className="position-relative top-navbar-search" ref={searchBoxRef}>
            <input
              type="text"
              className="form-control form-control-sm bg-dark text-light border-secondary py-1"
              style={{ fontSize: '0.8rem' }}
              placeholder="Szukaj spółki (np. PKO, NVDA)..."
              value={query}
              onFocus={() => setIsOpen(true)}
              onChange={(e) => {
                setQuery(e.target.value);
                setActiveIndex(0);
                setIsOpen(true);
              }}
              onKeyDown={handleKeyDown}
            />
            {isOpen && suggestions.length > 0 && (
              <div
                className="list-group position-absolute start-0 end-0 shadow-lg border border-secondary mt-1"
                style={{ zIndex: 1050, maxHeight: 280, overflowY: 'auto' }}
              >
                {suggestions.map((c, idx) => (
                  <button
                    key={c.ticker}
                    type="button"
                    className={`list-group-item list-group-item-action bg-dark text-light border-secondary py-1 px-2 small text-start search-dropdown-item ${
                      idx === activeIndex ? 'active' : ''
                    }`}
                    onMouseDown={() => selectCompany(c.ticker)}
                  >
                    <div className="d-flex justify-content-between align-items-center">
                      <strong>{c.ticker}</strong>
                      <span className="opacity-75" style={{ fontSize: '0.72rem' }}>
                        {c.currency}
                      </span>
                    </div>
                    <div className="text-truncate" style={{ fontSize: '0.75rem' }}>
                      {c.name}
                    </div>
                  </button>
                ))}
              </div>
            )}
          </div>

          <span
            className={`badge d-flex align-items-center gap-1 ${
              isLiveActive
                ? 'bg-success bg-opacity-25 text-success border border-success'
                : 'bg-secondary bg-opacity-25 text-secondary border border-secondary'
            }`}
            style={{ fontSize: '0.72rem' }}
            title={
              isLiveActive
                ? `Strumień notowań aktywny${lastTickTime ? ` (ostatnia aktualizacja: ${lastTickTime})` : ''}`
                : !wsConnected
                ? 'Brak połączenia z serwerem SignalR'
                : 'Pobieranie notowań bieżących wstrzymane w Panelu Administratora (tryb OFFLINE)'
            }
          >
            <span
              className={`rounded-circle ${isLiveActive ? 'bg-success' : 'bg-secondary'}`}
              style={{ width: 7, height: 7, display: 'inline-block' }}
            />
            {isLiveActive ? 'LIVE' : 'OFFLINE'}
          </span>

          {token ? (
            <div className="d-flex align-items-center gap-1 ms-1">
              <span
                className={`badge ${
                  isAdmin ? 'bg-warning text-dark' : 'bg-dark border border-secondary text-info'
                }`}
                style={{ fontSize: '0.75rem' }}
              >
                {username}
              </span>
              <button
                className="btn btn-outline-secondary btn-sm py-0 px-2 text-light"
                style={{ fontSize: '0.75rem' }}
                onClick={logout}
              >
                Wyloguj
              </button>
            </div>
          ) : (
            <div className="d-flex align-items-center gap-1 ms-1">
              <Link
                to="/login"
                className="btn btn-outline-info btn-sm py-0 px-2 text-nowrap"
                style={{ fontSize: '0.75rem' }}
              >
                Zaloguj
              </Link>
              <Link
                to="/register"
                className="btn btn-outline-secondary btn-sm py-0 px-2 text-light text-nowrap"
                style={{ fontSize: '0.75rem' }}
              >
                Rejestracja
              </Link>
            </div>
          )}
        </div>
      </div>
    </header>
  );
}