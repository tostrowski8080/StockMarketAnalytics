import { httpClient } from './httpClient';
import type {
  ChartPoint,
  CompanyProfileResponse,
  CompanySummary,
  FinancialReportItem,
  ScreenerItem,
} from '../types';

export const companiesApi = {
  getAll: (includeIndices = true, signal?: AbortSignal) =>
    httpClient
      .get<CompanySummary[]>('/companies', { params: { includeIndices }, signal })
      .then((r) => r.data),

  getScreener: (signal?: AbortSignal) =>
    httpClient.get<ScreenerItem[]>('/companies/screener', { signal }).then((r) => r.data),

  getProfile: (ticker: string, signal?: AbortSignal) =>
    httpClient
      .get<CompanyProfileResponse>(`/companies/${encodeURIComponent(ticker)}`, { signal })
      .then((r) => r.data),

  getChart: (ticker: string, range: string, signal?: AbortSignal) =>
    httpClient
      .get<ChartPoint[]>(`/companies/${encodeURIComponent(ticker)}/chart`, {
        params: { range },
        signal,
      })
      .then((r) => r.data),

  getFinancials: (ticker: string, period: 'Q' | 'FY', signal?: AbortSignal) =>
    httpClient
      .get<FinancialReportItem[]>(`/companies/${encodeURIComponent(ticker)}/financials`, {
        params: { period },
        signal,
      })
      .then((r) => r.data),
};