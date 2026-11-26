import axios from 'axios';

export function formatPrice(value: number, currency?: string): string {
  if (!Number.isFinite(value) || value <= 0) return '—';
  const formatted = value.toLocaleString(undefined, {
    minimumFractionDigits: 2,
    maximumFractionDigits: 2,
  });
  return currency ? `${formatted} ${currency}` : formatted;
}

export function formatCompactMoney(value: number, currency = ''): string {
  if (!Number.isFinite(value) || value === 0) return '—';
  const abs = Math.abs(value);
  const suffix = currency ? ` ${currency}` : '';

  if (abs >= 1_000_000_000) {
    return `${(value / 1_000_000_000).toFixed(2)} mld${suffix}`;
  }
  if (abs >= 1_000_000) {
    return `${(value / 1_000_000).toFixed(2)}M${suffix}`;
  }
  if (abs >= 1_000) {
    return `${(value / 1_000).toFixed(1)}k${suffix}`;
  }
  return `${value.toFixed(2)}${suffix}`;
}

export function formatRatio(value: number | null | undefined, suffix = ''): string {
  if (value === null || value === undefined || !Number.isFinite(value)) return '—';
  return `${value.toFixed(2)}${suffix}`;
}

export function formatSignedPercent(value: number | null | undefined, digits = 2): string {
  if (value === null || value === undefined || !Number.isFinite(value)) return '—';
  return `${value > 0 ? '+' : ''}${value.toFixed(digits)}%`;
}

export function getApiErrorMessage(error: unknown, fallback = 'Wystąpił błąd komunikacji z serwerem.'): string {
  if (axios.isAxiosError(error)) {
    const data = error.response?.data as { message?: string; detail?: string; title?: string } | undefined;
    return data?.message || data?.detail || data?.title || fallback;
  }
  if (error instanceof Error) return error.message;
  return fallback;
}