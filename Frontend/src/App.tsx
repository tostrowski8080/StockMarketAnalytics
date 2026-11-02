import { useEffect, useState, useCallback } from 'react';
import axios from 'axios';
import * as signalR from '@microsoft/signalr';
import 'bootstrap/dist/css/bootstrap.min.css';

interface CompanyRow {
  ticker: string;
  name: string;
  sector: string;
  currency: string;
  isIndex: boolean;
  currentPrice: number;
  dailyChangePct: number;
  weeklyChangePct: number;
  dailyVolume: number;
  dailyTurnover: number;
  peRatio: number | null;
  pbRatio: number | null;
  evToEbitda: number | null;
  dividendYield: number | null;
  isHistoricalDataSynced: boolean;
  lastUpdated: string;
}

interface SystemStatus {
  startupMode: string;
  alpacaConfigured: boolean;
  snapshotFileExists: boolean;
  isSyncRunning: boolean;
  syncStatusMessage: string;
  syncProgress: { processedCount: number; totalCount: number };
  databaseStats: {
    companiesCount: number;
    syncedCompaniesCount: number;
    historicalCandlesCount: number;
    intradayQuotesCount: number;
    financialReportsCount: number;
  };
  companies: CompanyRow[];
}

export default function App() {
  const [status, setStatus] = useState<SystemStatus | null>(null);
  const [wsConnected, setWsConnected] = useState<boolean>(false);
  const [lastLiveTick, setLastLiveTick] = useState<string>('Oczekiwanie na kolejny cykl workera...');
  const [actionMsg, setActionMsg] = useState<string>('');

  const fetchStatus = useCallback(() => {
    axios.get<SystemStatus>('/api/admin/status')
      .then(res => setStatus(res.data))
      .catch(err => console.error('Błąd pobierania statusu:', err));
  }, []);

  useEffect(() => {
    fetchStatus();
    const poll = setInterval(fetchStatus, 4000);

    const connection = new signalR.HubConnectionBuilder()
      .withUrl('/hubs/market')
      .withAutomaticReconnect()
      .build();

    connection.on('Connected', () => setWsConnected(true));

    connection.on('MarketQuotesUpdated', (updates: CompanyRow[]) => {
      setWsConnected(true);
      setLastLiveTick(`Odebrano aktualizację dla ${updates.length} podmiotów (${new Date().toLocaleTimeString()})`);
      setStatus(prev => {
        if (!prev) return prev;
        const map = new Map(updates.map(u => [u.ticker, u]));
        return {
          ...prev,
          companies: prev.companies.map(c => {
            const u = map.get(c.ticker);
            return u ? { ...c, ...u } : c;
          })
        };
      });
    });

    connection.start()
      .then(() => setWsConnected(true))
      .catch(() => setWsConnected(false));

    return () => {
      clearInterval(poll);
      connection.stop();
    };
  }, [fetchStatus]);

  const triggerSync = async (provider: string) => {
    try {
      const res = await axios.post(`/api/admin/sync-history?provider=${provider}`);
      setActionMsg(res.data.message);
      fetchStatus();
    } catch (e: any) {
      setActionMsg(e.response?.data?.message || 'Błąd uruchamiania synchronizacji');
    }
  };

  const exportSnapshot = async () => {
    setActionMsg('Eksportowanie bazy do pliku JSON...');
    const res = await axios.post('/api/admin/export-snapshot');
    setActionMsg(res.data.message);
    fetchStatus();
  };

  const importSnapshot = async () => {
    setActionMsg('Wczytywanie danych z pliku Snapshot...');
    try {
      const res = await axios.post('/api/admin/import-snapshot');
      setActionMsg(res.data.message);
      fetchStatus();
    } catch (e: any) {
      setActionMsg(e.response?.data?.message || 'Brak pliku Snapshot');
    }
  };

  return (
    <div className="bg-dark text-light min-vh-100 py-4">
      <div className="container-fluid px-4">
        <div className="d-flex justify-content-between align-items-center mb-4 border-bottom border-secondary pb-3">
          <div>
            <h2 className="mb-0">Stock Market Analytics – Etap 3: Silnik Danych & Panel Admina</h2>
            <small className="text-secondary">
              Tryb startowy: <strong className="text-info">{status?.startupMode}</strong> | 
              Alpaca API (USA): <strong className={status?.alpacaConfigured ? 'text-success' : 'text-warning'}>
                {status?.alpacaConfigured ? 'Aktywne (Batch Mode)' : 'Fallback -> Yahoo Finance'}
              </strong> | 
              SignalR Live: <strong className={wsConnected ? 'text-success' : 'text-danger'}>
                {wsConnected ? 'Połączono' : 'Rozłączono'}
              </strong> ({lastLiveTick})
            </small>
          </div>
        </div>

        {/* Statystyki Bazy Danych */}
        {status && (
          <div className="row g-3 mb-4">
            <div className="col-md-3">
              <div className="card bg-secondary bg-opacity-25 text-white border-secondary">
                <div className="card-body">
                  <h6 className="text-secondary">Zsynchronizowane Spółki</h6>
                  <h3>{status.databaseStats.syncedCompaniesCount} / {status.databaseStats.companiesCount}</h3>
                </div>
              </div>
            </div>
            <div className="col-md-3">
              <div className="card bg-secondary bg-opacity-25 text-white border-secondary">
                <div className="card-body">
                  <h6 className="text-secondary">Świece Historyczne (5 lat OHLCV)</h6>
                  <h3 className="text-info">{status.databaseStats.historicalCandlesCount.toLocaleString()}</h3>
                </div>
              </div>
            </div>
            <div className="col-md-3">
              <div className="card bg-secondary bg-opacity-25 text-white border-secondary">
                <div className="card-body">
                  <h6 className="text-secondary">Notowania Sesyjne (Intraday)</h6>
                  <h3 className="text-warning">{status.databaseStats.intradayQuotesCount.toLocaleString()}</h3>
                </div>
              </div>
            </div>
            <div className="col-md-3">
              <div className="card bg-secondary bg-opacity-25 text-white border-secondary">
                <div className="card-body">
                  <h6 className="text-secondary">Raporty Finansowe (Q + FY)</h6>
                  <h3 className="text-success">{status.databaseStats.financialReportsCount.toLocaleString()}</h3>
                </div>
              </div>
            </div>
          </div>
        )}

        {/* Panel Sterowania Administratora (Dane Historyczne & Snapshot) */}
        <div className="card bg-secondary bg-opacity-10 text-white border-secondary mb-4">
          <div className="card-body">
            <h5 className="card-title mb-2">Zarządzanie Danymi Historycznymi (Na żądanie Administratora)</h5>
            <p className="text-secondary small mb-3">
              Status: <strong className="text-light">{status?.syncStatusMessage}</strong>
              {actionMsg && <span className="ms-3 badge bg-info text-dark">{actionMsg}</span>}
            </p>
            <div className="d-flex flex-wrap gap-2">
              <button
                className="btn btn-primary btn-sm"
                disabled={status?.isSyncRunning}
                onClick={() => triggerSync('auto')}
              >
                1. Pobierz pełną historię i raporty (Dual-System: Yahoo + Fallback)
              </button>
              <button
                className="btn btn-outline-info btn-sm"
                disabled={status?.isSyncRunning}
                onClick={() => triggerSync('stooq')}
              >
                Pobierz świece z polskiego Stooq.pl (CSV)
              </button>
              <button
                className="btn btn-outline-warning btn-sm"
                disabled={status?.isSyncRunning}
                onClick={() => triggerSync('alpaca')}
              >
                Pobierz świece USA z Alpaca Markets
              </button>
              <div className="vr mx-2 bg-secondary"></div>
              <button
                className="btn btn-success btn-sm"
                disabled={status?.isSyncRunning}
                onClick={exportSnapshot}
              >
                Eksportuj bazę do pliku Snapshot (initial-historical-snapshot.json)
              </button>
              <button
                className="btn btn-light btn-sm"
                disabled={status?.isSyncRunning || !status?.snapshotFileExists}
                onClick={importSnapshot}
              >
                Wczytaj bazę z pliku Snapshot ({status?.snapshotFileExists ? 'Plik gotowy' : 'Brak pliku'})
              </button>
            </div>
          </div>
        </div>

        {/* Tabela podglądu notowań na żywo i wskaźników */}
        <div className="table-responsive">
          <table className="table table-dark table-hover table-sm align-middle border-secondary">
            <thead>
              <tr className="text-secondary">
                <th>Ticker</th>
                <th>Nazwa</th>
                <th>Sektor</th>
                <th className="text-end">Kurs</th>
                <th className="text-end">Zmiana 1D</th>
                <th className="text-end">Zmiana 1W</th>
                <th className="text-end">Wolumen 1D</th>
                <th className="text-end">Obrót 1D</th>
                <th className="text-end">C/Z</th>
                <th className="text-end">C/WK</th>
                <th className="text-end">EV/EBITDA</th>
                <th className="text-end">Dywidenda</th>
                <th className="text-center">Historia</th>
              </tr>
            </thead>
            <tbody>
              {status?.companies.map(c => (
                <tr key={c.ticker}>
                  <td>
                    <span className={`badge ${c.isIndex ? 'bg-warning text-dark' : 'bg-primary'}`}>
                      {c.ticker}
                    </span>
                  </td>
                  <td className="fw-semibold">{c.name}</td>
                  <td className="text-secondary small">{c.sector}</td>
                  <td className="text-end fw-bold">
                    {c.currentPrice > 0 ? `${c.currentPrice.toFixed(2)} ${c.currency}` : '—'}
                  </td>
                  <td className={`text-end fw-semibold ${c.dailyChangePct > 0 ? 'text-success' : c.dailyChangePct < 0 ? 'text-danger' : ''}`}>
                    {c.dailyChangePct > 0 ? '+' : ''}{c.dailyChangePct.toFixed(2)}%
                  </td>
                  <td className={`text-end ${c.weeklyChangePct > 0 ? 'text-success' : c.weeklyChangePct < 0 ? 'text-danger' : ''}`}>
                    {c.weeklyChangePct > 0 ? '+' : ''}{c.weeklyChangePct.toFixed(2)}%
                  </td>
                  <td className="text-end">{c.dailyVolume.toLocaleString()}</td>
                  <td className="text-end">{c.dailyTurnover > 0 ? `${(c.dailyTurnover / 1_000_000).toFixed(2)}M ${c.currency}` : '—'}</td>
                  <td className="text-end">{c.peRatio ? c.peRatio.toFixed(2) : '—'}</td>
                  <td className="text-end">{c.pbRatio ? c.pbRatio.toFixed(2) : '—'}</td>
                  <td className="text-end">{c.evToEbitda ? c.evToEbitda.toFixed(2) : '—'}</td>
                  <td className="text-end">{c.dividendYield ? `${c.dividendYield.toFixed(2)}%` : '—'}</td>
                  <td className="text-center">
                    {c.isHistoricalDataSynced
                      ? <span className="badge bg-success">TAK</span>
                      : <span className="badge bg-secondary">Tylko Live</span>}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>
    </div>
  );
}