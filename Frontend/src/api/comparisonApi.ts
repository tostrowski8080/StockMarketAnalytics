import { httpClient } from './httpClient';
import type { ComparisonResponse } from '../types';

export const comparisonApi = {
  compare: (tickers: string[], range: string, financialPeriod: 'FY' | 'Q', signal?: AbortSignal) =>
    httpClient
      .get<ComparisonResponse>('/comparison', {
        params: {
          tickers: tickers.join(','),
          range,
          financialPeriod,
        },
        signal,
      })
      .then((r) => r.data),
};