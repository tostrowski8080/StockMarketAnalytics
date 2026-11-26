import React, { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { companiesApi } from '../api/companiesApi';
import { watchlistsApi } from '../api/watchlistsApi';
import { PercentChange } from '../components/common/PercentChange';
import { PriceCell } from '../components/common/PriceCell';
import { StatusView } from '../components/common/StatusView';
import { TickerBadge } from '../components/common/TickerBadge';
import { useAuth } from '../context/AuthContext';
import { useMarketStream } from '../context/MarketStreamContext';
import { useApiData } from '../hooks/useApiData';
import type { CompanySummary, Watchlist } from '../types';
import { formatCompactMoney, formatRatio } from '../utils/formatters';

export default function WatchlistsPage() {
  const { token, username } = useAuth();
  const { liveQuotes } = useMarketStream();

  const {
    data: watchlists,
    loading,
    error,
    refetch,
  } = useApiData<Watchlist[]>(
    (signal) => (token ? watchlistsApi.getAll(signal) : Promise.resolve([])),
    [token]
  );

  const [newListName, setNewListName] = useState('');
  const [editingListId, setEditingListId] = useState<number | null>(null);
  const [editingName, setEditingName] = useState('');
  const [confirmDeleteId, setConfirmDeleteId] = useState<number | null>(null);

  const [allCompanies, setAllCompanies] = useState<CompanySummary[]>([]);
  const [selectedTickerByList, setSelectedTickerByList] = useState<Record<number, string>>({});

  useEffect(() => {
    if (!token) return;
    const controller = new AbortController();
    companiesApi
      .getAll(true, controller.signal)
      .then(setAllCompanies)
      .catch(() => {});
    return () => controller.abort();
  }, [token]);

  const handleCreateList = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!newListName.trim()) return;
    await watchlistsApi.create(newListName);
    setNewListName('');
    refetch();
  };

  const handleRenameList = async (id: number) => {
    if (!editingName.trim()) return;
    await watchlistsApi.rename(id, editingName);
    setEditingListId(null);
    refetch();
  };

  const handleDeleteList = async (id: number) => {
    await watchlistsApi.delete(id);
    setConfirmDeleteId(null);
    refetch();
  };

  const handleAddTicker = async (watchlistId: number) => {
    const ticker = selectedTickerByList[watchlistId] || allCompanies[0]?.ticker || 'MSFT';
    await watchlistsApi.addCompany(watchlistId, ticker);
    refetch();
  };

  const handleRemoveTicker = async (watchlistId: number, ticker: string) => {
    await watchlistsApi.removeCompany(watchlistId, ticker);
    refetch();
  };

  if (!token) {
    return (
      <div className="row justify-content-center py-5">
        <div className="col-md-5">
          <div className="card bg-dark border-secondary text-light text-center p-4">
            <h4 className="fw-bold mb-2">Listy Obserwowanych Spółek</h4>
            <p className="text-secondary small mb-4">
              Zaloguj się lub utwórz konto, aby obserwować spółki.
            </p>
            <div className="d-flex justify-content-center gap-2">
              <Link
                to="/login"
                state={{ from: '/watchlists' }}
                className="btn btn-info text-dark fw-bold px-4"
              >
                Zaloguj się
              </Link>
              <Link
                to="/register"
                state={{ from: '/watchlists' }}
                className="btn btn-outline-light px-4"
              >
                Rejestracja
              </Link>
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
          <h4 className="fw-bold mb-0">Listy Obserwowanych Spółek</h4>
          <small className="text-secondary">
            Zalogowano jako: <strong className="text-info">{username}</strong>
          </small>
        </div>

        <form className="d-flex gap-2" onSubmit={handleCreateList}>
          <input
            type="text"
            className="form-control form-control-sm bg-black text-light border-secondary"
            placeholder="Nazwa nowej listy..."
            value={newListName}
            onChange={(e) => setNewListName(e.target.value)}
          />
          <button type="submit" className="btn btn-success btn-sm text-nowrap fw-semibold">
            + Utwórz listę
          </button>
        </form>
      </div>

      {loading && !watchlists ? (
        <StatusView loading />
      ) : error && !watchlists ? (
        <StatusView error={error} onRetry={refetch} />
      ) : !watchlists || watchlists.length === 0 ? (
        <StatusView empty emptyMessage="Nie masz jeszcze żadnej listy obserwowanych. Utwórz pierwszą powyżej." />
      ) : (
        watchlists.map((wl) => (
          <div className="card bg-dark border-secondary text-light mb-4" key={wl.id}>
            <div className="card-header border-secondary d-flex flex-wrap justify-content-between align-items-center gap-2">
              <div className="d-flex align-items-center gap-3">
                {editingListId === wl.id ? (
                  <div className="d-flex gap-2">
                    <input
                      type="text"
                      className="form-control form-control-sm bg-black text-light border-secondary"
                      value={editingName}
                      onChange={(e) => setEditingName(e.target.value)}
                    />
                    <button
                      className="btn btn-info btn-sm text-dark fw-semibold"
                      onClick={() => handleRenameList(wl.id)}
                    >
                      Zapisz
                    </button>
                    <button
                      className="btn btn-outline-secondary btn-sm text-light"
                      onClick={() => setEditingListId(null)}
                    >
                      Anuluj
                    </button>
                  </div>
                ) : (
                  <h5 className="mb-0 fw-bold">{wl.name}</h5>
                )}

                <span className="small text-secondary">
                  Średnia 1D: <PercentChange value={wl.avgDailyChangePct} badge />
                </span>
              </div>

              <div className="d-flex flex-wrap align-items-center gap-2">
                <select
                  className="form-select form-select-sm bg-black text-light border-secondary"
                  style={{ width: 210 }}
                  value={selectedTickerByList[wl.id] || allCompanies[0]?.ticker || 'MSFT'}
                  onChange={(e) =>
                    setSelectedTickerByList((prev) => ({ ...prev, [wl.id]: e.target.value }))
                  }
                >
                  {allCompanies.map((c) => (
                    <option key={c.ticker} value={c.ticker}>
                      {c.ticker} – {c.name}
                    </option>
                  ))}
                </select>
                <button className="btn btn-primary btn-sm" onClick={() => handleAddTicker(wl.id)}>
                  + Dodaj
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

                {confirmDeleteId === wl.id ? (
                  <div className="d-flex align-items-center gap-1">
                    <button
                      className="btn btn-danger btn-sm fw-bold"
                      onClick={() => handleDeleteList(wl.id)}
                    >
                      Potwierdź usunięcie
                    </button>
                    <button
                      className="btn btn-outline-secondary btn-sm text-light"
                      onClick={() => setConfirmDeleteId(null)}
                    >
                      Anuluj
                    </button>
                  </div>
                ) : (
                  <button
                    className="btn btn-outline-danger btn-sm"
                    onClick={() => setConfirmDeleteId(wl.id)}
                  >
                    Usuń listę
                  </button>
                )}
              </div>
            </div>

            <div className="card-body p-0">
              {wl.items.length === 0 ? (
                <div className="text-center py-3 text-secondary small">
                  Lista jest pusta – wybierz spółkę powyżej i kliknij „+ Dodaj”.
                </div>
              ) : (
                <div className="table-responsive">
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
                              <PriceCell price={price} currency={item.currency} />
                            </td>
                            <td className="text-end fw-bold">
                              <PercentChange value={change1d} />
                            </td>
                            <td className="text-end">
                              <PercentChange value={change1w} />
                            </td>
                            <td className="text-end">
                              {formatCompactMoney(item.dailyTurnover, item.currency)}
                            </td>
                            <td className="text-end">{formatRatio(item.peRatio)}</td>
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
              )}
            </div>
          </div>
        ))
      )}
    </div>
  );
}