/* eslint-disable react-refresh/only-export-components */
import React, { createContext, useContext, useEffect, useState } from 'react';
import * as signalR from '@microsoft/signalr';
import type { LiveQuoteBroadcast } from '../types';

interface MarketStreamContextValue {
  wsConnected: boolean;
  liveQuotes: Record<string, LiveQuoteBroadcast>;
  lastTickTime: string | null;
}

const MarketStreamContext = createContext<MarketStreamContextValue>({
  wsConnected: false,
  liveQuotes: {},
  lastTickTime: null,
});

export const MarketStreamProvider: React.FC<{ children: React.ReactNode }> = ({ children }) => {
  const [wsConnected, setWsConnected] = useState(false);
  const [liveQuotes, setLiveQuotes] = useState<Record<string, LiveQuoteBroadcast>>({});
  const [lastTickTime, setLastTickTime] = useState<string | null>(null);

  useEffect(() => {
    const connection = new signalR.HubConnectionBuilder()
      .withUrl('/hubs/market')
      .withAutomaticReconnect()
      .build();

    connection.on('Connected', () => setWsConnected(true));

    connection.on('MarketQuotesUpdated', (updates: LiveQuoteBroadcast[]) => {
      setWsConnected(true);
      setLastTickTime(new Date().toLocaleTimeString());
      setLiveQuotes((prev) => {
        const next = { ...prev };
        for (const u of updates) {
          next[u.ticker] = u;
        }
        return next;
      });
    });

    connection.onclose(() => setWsConnected(false));
    connection.onreconnected(() => setWsConnected(true));

    connection
      .start()
      .then(() => setWsConnected(true))
      .catch(() => setWsConnected(false));

    return () => {
      connection.stop();
    };
  }, []);

  return (
    <MarketStreamContext.Provider value={{ wsConnected, liveQuotes, lastTickTime }}>
      {children}
    </MarketStreamContext.Provider>
  );
};

export const useMarketStream = () => useContext(MarketStreamContext);