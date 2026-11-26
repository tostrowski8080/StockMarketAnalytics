export interface DatabaseStats {
  companiesCount: number;
  syncedCompaniesCount: number;
  historicalCandlesCount: number;
  intradayQuotesCount: number;
  financialReportsCount: number;
}

export interface AdminSystemStatus {
  startupMode: string;
  alpacaConfigured: boolean;
  snapshotFileExists: boolean;
  isSyncRunning: boolean;
  syncStatusMessage: string;
  syncProgress: {
    processedCount: number;
    totalCount: number;
  };
  lastHistoricalSyncUtc: string | null;
  databaseStats: DatabaseStats;
}

export interface ActionMessageResponse {
  message: string;
}export interface DatabaseStats {
  companiesCount: number;
  syncedCompaniesCount: number;
  historicalCandlesCount: number;
  intradayQuotesCount: number;
  financialReportsCount: number;
}

export interface AdminSystemStatus {
  startupMode: string;
  alpacaConfigured: boolean;
  snapshotFileExists: boolean;
  isSyncRunning: boolean;
  syncStatusMessage: string;
  syncProgress: {
    processedCount: number;
    totalCount: number;
  };
  lastHistoricalSyncUtc: string | null;
  databaseStats: DatabaseStats;
}

export interface ActionMessageResponse {
  message: string;
}