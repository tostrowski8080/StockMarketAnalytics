import { httpClient } from './httpClient';
import type { MarketOverviewResponse, MarketRankingsResponse } from '../types';

export const marketApi = {
  getOverview: (signal?: AbortSignal) =>
    httpClient.get<MarketOverviewResponse>('/market/overview', { signal }).then((r) => r.data),

  getRankings: (period: '1d' | '1w', market: 'ALL' | 'US' | 'PL', limit = 15, signal?: AbortSignal) =>
    httpClient
      .get<MarketRankingsResponse>('/market/rankings', {
        params: { period, market, limit },
        signal,
      })
      .then((r) => r.data),
};