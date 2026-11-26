import React from 'react';
import { BrowserRouter, Navigate, Route, Routes } from 'react-router-dom';
import 'bootstrap/dist/css/bootstrap.min.css';
import { TopNavbar } from './components/layout/TopNavbar';
import { AuthProvider, useAuth } from './context/AuthContext';
import { MarketStreamProvider } from './context/MarketStreamContext';
import AdminPage from './pages/AdminPage';
import CompanyProfilePage from './pages/CompanyProfilePage';
import ComparisonPage from './pages/ComparisonPage';
import LoginPage from './pages/LoginPage';
import MarketOverviewPage from './pages/MarketOverviewPage';
import RankingsPage from './pages/RankingsPage';
import RegisterPage from './pages/RegisterPage';
import ScreenerPage from './pages/ScreenerPage';
import WatchlistsPage from './pages/WatchlistsPage';
import CompanyDirectoryPage from './pages/CompanyDirectoryPage';

function AdminRouteGuard({ children }: { children: React.ReactNode }) {
  const { isAdmin } = useAuth();
  return isAdmin ? <>{children}</> : <Navigate to="/" replace />;
}

export default function App() {
  return (
    <AuthProvider>
      <MarketStreamProvider>
        <BrowserRouter>
          <div className="bg-dark text-light min-vh-100 w-100 d-flex flex-column">
            <TopNavbar />
            <main className="w-100 px-3 py-3 flex-grow-1">
              <Routes>
                <Route path="/" element={<MarketOverviewPage />} />
                <Route path="/rankings" element={<RankingsPage />} />
                <Route path="/screener" element={<ScreenerPage />} />
                <Route path="/company/:ticker" element={<CompanyProfilePage />} />
                <Route path="/compare" element={<ComparisonPage />} />
                <Route path="/watchlists" element={<WatchlistsPage />} />
                <Route path="/login" element={<LoginPage />} />
                <Route path="/register" element={<RegisterPage />} />
                <Route path="/company" element={<CompanyDirectoryPage />} />
                <Route path="/company/:ticker" element={<CompanyProfilePage />} />
                <Route
                  path="/admin"
                  element={
                    <AdminRouteGuard>
                      <AdminPage />
                    </AdminRouteGuard>
                  }
                />
                <Route path="*" element={<Navigate to="/" replace />} />
              </Routes>
            </main>
          </div>
        </BrowserRouter>
      </MarketStreamProvider>
    </AuthProvider>
  );
}