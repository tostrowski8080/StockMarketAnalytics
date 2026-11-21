/* eslint-disable @typescript-eslint/no-explicit-any */
import { useEffect, useState, useCallback } from 'react';
import { api } from '../api';

export default function AdminPage() {
  const [status, setStatus] = useState<any>(null);
  const [actionMsg, setActionMsg] = useState<string>('');

  const fetchStatus = useCallback(() => {
    api
      .get('/admin/status')
      .then((res) => setStatus(res.data))
      .catch((err) => console.error('Błąd statusu admina:', err));
  }, []);

  useEffect(() => {
    fetchStatus();
    const poll = setInterval(fetchStatus, 3500);
    return () => clearInterval(poll);
  }, [fetchStatus]);

  const triggerSync = async (provider: string) => {
    try {
      const res = await api.post(`/admin/sync-history?provider=${provider}`);
      setActionMsg(res.data.message);
      fetchStatus();
    } catch (e: any) {
      setActionMsg(e.response?.data?.message || 'Błąd synchronizacji');
    }
  };

  const exportSnapshot = async () => {
    setActionMsg('Eksportowanie bazy do pliku JSON...');
    const res = await api.post('/admin/export-snapshot');
    setActionMsg(res.data.message);
    fetchStatus();
  };

  const importSnapshot = async () => {
    setActionMsg('Wczytywanie danych z pliku Snapshot...');
    try {
      const res = await api.post('/admin/import-snapshot');
      setActionMsg(res.data.message);
      fetchStatus();
    } catch (e: any) {
      setActionMsg(e.response?.data?.message || 'Brak pliku Snapshot');
    }
  };

  if (!status) {
    return <div className="text-center py-5 text-secondary">Ładowanie panelu administratora...</div>;
  }

  return (
    <div>
      <h4 className="fw-bold mb-3">Panel Administratora – Zarządzanie Bazą i Źródłami API</h4>

      <div className="row g-3 mb-4">
        <div className="col-md-3">
          <div className="card bg-dark border-secondary text-white">
            <div className="card-body">
              <h6 className="text-secondary small">Zsynchronizowane Spółki</h6>
              <h3>
                {status.databaseStats.syncedCompaniesCount} / {status.databaseStats.companiesCount}
              </h3>
            </div>
          </div>
        </div>
        <div className="col-md-3">
          <div className="card bg-dark border-secondary text-white">
            <div className="card-body">
              <h6 className="text-secondary small">Świece Historyczne (OHLCV)</h6>
              <h3 className="text-info">
                {status.databaseStats.historicalCandlesCount.toLocaleString()}
              </h3>
            </div>
          </div>
        </div>
        <div className="col-md-3">
          <div className="card bg-dark border-secondary text-white">
            <div className="card-body">
              <h6 className="text-secondary small">Punkty Sesyjne (Intraday)</h6>
              <h3 className="text-warning">
                {status.databaseStats.intradayQuotesCount.toLocaleString()}
              </h3>
            </div>
          </div>
        </div>
        <div className="col-md-3">
          <div className="card bg-dark border-secondary text-white">
            <div className="card-body">
              <h6 className="text-secondary small">Raporty Finansowe (Q + FY)</h6>
              <h3 className="text-success">
                {status.databaseStats.financialReportsCount.toLocaleString()}
              </h3>
            </div>
          </div>
        </div>
      </div>

      <div className="card bg-dark border-secondary text-white mb-4">
        <div className="card-body">
          <h5 className="card-title mb-2">Operacje na Danych Historycznych i Plikach Snapshot</h5>
          <p className="text-secondary small mb-3">
            Status: <strong className="text-light">{status.syncStatusMessage}</strong>
            {actionMsg && <span className="ms-3 badge bg-info text-dark">{actionMsg}</span>}
          </p>

          <div className="d-flex flex-wrap gap-2">
            <button
              className="btn btn-primary btn-sm"
              disabled={status.isSyncRunning}
              onClick={() => triggerSync('auto')}
            >
              1. Pobierz pełną historię i raporty (Dual-System: Yahoo + Fallback)
            </button>
            <button
              className="btn btn-outline-info btn-sm"
              disabled={status.isSyncRunning}
              onClick={() => triggerSync('stooq')}
            >
              Pobierz świece z polskiego Stooq.pl (CSV)
            </button>
            <button
              className="btn btn-outline-warning btn-sm"
              disabled={status.isSyncRunning}
              onClick={() => triggerSync('alpaca')}
            >
              Pobierz świece USA z Alpaca Markets
            </button>
            <div className="vr mx-2 bg-secondary" />
            <button
              className="btn btn-success btn-sm"
              disabled={status.isSyncRunning}
              onClick={exportSnapshot}
            >
              Eksportuj bazę do pliku Snapshot (initial-historical-snapshot.json)
            </button>
            <button
              className="btn btn-light btn-sm"
              disabled={status.isSyncRunning || !status.snapshotFileExists}
              onClick={importSnapshot}
            >
              Wczytaj bazę z pliku Snapshot ({status.snapshotFileExists ? 'Plik gotowy' : 'Brak pliku'})
            </button>
          </div>
        </div>
      </div>
    </div>
  );
}