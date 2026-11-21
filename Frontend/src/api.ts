/* eslint-disable @typescript-eslint/no-explicit-any */
import axios from 'axios';

export const api = axios.create({
  baseURL: '/api',
});

api.interceptors.request.use((config) => {
  const token = localStorage.getItem('jwt_token');
  if (token) {
    config.headers.Authorization = `Bearer ${token}`;
  }
  return config;
});

export interface LiveQuoteBroadcast {
  ticker: string;
  name: string;
  currency: string;
  isIndex: boolean;
  currentPrice: number;
  dailyChangePct: number;
  weeklyChangePct: number;
  dailyVolume: number;
  dailyTurnover: number;
  peRatio: number | null;
  lastUpdated: string;
}

export interface SparklinePoint {
  time: string;
  price: number;
}

export interface IndexCard {
  ticker: string;
  name: string;
  currency: string;
  currentPrice: number;
  dailyChangePct: number;
  dailyHigh: number;
  dailyLow: number;
  sparkline: SparklinePoint[];
}

export interface SectorTurnover {
  sector: string;
  currency: string;
  totalTurnover: number;
  sharePct: number;
  companiesCount: number;
  avgChangePct: number;
}

export interface MarketBreadth {
  advancing: number;
  declining: number;
  unchanged: number;
  totalCompanies: number;
}

export interface RankingItem {
  ticker: string;
  name: string;
  sector: string;
  currency: string;
  currentPrice: number;
  changePct: number;
  volume: number;
  turnover: number;
  peRatio: number | null;
}

export interface MarketOverviewResponse {
  serverTimeUtc: string;
  indices: IndexCard[];
  breadth: MarketBreadth;
  sectorTurnoverUsd: SectorTurnover[];
  sectorTurnoverPln: SectorTurnover[];
  topTurnoverLeaders: RankingItem[];
}

export interface MarketRankingsResponse {
  period: string;
  market: string;
  topGainers: RankingItem[];
  topLosers: RankingItem[];
  mostActive: RankingItem[];
}

export interface SectorBenchmark {
  sector: string;
  peerCount: number;
  avgPeRatio: number | null;
  avgPbRatio: number | null;
  avgEvToEbitda: number | null;
  avgDividendYield: number | null;
}

export interface CompanyProfileResponse {
  ticker: string;
  name: string;
  sector: string;
  currency: string;
  isIndex: boolean;
  currentPrice: number;
  previousClose: number;
  dailyOpen: number;
  dailyHigh: number;
  dailyLow: number;
  dailyChangePct: number;
  weeklyChangePct: number;
  dailyVolume: number;
  weeklyVolume: number;
  dailyTurnover: number;
  marketCap: number;
  sharesOutstanding: number;
  peRatio: number | null;
  pbRatio: number | null;
  evToEbitda: number | null;
  dividendYield: number | null;
  high52Week: number;
  low52Week: number;
  return1YPct: number;
  volatilityPct: number;
  beta: number;
  maxDrawdownPct: number;
  netMarginPct: number | null;
  benchmarkTicker: string;
  lastUpdated: string;
  sectorBenchmark: SectorBenchmark;
}

export interface ChartPoint {
  timeLabel: string;
  unixTimestamp: number;
  open: number;
  high: number;
  low: number;
  close: number;
  volume: number;
}

export interface FinancialReportItem {
  periodLabel: string;
  periodType: string;
  fiscalYear: number;
  fiscalQuarter: number | null;
  reportDate: string;
  revenue: number;
  revenueYoYPct: number | null;
  netIncome: number;
  netIncomeYoYPct: number | null;
  ebitda: number;
  totalDebt: number;
  cashAndEquiv: number;
  totalEquity: number;
  netMarginPct: number | null;
  debtToEquityRatio: number | null;
}

export interface ScreenerItem {
  ticker: string;
  name: string;
  sector: string;
  currency: string;
  currentPrice: number;
  dailyChangePct: number;
  weeklyChangePct: number;
  return1YPct: number;
  marketCap: number;
  dailyTurnover: number;
  peRatio: number | null;
  pbRatio: number | null;
  evToEbitda: number | null;
  dividendYield: number | null;
  netMarginPct: number | null;
  debtToEquityRatio: number | null;
  volatilityPct: number;
  beta: number;
  maxDrawdownPct: number;
}

export interface ComparisonCompanyMeta {
  ticker: string;
  name: string;
  sector: string;
  currency: string;
  currentPrice: number;
  dailyChangePct: number;
  periodReturnPct: number;
  marketCap: number;
  peRatio: number | null;
  pbRatio: number | null;
  evToEbitda: number | null;
  dividendYield: number | null;
  netMarginPct: number | null;
  volatilityPct: number;
  beta: number;
  maxDrawdownPct: number;
}

export interface ComparisonResponse {
  range: string;
  financialPeriod: string;
  companies: ComparisonCompanyMeta[];
  normalizedPriceSeries: Record<string, any>[];
  indexed100PriceSeries: Record<string, any>[];
  financialSeries: Record<string, any>[];
}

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

export interface CompanyBasicItem {
  ticker: string;
  name: string;
  sector: string;
  currency: string;
  isIndex: boolean;
  currentPrice: number;
  dailyChangePct: number;
}