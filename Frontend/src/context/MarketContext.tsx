/* eslint-disable react-refresh/only-export-components */
import React, { createContext, useContext, useEffect, useState } from 'react';
import * as signalR from '@microsoft/signalr';
import type { LiveQuoteBroadcast } from '../api';

interface MarketContextValue {
  wsConnected: boolean;
  liveQuotes: Record<string, LiveQuoteBroadcast>;
  lastTickTime: string | null;
  token: string | null;
  username: string | null;
  userRole: string | null;
  isAdmin: boolean;
  setAuthData: (token: string, username: string, role: string) => void;
  logout: () => void;
}

const MarketContext = createContext<MarketContextValue>({
  wsConnected: false,
  liveQuotes: {},
  lastTickTime: null,
  token: null,
  username: null,
  userRole: null,
  isAdmin: false,
  setAuthData: () => {},
  logout: () => {},
});

export const MarketProvider: React.FC<{ children: React.ReactNode }> = ({ children }) => {
  const [wsConnected, setWsConnected] = useState(false);
  const [liveQuotes, setLiveQuotes] = useState<Record<string, LiveQuoteBroadcast>>({});
  const [lastTickTime, setLastTickTime] = useState<string | null>(null);
  const [token, setToken] = useState<string | null>(() => localStorage.getItem('jwt_token'));
  const [username, setUsername] = useState<string | null>(() => localStorage.getItem('username'));
  const [userRole, setUserRole] = useState<string | null>(() => localStorage.getItem('user_role'));

  useEffect(() => {
    const connection = new signalR.HubConnectionBuilder()
      .withUrl('/hubs/market')
      .withAutomaticReconnect()
      .build();

    connection.on('Connected', () => {
      setWsConnected(true);
    });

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

  const setAuthData = (newToken: string, newUsername: string, newRole: string) => {
    localStorage.setItem('jwt_token', newToken);
    localStorage.setItem('username', newUsername);
    localStorage.setItem('user_role', newRole);
    setToken(newToken);
    setUsername(newUsername);
    setUserRole(newRole);
  };

  const logout = () => {
    localStorage.removeItem('jwt_token');
    localStorage.removeItem('username');
    localStorage.removeItem('user_role');
    setToken(null);
    setUsername(null);
    setUserRole(null);
  };

  return (
    <MarketContext.Provider
      value={{
        wsConnected,
        liveQuotes,
        lastTickTime,
        token,
        username,
        userRole,
        isAdmin: userRole === 'Admin',
        setAuthData,
        logout,
      }}
    >
      {children}
    </MarketContext.Provider>
  );
};

export const useMarket = () => useContext(MarketContext);