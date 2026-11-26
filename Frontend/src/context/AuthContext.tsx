/* eslint-disable react-refresh/only-export-components */
import React, { createContext, useCallback, useContext, useEffect, useState } from 'react';
import { AUTH_UNAUTHORIZED_EVENT } from '../api/httpClient';

interface AuthContextValue {
  token: string | null;
  username: string | null;
  userRole: string | null;
  isAdmin: boolean;
  setAuthData: (token: string, username: string, role: string) => void;
  logout: () => void;
}

const AuthContext = createContext<AuthContextValue>({
  token: null,
  username: null,
  userRole: null,
  isAdmin: false,
  setAuthData: () => {},
  logout: () => {},
});

export const AuthProvider: React.FC<{ children: React.ReactNode }> = ({ children }) => {
  const [token, setToken] = useState<string | null>(() => localStorage.getItem('jwt_token'));
  const [username, setUsername] = useState<string | null>(() => localStorage.getItem('username'));
  const [userRole, setUserRole] = useState<string | null>(() => localStorage.getItem('user_role'));

  const logout = useCallback(() => {
    localStorage.removeItem('jwt_token');
    localStorage.removeItem('username');
    localStorage.removeItem('user_role');
    setToken(null);
    setUsername(null);
    setUserRole(null);
  }, []);

  const setAuthData = useCallback((newToken: string, newUsername: string, newRole: string) => {
    localStorage.setItem('jwt_token', newToken);
    localStorage.setItem('username', newUsername);
    localStorage.setItem('user_role', newRole);
    setToken(newToken);
    setUsername(newUsername);
    setUserRole(newRole);
  }, []);

  useEffect(() => {
    window.addEventListener(AUTH_UNAUTHORIZED_EVENT, logout);
    return () => window.removeEventListener(AUTH_UNAUTHORIZED_EVENT, logout);
  }, [logout]);

  return (
    <AuthContext.Provider
      value={{
        token,
        username,
        userRole,
        isAdmin: userRole === 'Admin',
        setAuthData,
        logout,
      }}
    >
      {children}
    </AuthContext.Provider>
  );
};

export const useAuth = () => useContext(AuthContext);