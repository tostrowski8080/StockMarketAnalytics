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

export type ComparisonSeriesPoint = Record<string, string | number>;

export interface ComparisonResponse {
  range: string;
  financialPeriod: string;
  companies: ComparisonCompanyMeta[];
  normalizedPriceSeries: ComparisonSeriesPoint[];
  indexed100PriceSeries: ComparisonSeriesPoint[];
  financialSeries: ComparisonSeriesPoint[];
}