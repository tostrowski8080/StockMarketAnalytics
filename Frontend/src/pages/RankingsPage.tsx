import { useState } from 'react';
import { Link } from 'react-router-dom';
import { marketApi } from '../api/marketApi';
import { PercentChange } from '../components/common/PercentChange';
import { PriceCell } from '../components/common/PriceCell';
import { StatusView } from '../components/common/StatusView';
import { TickerBadge } from '../components/common/TickerBadge';
import { useMarketStream } from '../context/MarketStreamContext';
import { useApiData } from '../hooks/useApiData';
import type { MarketRankingsResponse, RankingItem } from '../types';
import { formatCompactMoney } from '../utils/formatters';

export default function RankingsPage() {
  const [period, setPeriod] = useState<'1d' | '1w'>('1d');
  const [market, setMarket] = useState<'ALL' | 'US' | 'PL'>('ALL');
  const { liveQuotes } = useMarketStream();

  const { data, loading, error, refetch } = useApiData<MarketRankingsResponse>(
    (signal) => marketApi.getRankings(period, market, 15, signal),
    [period, market]
  );

  const renderTable = (title: string, badgeClass: string, items: RankingItem[]) => (
    <div className="card bg-dark border-secondary text-light h-100">
      <div className="card-header border-secondary d-flex justify-content-between align-items-center">
        <span className="fw-bold">{title}</span>
        <span className={`badge ${badgeClass}`}>
          {period === '1d' ? 'Dzień (1D)' : 'Tydzień (1W)'}
        </span>
      </div>
      <div className="card-body p-0">
        <div className="table-responsive">
          <table className="table table-dark table-hover table-sm table-compact align-middle mb-0 w-100">
            <thead>
              <tr className="text-secondary small">
                <th className="ps-3">Spółka</th>
                <th className="text-end">Kurs</th>
                <th className="text-end">Zmiana {period.toUpperCase()}</th>
                <th className="text-end pe-3">Wolumen / Obrót</th>
              </tr>
            </thead>
            <tbody>
              {items.map((item) => {
                const live = liveQuotes[item.ticker];
                const price = live ? live.currentPrice : item.currentPrice;
                const change =
                  live && period === '1d'
                    ? live.dailyChangePct
                    : live && period === '1w'
                    ? live.weeklyChangePct
                    : item.changePct;

                return (
                  <tr key={item.ticker}>
                    <td className="ps-3">
                      <div className="d-flex align-items-center gap-2">
                        <TickerBadge ticker={item.ticker} />
                        <Link
                          to={`/company/${encodeURIComponent(item.ticker)}`}
                          className="text-decoration-none text-light fw-semibold text-truncate"
                          style={{ maxWidth: 165 }}
                          title={item.name}
                        >
                          {item.name}
                        </Link>
                      </div>
                      <small className="text-secondary">{item.sector}</small>
                    </td>
                    <td className="text-end fw-bold">
                      <PriceCell price={price} currency={item.currency} />
                    </td>
                    <td className="text-end fw-bold">
                      <PercentChange value={change} />
                    </td>
                    <td className="text-end pe-3 small">
                      <div>{item.volume.toLocaleString()} szt.</div>
                      <div className="text-info">{formatCompactMoney(item.turnover, item.currency)}</div>
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      </div>
    </div>
  );

  return (
    <div>
      <div className="d-flex flex-wrap justify-content-between align-items-center mb-4 gap-3">
        <div>
          <h4 className="mb-0 fw-bold">Rankingi Rynkowe (Wzrosty, Spadki, Wolumen)</h4>
          <small className="text-secondary">
            Zestawienie liderów zmienności oraz aktywności inwestorów
          </small>
        </div>

        <div className="d-flex gap-3">
          <div className="btn-group btn-group-sm">
            <button
              className={`btn ${
                period === '1d' ? 'btn-info text-dark fw-bold' : 'btn-outline-secondary text-light'
              }`}
              onClick={() => setPeriod('1d')}
            >
              Dzień (1D)
            </button>
            <button
              className={`btn ${
                period === '1w' ? 'btn-info text-dark fw-bold' : 'btn-outline-secondary text-light'
              }`}
              onClick={() => setPeriod('1w')}
            >
              Tydzień (1W)
            </button>
          </div>

          <div className="btn-group btn-group-sm">
            <button
              className={`btn ${market === 'ALL' ? 'btn-primary' : 'btn-outline-secondary text-light'}`}
              onClick={() => setMarket('ALL')}
            >
              Wszystkie rynki
            </button>
            <button
              className={`btn ${market === 'US' ? 'btn-primary' : 'btn-outline-secondary text-light'}`}
              onClick={() => setMarket('US')}
            >
              USA (NYSE/NASDAQ)
            </button>
            <button
              className={`btn ${market === 'PL' ? 'btn-primary' : 'btn-outline-secondary text-light'}`}
              onClick={() => setMarket('PL')}
            >
              Polska (GPW)
            </button>
          </div>
        </div>
      </div>

      {loading && !data ? (
        <StatusView loading />
      ) : error && !data ? (
        <StatusView error={error} onRetry={refetch} />
      ) : data ? (
        <div className="row g-4">
          <div className="col-xl-4">
            {renderTable('Największe Wzrosty (Top Gainers)', 'bg-success', data.topGainers)}
          </div>
          <div className="col-xl-4">
            {renderTable('Największe Spadki (Top Losers)', 'bg-danger', data.topLosers)}
          </div>
          <div className="col-xl-4">
            {renderTable('Najwyższy Wolumen (Most Active)', 'bg-info text-dark', data.mostActive)}
          </div>
        </div>
      ) : null}
    </div>
  );
}