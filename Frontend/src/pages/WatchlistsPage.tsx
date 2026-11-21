/* eslint-disable @typescript-eslint/no-explicit-any */
import React, { useEffect, useState, useCallback } from 'react';
import { Link } from 'react-router-dom';
import { api, type Watchlist, type CompanyBasicItem } from '../api';
import { useMarket } from '../context/MarketContext';

export default function WatchlistsPage() {
  const { token, username, setAuthData, logout, liveQuotes } = useMarket();

  const [isRegisterMode, setIsRegisterMode] = useState(false);
  const [loginName, setLoginName] = useState('');
  const [password, setPassword] = useState('');
  const [authError, setAuthError] = useState('');

  const [watchlists, setWatchlists] = useState<Watchlist[]>([]);
  const [newListName, setNewListName] = useState('');
  const [editingListId, setEditingListId] = useState<number | null>(null);
  const [editingName, setEditingName] = useState('');

  const [allCompanies, setAllCompanies] = useState<CompanyBasicItem[]>([]);
  const [selectedTickerToAdd, setSelectedTickerToAdd] = useState<string>('MSFT');

  const fetchWatchlists = useCallback(() => {
    if (!token) return;
    api
      .get<Watchlist[]>('/watchlists')
      .then((res) => setWatchlists(res.data))
      .catch((err) => console.error('Błąd pobierania list obserwowanych:', err));
  }, [token]);

  useEffect(() => {
    if (token) {
      fetchWatchlists();
      api.get<CompanyBasicItem[]>('/companies').then((res) => setAllCompanies(res.data));
    }
  }, [token, fetchWatchlists]);

  const handleAuthSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setAuthError('');
    try {
      const endpoint = isRegisterMode ? '/auth/register' : '/auth/login';
      const res = await api.post(endpoint, { username: loginName, password });
      setAuthData(res.data.token, res.data.username, res.data.role);
    } catch (err: any) {
      setAuthError(err.response?.data?.message || 'Błąd autoryzacji.');
    }
  };

  const handleCreateList = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!newListName.trim()) return;
    await api.post('/watchlists', { name: newListName });
    setNewListName('');
    fetchWatchlists();
  };

  const handleRenameList = async (id: number) => {
    if (!editingName.trim()) return;
    await api.put(`/watchlists/${id}`, { name: editingName });
    setEditingListId(null);
    fetchWatchlists();
  };

  const handleDeleteList = async (id: number) => {
    await api.delete(`/watchlists/${id}`);
    fetchWatchlists();
  };

  const handleAddTicker = async (watchlistId: number) => {
    await api.post(`/watchlists/${watchlistId}/items/${encodeURIComponent(selectedTickerToAdd)}`);
    fetchWatchlists();
  };

  const handleRemoveTicker = async (watchlistId: number, ticker: string) => {
    await api.delete(`/watchlists/${watchlistId}/items/${encodeURIComponent(ticker)}`);
    fetchWatchlists();
  };

  if (!token) {
    return (
      <div className="row justify-content-center py-5">
        <div className="col-md-4">
          <div className="card bg-dark border-secondary text-light shadow">
            <div className="card-body p-4">
              <h5 className="fw-bold mb-1">
                {isRegisterMode ? 'Rejestracja Konta' : 'Logowanie do List Obserwowanych'}
              </h5>
              <p className="text-secondary small mb-3">
                Możesz też zalogować się w dowolnej chwili z prawego górnego rogu paska.
              </p>

              {authError && <div className="alert alert-danger py-2 small">{authError}</div>}

              <form onSubmit={handleAuthSubmit}>
                <div className="mb-3">
                  <label className="form-label small text-secondary">Nazwa użytkownika (Username)</label>
                  <input
                    type="text"
                    className="form-control form-control-sm bg-black text-light border-secondary"
                    placeholder="np. inwestor1 lub admin"
                    value={loginName}
                    onChange={(e) => setLoginName(e.target.value)}
                    required
                  />
                </div>
                <div className="mb-3">
                  <label className="form-label small text-secondary">Hasło</label>
                  <input
                    type="password"
                    className="form-control form-control-sm bg-black text-light border-secondary"
                    value={password}
                    onChange={(e) => setPassword(e.target.value)}
                    required
                  />
                </div>
                <button type="submit" className="btn btn-info btn-sm text-dark fw-bold w-100 mb-2">
                  {isRegisterMode ? 'Utwórz konto' : 'Zaloguj się'}
                </button>
              </form>

              <div className="text-center">
                <button
                  className="btn btn-link btn-sm text-info text-decoration-none"
                  onClick={() => setIsRegisterMode(!isRegisterMode)}
                >
                  {isRegisterMode
                    ? 'Masz już konto? Przejdź do logowania'
                    : 'Nie masz konta? Zarejestruj się'}
                </button>
              </div>
            </div>
          </div>
        </div>
      </div>
    );
  }

  return (
    <div>
      <div className="d-flex flex-wrap justify-content-between align-items-center mb-3 gap-3">
        <div>
          <h4 className="fw-bold mb-0">Moje Listy Obserwowanych Spółek (Watchlists)</h4>
          <small className="text-secondary">
            Użytkownik: <strong className="text-info">{username}</strong>
          </small>
        </div>

        <div className="d-flex gap-2">
          <form className="d-flex gap-2" onSubmit={handleCreateList}>
            <input
              type="text"
              className="form-control form-control-sm bg-dark text-light border-secondary"
              placeholder="Nazwa nowej listy..."
              value={newListName}
              onChange={(e) => setNewListName(e.target.value)}
            />
            <button type="submit" className="btn btn-success btn-sm text-nowrap">
              + Utwórz listę
            </button>
          </form>
          <button className="btn btn-outline-danger btn-sm" onClick={logout}>
            Wyloguj
          </button>
        </div>
      </div>

      {watchlists.map((wl) => (
        <div className="card bg-dark border-secondary text-light mb-4" key={wl.id}>
          <div className="card-header border-secondary d-flex flex-wrap justify-content-between align-items-center gap-2">
            <div className="d-flex align-items-center gap-3">
              {editingListId === wl.id ? (
                <div className="d-flex gap-2">
                  <input
                    type="text"
                    className="form-control form-control-sm bg-dark text-light border-secondary"
                    value={editingName}
                    onChange={(e) => setEditingName(e.target.value)}
                  />
                  <button className="btn btn-info btn-sm text-dark" onClick={() => handleRenameList(wl.id)}>
                    Zapisz
                  </button>
                </div>
              ) : (
                <h5 className="mb-0 fw-bold">{wl.name}</h5>
              )}

              <span
                className={`badge ${
                  wl.avgDailyChangePct > 0
                    ? 'bg-success'
                    : wl.avgDailyChangePct < 0
                    ? 'bg-danger'
                    : 'bg-secondary'
                }`}
              >
                Średnia zmiana 1D: {wl.avgDailyChangePct > 0 ? '+' : ''}
                {wl.avgDailyChangePct.toFixed(2)}%
              </span>
            </div>

            <div className="d-flex flex-wrap align-items-center gap-2">
              <select
                className="form-select form-select-sm bg-dark text-light border-secondary"
                style={{ width: 210 }}
                value={selectedTickerToAdd}
                onChange={(e) => setSelectedTickerToAdd(e.target.value)}
              >
                {allCompanies.map((c) => (
                  <option key={c.ticker} value={c.ticker}>
                    {c.ticker} – {c.name}
                  </option>
                ))}
              </select>
              <button className="btn btn-primary btn-sm" onClick={() => handleAddTicker(wl.id)}>
                + Dodaj spółkę
              </button>

              <button
                className="btn btn-outline-secondary btn-sm text-light"
                onClick={() => {
                  setEditingListId(wl.id);
                  setEditingName(wl.name);
                }}
              >
                Zmień nazwę
              </button>
              <button className="btn btn-outline-danger btn-sm" onClick={() => handleDeleteList(wl.id)}>
                Usuń listę
              </button>
            </div>
          </div>

          <div className="card-body p-0">
            <table className="table table-dark table-hover table-sm table-compact align-middle mb-0 w-100">
              <thead>
                <tr className="text-secondary small">
                  <th className="ps-3">Ticker</th>
                  <th>Nazwa Spółki</th>
                  <th>Sektor</th>
                  <th className="text-end">Aktualny Kurs</th>
                  <th className="text-end">Zmiana 1D</th>
                  <th className="text-end">Zmiana 1W</th>
                  <th className="text-end">Obrót 1D</th>
                  <th className="text-end">C/Z</th>
                  <th className="text-end pe-3">Akcja</th>
                </tr>
              </thead>
              <tbody>
                {wl.items.map((item) => {
                  const live = liveQuotes[item.ticker];
                  const price = live ? live.currentPrice : item.currentPrice;
                  const change1d = live ? live.dailyChangePct : item.dailyChangePct;
                  const change1w = live ? live.weeklyChangePct : item.weeklyChangePct;

                  return (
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
                        {price.toFixed(2)} {item.currency}
                      </td>
                      <td
                        className={`text-end fw-bold ${
                          change1d > 0 ? 'text-success' : change1d < 0 ? 'text-danger' : ''
                        }`}
                      >
                        {change1d > 0 ? '+' : ''}
                        {change1d.toFixed(2)}%
                      </td>
                      <td
                        className={`text-end ${
                          change1w > 0 ? 'text-success' : change1w < 0 ? 'text-danger' : ''
                        }`}
                      >
                        {change1w > 0 ? '+' : ''}
                        {change1w.toFixed(2)}%
                      </td>
                      <td className="text-end">
                        {(item.dailyTurnover / 1_000_000).toFixed(2)}M {item.currency}
                      </td>
                      <td className="text-end">{item.peRatio ? item.peRatio.toFixed(2) : '—'}</td>
                      <td className="text-end pe-3">
                        <button
                          className="btn btn-outline-danger btn-sm py-0"
                          onClick={() => handleRemoveTicker(wl.id, item.ticker)}
                        >
                          Usuń
                        </button>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        </div>
      ))}
    </div>
  );
}