import { httpClient } from './httpClient';
import type { ActionMessageResponse, AdminSystemStatus } from '../types';

export type UsProviderOption = 'auto' | 'yahoo' | 'alpaca' | 'stooq' | 'none';
export type PlProviderOption = 'auto' | 'yahoo' | 'stooq' | 'none';

export type UsLiveProviderOption = 'auto' | 'yahoo' | 'alpaca' | 'none';
export type PlLiveProviderOption = 'auto' | 'yahoo' | 'stooq' | 'none';

export const adminApi = {
  getStatus: (signal?: AbortSignal) =>
    httpClient.get<AdminSystemStatus>('/admin/status', { signal }).then((r) => r.data),

    updateLiveSettings: (usProvider: UsLiveProviderOption, plProvider: PlLiveProviderOption) =>
      httpClient
        .put<ActionMessageResponse>('/admin/live-settings', { usProvider, plProvider })
        .then((r) => r.data),

  syncHistory: (usProvider: UsProviderOption, plProvider: PlProviderOption, includeFundamentals: boolean) =>
    httpClient
      .post<ActionMessageResponse>('/admin/sync-history', null, {
        params: { usProvider, plProvider, includeFundamentals },
      })
      .then((r) => r.data),

  clearHistoricalData: () =>
    httpClient.delete<ActionMessageResponse>('/admin/historical-data').then((r) => r.data),

  downloadSnapshot: async (): Promise<void> => {
    const response = await httpClient.get<Blob>('/admin/export-snapshot', {
      responseType: 'blob',
    });

    const disposition = response.headers['content-disposition'] as string | undefined;
    const match = disposition?.match(/filename\*=UTF-8''([^;]+)|filename="?([^";]+)"?/i);
    const fileName = (match?.[1] ? decodeURIComponent(match[1]) : match?.[2])?.trim()
      || 'stock-analytics-snapshot.json';

    const blobUrl = URL.createObjectURL(response.data);
    const link = document.createElement('a');
    link.href = blobUrl;
    link.download = fileName;
    document.body.appendChild(link);
    link.click();
    link.remove();
    URL.revokeObjectURL(blobUrl);
  },

  uploadSnapshot: (file: File) => {
    const formData = new FormData();
    formData.append('file', file);
    return httpClient
      .post<ActionMessageResponse>('/admin/import-snapshot', formData, {
        headers: { 'Content-Type': 'multipart/form-data' },
      })
      .then((r) => r.data);
  },
};