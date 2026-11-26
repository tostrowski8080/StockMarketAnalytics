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