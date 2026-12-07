/* eslint-disable react-hooks/set-state-in-effect */
import React, { useEffect, useRef, useState } from 'react';
import { adminApi, type PlProviderOption, type UsProviderOption, type PlLiveProviderOption, type UsLiveProviderOption } from '../api/adminApi';
import { StatusView } from '../components/common/StatusView';
import { useApiData } from '../hooks/useApiData';
import type { AdminSystemStatus } from '../types';
import { getApiErrorMessage } from '../utils/formatters';

export default function AdminPage() {
  const { data: status, loading, error, refetch } = useApiData<AdminSystemStatus>(
    (signal) => adminApi.getStatus(signal),
    [],
    3500
  );

  const [liveUsProvider, setLiveUsProvider] = useState<UsLiveProviderOption>('auto');
  const [livePlProvider, setLivePlProvider] = useState<PlLiveProviderOption>('auto');
  const [liveInitialized, setLiveInitialized] = useState(false);

  const [usProvider, setUsProvider] = useState<UsProviderOption>('auto');
  const [plProvider, setPlProvider] = useState<PlProviderOption>('auto');
  const [includeFundamentals, setIncludeFundamentals] = useState<boolean>(true);

  const [selectedFile, setSelectedFile] = useState<File | null>(null);
  const fileInputRef = useRef<HTMLInputElement>(null);

  const [confirmClear, setConfirmClear] = useState(false);
  const [busyAction, setBusyAction] = useState<string | null>(null);
  const [feedback, setFeedback] = useState<{ type: 'info' | 'success' | 'danger'; text: string } | null>(null);

  useEffect(() => {
    if (status && !liveInitialized) {
        setLiveUsProvider(status.liveUsProvider as UsLiveProviderOption);
        setLivePlProvider(status.livePlProvider as PlLiveProviderOption);
        setLiveInitialized(true);
        }
    }, [status, liveInitialized]);

    const handleSaveLiveSettings = async () => {
      setFeedback(null);
      setBusyAction('live');
      try {
        const res = await adminApi.updateLiveSettings(liveUsProvider, livePlProvider);
        setFeedback({ type: 'success', text: res.message });
        refetch();
      } catch (err) {
        setFeedback({ type: 'danger', text: getApiErrorMessage(err) });
      } finally {
        setBusyAction(null);
      }
    };

  const handleSync = async () => {
    setFeedback(null);
    setBusyAction('sync');
    try {
      const res = await adminApi.syncHistory(usProvider, plProvider, includeFundamentals);
      setFeedback({ type: 'info', text: res.message });
      refetch();
    } catch (err) {
      setFeedback({ type: 'danger', text: getApiErrorMessage(err) });
    } finally {
      setBusyAction(null);
    }
  };

  const handleDownloadSnapshot = async () => {
    setFeedback(null);
    setBusyAction('download');
    try {
      await adminApi.downloadSnapshot();
      setFeedback({ type: 'success', text: 'Rozpoczęto pobieranie pliku Snapshot JSON na dysk.' });
      refetch();
    } catch (err) {
      setFeedback({ type: 'danger', text: getApiErrorMessage(err) });
    } finally {
      setBusyAction(null);
    }
  };

  const handleUploadSnapshot = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!selectedFile) return;

    setFeedback(null);
    setBusyAction('upload');
    try {
      const res = await adminApi.uploadSnapshot(selectedFile);
      setFeedback({ type: 'success', text: res.message });
      setSelectedFile(null);
      if (fileInputRef.current) fileInputRef.current.value = '';
      refetch();
    } catch (err) {
      setFeedback({ type: 'danger', text: getApiErrorMessage(err) });
    } finally {
      setBusyAction(null);
    }
  };

  const handleClearHistorical = async () => {
    setFeedback(null);
    setBusyAction('clear');
    try {
      const res = await adminApi.clearHistoricalData();
      setFeedback({ type: 'success', text: res.message });
      setConfirmClear(false);
      refetch();
    } catch (err) {
      setFeedback({ type: 'danger', text: getApiErrorMessage(err) });
    } finally {
      setBusyAction(null);
    }
  };

  if (loading && !status) {
    return <StatusView loading />;
  }

  if (error && !status) {
    return <StatusView error={error} onRetry={refetch} />;
  }

  if (!status) return null;

  const isLocked = status.isSyncRunning || busyAction !== null;
  const progressPct =
    status.syncProgress.totalCount > 0
      ? Math.round((status.syncProgress.processedCount / status.syncProgress.totalCount) * 100)
      : 0;

  return (
    <div>
      <div className="d-flex flex-wrap justify-content-between align-items-center mb-3 gap-2">
        <div>
          <h4 className="fw-bold mb-0">Panel Administratora</h4>
          <small className="text-secondary">
            Tryb startowy: <strong className="text-info">{status.startupMode}</strong> | Klucze Alpaca Markets:{' '}
            <strong className={status.alpacaConfigured ? 'text-success' : 'text-warning'}>
              {status.alpacaConfigured ? 'Skonfigurowane' : 'Brak kluczy'}
            </strong>
          </small>
        </div>
      </div>

      {feedback && (
        <div className={`alert alert-${feedback.type} py-2 small d-flex justify-content-between align-items-center`}>
          <span>{feedback.text}</span>
          <button
            type="button"
            className="btn-close btn-close-white"
            style={{ fontSize: '0.65rem' }}
            onClick={() => setFeedback(null)}
          />
        </div>
      )}

      <div className="row g-3 mb-4">
        <div className="col-md-3">
          <div className="card bg-dark border-secondary text-white">
            <div className="card-body py-3">
              <div className="text-secondary small">Zsynchronizowane Spółki</div>
              <h3 className="mb-0">
                {status.databaseStats.syncedCompaniesCount} / {status.databaseStats.companiesCount}
              </h3>
            </div>
          </div>
        </div>
        <div className="col-md-3">
          <div className="card bg-dark border-secondary text-white">
            <div className="card-body py-3">
              <div className="text-secondary small">Świece Historyczne (OHLCV)</div>
              <h3 className="text-info mb-0">
                {status.databaseStats.historicalCandlesCount.toLocaleString()}
              </h3>
            </div>
          </div>
        </div>
        <div className="col-md-3">
          <div className="card bg-dark border-secondary text-white">
            <div className="card-body py-3">
              <div className="text-secondary small">Punkty Sesyjne (Intraday)</div>
              <h3 className="text-warning mb-0">
                {status.databaseStats.intradayQuotesCount.toLocaleString()}
              </h3>
            </div>
          </div>
        </div>
        <div className="col-md-3">
          <div className="card bg-dark border-secondary text-white">
            <div className="card-body py-3">
              <div className="text-secondary small">Raporty Finansowe (Q + FY)</div>
              <h3 className="text-success mb-0">
                {status.databaseStats.financialReportsCount.toLocaleString()}
              </h3>
            </div>
          </div>
        </div>
      </div>

      <div className="card bg-dark border-secondary text-light mb-4">
        <div className="card-header border-secondary d-flex justify-content-between align-items-center">
          <span className="fw-bold">1. Pobieranie Danych Historycznych z Zewnętrznych API</span>
          <span className="small text-secondary">
            Status: <strong className="text-light">{status.syncStatusMessage}</strong>
          </span>
        </div>
        <div className="card-body">
          {status.isSyncRunning && status.syncProgress.totalCount > 0 && (
            <div className="mb-3">
              <div className="d-flex justify-content-between small mb-1">
                <span className="text-info">{status.syncStatusMessage}</span>
                <span>
                  {status.syncProgress.processedCount} / {status.syncProgress.totalCount} ({progressPct}%)
                </span>
              </div>
              <div className="progress bg-secondary" style={{ height: 10 }}>
                <div
                  className="progress-bar progress-bar-striped progress-bar-animated bg-info"
                  style={{ width: `${progressPct}%` }}
                />
              </div>
            </div>
          )}

          <div className="row g-4 mb-3">
            <div className="col-md-6">
              <div className="p-3 rounded border border-secondary bg-black bg-opacity-25 h-100">
                <h6 className="fw-bold text-info mb-2">Rynek Amerykański (USA – NYSE / NASDAQ)</h6>
                <p className="text-secondary small mb-2">
                  Wybierz źródło świec historycznych OHLCV dla amerykańskich spółek oraz głównych indeksów:
                </p>
                <select
                  className="form-select form-select-sm bg-dark text-light border-secondary"
                  value={usProvider}
                  onChange={(e) => setUsProvider(e.target.value as UsProviderOption)}
                  disabled={isLocked}
                >
                  <option value="auto">Auto (Dual-System: Yahoo Finance + Fallback Alpaca / Stooq)</option>
                  <option value="yahoo">Yahoo Finance API (v8/chart)</option>
                  <option value="alpaca" disabled={!status.alpacaConfigured}>
                    Alpaca Markets API v2 (IEX){!status.alpacaConfigured ? ' – brak kluczy w .env' : ''}
                  </option>
                  <option value="none">Pomiń rynek USA (nie pobieraj)</option>
                </select>
              </div>
            </div>

            <div className="col-md-6">
              <div className="p-3 rounded border border-secondary bg-black bg-opacity-25 h-100">
                <h6 className="fw-bold text-warning mb-2">Polska Giełda (GPW Warszawa – WIG20)</h6>
                <p className="text-secondary small mb-2">
                  Wybierz źródło świec historycznych OHLCV dla polskich spółek:
                </p>
                <select
                  className="form-select form-select-sm bg-dark text-light border-secondary"
                  value={plProvider}
                  onChange={(e) => setPlProvider(e.target.value as PlProviderOption)}
                  disabled={isLocked}
                >
                  <option value="auto">Auto (Dual-System: Yahoo Finance + Fallback Stooq.pl)</option>
                  <option value="yahoo">Yahoo Finance API (.WA)</option>
                  <option value="stooq">Stooq.pl (polskie pliki CSV)</option>
                  <option value="none">Pomiń rynek polski (nie pobieraj)</option>
                </select>
              </div>
            </div>
          </div>

          <div className="d-flex flex-wrap justify-content-between align-items-center gap-3">
            <div className="form-check">
              <input
                id="chk-fundamentals"
                className="form-check-input"
                type="checkbox"
                checked={includeFundamentals}
                onChange={(e) => setIncludeFundamentals(e.target.checked)}
                disabled={isLocked}
              />
              <label className="form-check-label small" htmlFor="chk-fundamentals">
                Pobierz również sprawozdania finansowe (Q + FY) oraz wskaźniki wyceny (Yahoo Finance)
              </label>
            </div>

            <button
              className="btn btn-primary btn-sm fw-semibold px-4"
              disabled={isLocked || (usProvider === 'none' && plProvider === 'none')}
              onClick={handleSync}
            >
              {status.isSyncRunning ? 'Synchronizacja w toku' : 'Uruchom pobieranie danych historycznych'}
            </button>
          </div>
        </div>
      </div>

      <div className="card bg-dark border-secondary text-light mb-4">
      <div className="card-header border-secondary d-flex justify-content-between align-items-center">
        <span className="fw-bold">2. Pobieranie Danych Bieżących (Strumień Live)</span>
        <span className={`badge ${status.isLiveFeedEnabled ? 'bg-success' : 'bg-secondary'}`}>
          {status.isLiveFeedEnabled ? 'Tryb LIVE aktywny' : 'Tryb OFFLINE (wstrzymany)'}
        </span>
      </div>
      <div className="card-body">
        <div className="row g-4 mb-3">
          <div className="col-md-6">
            <div className="p-3 rounded border border-secondary bg-black bg-opacity-25 h-100">
              <h6 className="fw-bold text-info mb-2">Rynek Amerykański (USA – Live)</h6>
              <select
                className="form-select form-select-sm bg-dark text-light border-secondary"
                value={liveUsProvider}
                onChange={(e) => setLiveUsProvider(e.target.value as UsLiveProviderOption)}
                disabled={busyAction !== null}
              >
                <option value="auto">Auto (Alpaca Batch + Fallback Yahoo)</option>
                <option value="alpaca" disabled={!status.alpacaConfigured}>
                  Alpaca Markets API v2 (IEX){!status.alpacaConfigured ? ' – brak kluczy w .env' : ''}
                </option>
                <option value="yahoo">Yahoo Finance API (v8/chart)</option>
                <option value="none">Pomiń rynek USA (nie pobieraj)</option>
              </select>
            </div>
          </div>
          <div className="col-md-6">
            <div className="p-3 rounded border border-secondary bg-black bg-opacity-25 h-100">
              <h6 className="fw-bold text-warning mb-2">Polska Giełda (GPW – Live)</h6>
              <select
                className="form-select form-select-sm bg-dark text-light border-secondary"
                value={livePlProvider}
                onChange={(e) => setLivePlProvider(e.target.value as PlLiveProviderOption)}
                disabled={busyAction !== null}
              >
                <option value="auto">Auto (Yahoo Finance + Fallback Stooq.pl)</option>
                <option value="yahoo">Yahoo Finance API (.WA)</option>
                <option value="stooq">Stooq.pl (CSV)</option>
                <option value="none">Pomiń rynek polski (nie pobieraj)</option>
              </select>
            </div>
          </div>
        </div>
        <div className="d-flex flex-wrap justify-content-between align-items-center gap-2">
          <small className="text-secondary">
            Pominięcie obu rynków przełącza aplikację w tryb <strong>OFFLINE</strong> (wstrzymuje zapytania workera w tle).
          </small>
          <button
            className="btn btn-info btn-sm text-dark fw-bold px-4"
            disabled={busyAction !== null}
            onClick={handleSaveLiveSettings}
          >
            {busyAction === 'live' ? 'Zapisywanie...' : 'Zastosuj ustawienia Live'}
          </button>
        </div>
      </div>
    </div>

      <div className="row g-4 mb-4">
        <div className="col-lg-6">
          <div className="card bg-dark border-secondary text-light h-100">
            <div className="card-header border-secondary fw-bold">
              3. Eksport Bazy do Pliku (Download Snapshot JSON)
            </div>
            <div className="card-body d-flex flex-column justify-content-between">
              <p className="text-secondary small mb-3">
                Generuje zrzut aktualnych świec OHLCV, punktów sesyjnych i raportów finansowych z bazy
                danych i pobiera go jako plik <code>.json</code>.
              </p>
              <div>
                <button
                  className="btn btn-success btn-sm fw-semibold"
                  disabled={isLocked}
                  onClick={handleDownloadSnapshot}
                >
                  {busyAction === 'download' ? 'Generowanie pliku' : 'Pobierz Snapshot'}
                </button>
              </div>
            </div>
          </div>
        </div>

        <div className="col-lg-6">
          <div className="card bg-dark border-secondary text-light h-100">
            <div className="card-header border-secondary fw-bold">
              4. Import Bazy z Pliku (Upload Snapshot JSON)
            </div>
            <div className="card-body">
              <p className="text-secondary small mb-3">
                Wgraj wcześniej wyeksportowany plik <code>.json</code>, aby natychmiast bazę danych bez
                odpytywania zewnętrznych API giełdowych.
              </p>
              <form className="d-flex flex-wrap gap-2 align-items-center" onSubmit={handleUploadSnapshot}>
                <input
                  ref={fileInputRef}
                  type="file"
                  accept=".json,application/json"
                  className="form-control form-control-sm bg-black text-light border-secondary"
                  style={{ maxWidth: 320 }}
                  onChange={(e) => setSelectedFile(e.target.files?.[0] ?? null)}
                  disabled={isLocked}
                />
                <button
                  type="submit"
                  className="btn btn-info btn-sm text-dark fw-bold"
                  disabled={isLocked || !selectedFile}
                >
                  {busyAction === 'upload' ? 'Importowanie' : 'Wgraj i zaimportuj'}
                </button>
              </form>
            </div>
          </div>
        </div>
      </div>

      <div className="card bg-dark border-danger text-light">
        <div className="card-header border-danger text-danger fw-bold">
          5. Czyszczenie Danych Historycznych w Bazie
        </div>
        <div className="card-body d-flex flex-wrap justify-content-between align-items-center gap-3">
          <p className="text-secondary small mb-0">
            Usuwa wszystkie rekordy z tabel <code>HistoricalCandles</code>, <code>IntradayQuotes</code> oraz{' '}
            <code>FinancialReports</code>. Słownik spółek, konta użytkowników oraz ich listy obserwowanych pozostają
            nienaruszone.
          </p>

          {confirmClear ? (
            <div className="d-flex align-items-center gap-2">
              <span className="small text-warning fw-semibold">Czy na pewno usunąć historię?</span>
              <button
                className="btn btn-danger btn-sm fw-bold"
                disabled={isLocked}
                onClick={handleClearHistorical}
              >
                {busyAction === 'clear' ? 'Czyszczenie' : 'Tak, wyczyść bazę'}
              </button>
              <button
                className="btn btn-outline-secondary btn-sm text-light"
                disabled={isLocked}
                onClick={() => setConfirmClear(false)}
              >
                Anuluj
              </button>
            </div>
          ) : (
            <button
              className="btn btn-outline-danger btn-sm fw-semibold"
              disabled={isLocked}
              onClick={() => setConfirmClear(true)}
            >
              Wyczyść dane historyczne
            </button>
          )}
        </div>
      </div>
    </div>
  );
}