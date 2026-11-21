/* eslint-disable @typescript-eslint/no-explicit-any */
import React, { useEffect, useState } from 'react';
import { BrowserRouter, Routes, Route, NavLink, useNavigate, Navigate } from 'react-router-dom';
import 'bootstrap/dist/css/bootstrap.min.css';
import { MarketProvider, useMarket } from './context/MarketContext';
import { api, type CompanyBasicItem } from './api';
import MarketOverviewPage from './pages/MarketOverviewPage';
import RankingsPage from './pages/RankingsPage';
import ScreenerPage from './pages/ScreenerPage';
import CompanyProfilePage from './pages/CompanyProfilePage';
import ComparisonPage from './pages/ComparisonPage';
import WatchlistsPage from './pages/WatchlistsPage';
import AdminPage from './pages/AdminPage';

function TopNavbar() {
  const { wsConnected, lastTickTime, token, username, isAdmin, setAuthData, logout } = useMarket();
  const [companies, setCompanies] = useState<CompanyBasicItem[]>([]);
  const navigate = useNavigate();

  // Kompaktowy popup logowania/rejestracji na pasku
  const [showAuthPopup, setShowAuthPopup] = useState(false);
  const [isRegister, setIsRegister] = useState(false);
  const [loginInput, setLoginInput] = useState('');
  const [passInput, setPassInput] = useState('');
  const [authErr, setAuthErr] = useState('');

  useEffect(() => {
    api
      .get<CompanyBasicItem[]>('/companies')
      .then((res) => setCompanies(res.data))
      .catch(() => {});
  }, []);

  const handleQuickAuth = async (e: React.FormEvent) => {
    e.preventDefault();
    setAuthErr('');
    try {
      const endpoint = isRegister ? '/auth/register' : '/auth/login';
      const res = await api.post(endpoint, { username: loginInput, password: passInput });
      setAuthData(res.data.token, res.data.username, res.data.role);
      setShowAuthPopup(false);
      setLoginInput('');
      setPassInput('');
    } catch (err: any) {
      setAuthErr(err.response?.data?.message || 'Błąd logowania');
    }
  };

  return (
    <header className="bg-black border-bottom border-secondary sticky-top">
      <div className="d-flex align-items-center justify-content-between px-3 py-2 flex-nowrap gap-3">
        {/* Lewa strona: Logo + Jednoliniowe menu */}
        <div className="d-flex align-items-center flex-nowrap gap-3">
          <NavLink
            className="text-decoration-none fw-bold d-flex align-items-center gap-2 text-light me-2"
            to="/"
          >
            <span className="badge bg-info text-dark">SPA</span>
            <span className="fs-6 text-nowrap">StockAnalytics</span>
          </NavLink>

          <nav className="d-flex align-items-center flex-nowrap gap-3 small">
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
              to="/company/AAPL"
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

            {/* Zakładka Admin widoczna TYLKO po zalogowaniu jako Admin */}
            {isAdmin && (
              <NavLink
                to="/admin"
                className={({ isActive }) =>
                  `badge text-decoration-none text-nowrap ${
                    isActive ? 'bg-warning text-dark' : 'bg-secondary text-warning'
                  }`
                }
              >
                Panel Admina
              </NavLink>
            )}
          </nav>
        </div>

        {/* Prawa strona: Wyszukiwarka + Status SignalR + Kompaktowe Logowanie */}
        <div className="d-flex align-items-center flex-nowrap gap-2 position-relative">
          <select
            className="form-select form-select-sm bg-dark text-light border-secondary py-1"
            style={{ width: 200, fontSize: '0.8rem' }}
            defaultValue=""
            onChange={(e) => {
              if (e.target.value) {
                navigate(`/company/${encodeURIComponent(e.target.value)}`);
              }
            }}
          >
            <option value="" disabled>
              Szukaj spółki / indeksu...
            </option>
            {companies.map((c) => (
              <option key={c.ticker} value={c.ticker}>
                {c.ticker} – {c.name}
              </option>
            ))}
          </select>

          <span
            className={`badge ${wsConnected ? 'bg-success' : 'bg-danger'}`}
            style={{ fontSize: '0.72rem' }}
            title={lastTickTime ? `Ostatni tick: ${lastTickTime}` : 'SignalR'}
          >
            {wsConnected ? 'LIVE' : 'OFFLINE'}
          </span>

          {/* Sekcja konta użytkownika (mniejsza niż reszta) */}
          {token ? (
            <div className="d-flex align-items-center gap-1 ms-1">
              <span
                className={`badge ${isAdmin ? 'bg-warning text-dark' : 'bg-dark border border-secondary text-info'}`}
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
              <button
                className="btn btn-outline-info btn-sm py-0 px-2 text-nowrap"
                style={{ fontSize: '0.75rem' }}
                onClick={() => {
                  setIsRegister(false);
                  setShowAuthPopup(!showAuthPopup);
                  setAuthErr('');
                }}
              >
                Zaloguj
              </button>
              <button
                className="btn btn-outline-secondary btn-sm py-0 px-2 text-light text-nowrap"
                style={{ fontSize: '0.75rem' }}
                onClick={() => {
                  setIsRegister(true);
                  setShowAuthPopup(true);
                  setAuthErr('');
                }}
              >
                Rejestracja
              </button>
            </div>
          )}

          {/* Rozwijane małe okienko logowania/rejestracji pod paskiem */}
          {showAuthPopup && !token && (
            <div
              className="card bg-dark border-secondary text-light shadow-lg position-absolute end-0"
              style={{ top: '115%', width: 260, zIndex: 1050 }}
            >
              <div className="card-body p-3">
                <div className="d-flex justify-content-between align-items-center mb-2">
                  <strong className="small text-info">
                    {isRegister ? 'Rejestracja konta' : 'Szybkie logowanie'}
                  </strong>
                  <button
                    type="button"
                    className="btn-close btn-close-white"
                    style={{ fontSize: '0.6rem' }}
                    onClick={() => setShowAuthPopup(false)}
                  />
                </div>

                {authErr && <div className="alert alert-danger py-1 px-2 small mb-2">{authErr}</div>}

                <form onSubmit={handleQuickAuth}>
                  <input
                    type="text"
                    className="form-control form-control-sm bg-black text-light border-secondary mb-2"
                    placeholder="Login (np. admin)"
                    value={loginInput}
                    onChange={(e) => setLoginInput(e.target.value)}
                    required
                  />
                  <input
                    type="password"
                    className="form-control form-control-sm bg-black text-light border-secondary mb-2"
                    placeholder="Hasło (np. admin123)"
                    value={passInput}
                    onChange={(e) => setPassInput(e.target.value)}
                    required
                  />
                  <button type="submit" className="btn btn-info btn-sm text-dark fw-bold w-100">
                    {isRegister ? 'Zarejestruj' : 'Zaloguj się'}
                  </button>
                </form>
              </div>
            </div>
          )}
        </div>
      </div>
    </header>
  );
}

function AdminRouteGuard({ children }: { children: React.ReactNode }) {
  const { isAdmin } = useMarket();
  if (!isAdmin) {
    return <Navigate to="/" replace />;
  }
  return <>{children}</>;
}

export default function App() {
  return (
    <MarketProvider>
      <BrowserRouter>
        <div className="bg-dark text-light min-vh-100 w-100 d-flex flex-column">
          <TopNavbar />
          <main className="w-100 px-3 py-3 flex-grow-1">
            <Routes>
              <Route path="/" element={<MarketOverviewPage />} />
              <Route path="/rankings" element={<RankingsPage />} />
              <Route path="/screener" element={<ScreenerPage />} />
              <Route path="/company/:ticker" element={<CompanyProfilePage />} />
              <Route path="/compare" element={<ComparisonPage />} />
              <Route path="/watchlists" element={<WatchlistsPage />} />
              <Route
                path="/admin"
                element={
                  <AdminRouteGuard>
                    <AdminPage />
                  </AdminRouteGuard>
                }
              />
            </Routes>
          </main>
        </div>
      </BrowserRouter>
    </MarketProvider>
  );
}