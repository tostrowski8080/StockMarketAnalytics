import { httpClient } from './httpClient';
import type { ActionMessageResponse, Watchlist } from '../types';

export const watchlistsApi = {
  getAll: (signal?: AbortSignal) =>
    httpClient.get<Watchlist[]>('/watchlists', { signal }).then((r) => r.data),

  create: (name: string) =>
    httpClient.post<Watchlist>('/watchlists', { name }).then((r) => r.data),

  rename: (id: number, name: string) =>
    httpClient.put(`/watchlists/${id}`, { name }).then((r) => r.data),

  delete: (id: number) => httpClient.delete(`/watchlists/${id}`),

  addCompany: (id: number, ticker: string) =>
    httpClient
      .post<ActionMessageResponse>(`/watchlists/${id}/items/${encodeURIComponent(ticker)}`)
      .then((r) => r.data),

  removeCompany: (id: number, ticker: string) =>
    httpClient.delete(`/watchlists/${id}/items/${encodeURIComponent(ticker)}`),
};