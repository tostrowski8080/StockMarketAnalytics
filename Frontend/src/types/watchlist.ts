export interface WatchlistItem {
  ticker: string;
  name: string;
  sector: string;
  currency: string;
  currentPrice: number;
  dailyChangePct: number;
  weeklyChangePct: number;
  dailyVolume: number;
  dailyTurnover: number;
  peRatio: number | null;
  addedAt: string;
}

export interface Watchlist {
  id: number;
  name: string;
  createdAt: string;
  avgDailyChangePct: number;
  avgWeeklyChangePct: number;
  items: WatchlistItem[];
}