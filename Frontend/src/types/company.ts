export interface CompanySummary {
  ticker: string;
  name: string;
  sector: string;
  currency: string;
  isIndex: boolean;
  currentPrice: number;
  dailyChangePct: number;
  weeklyChangePct: number;
  dailyVolume: number;
  dailyTurnover: number;
  marketCap: number;
  peRatio: number | null;
  pbRatio: number | null;
  evToEbitda: number | null;
  dividendYield: number | null;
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