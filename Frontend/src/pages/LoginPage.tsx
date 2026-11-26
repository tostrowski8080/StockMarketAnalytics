import React, { useState } from 'react';
import { Link, Navigate, useLocation, useNavigate } from 'react-router-dom';
import { authApi } from '../api/authApi';
import { useAuth } from '../context/AuthContext';
import { getApiErrorMessage } from '../utils/formatters';

export default function LoginPage() {
  const { token, setAuthData } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();
  const redirectTo = (location.state as { from?: string } | null)?.from || '/';

  const [username, setUsername] = useState('');
  const [password, setPassword] = useState('');
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);

  if (token) {
    return <Navigate to={redirectTo} replace />;
  }

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setSubmitting(true);
    try {
      const res = await authApi.login({ username, password });
      setAuthData(res.token, res.username, res.role);
      navigate(redirectTo, { replace: true });
    } catch (err) {
      setError(getApiErrorMessage(err, 'Nieprawidłowa nazwa użytkownika lub hasło.'));
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div className="row justify-content-center py-5">
      <div className="col-sm-10 col-md-6 col-lg-4">
        <div className="card bg-dark border-secondary text-light shadow">
          <div className="card-body p-4">
            <h4 className="fw-bold mb-1">Logowanie</h4>
            <p className="text-secondary small mb-4">
              Zaloguj się na konto w systemie.
            </p>

            {error && <div className="alert alert-danger py-2 small">{error}</div>}

            <form onSubmit={handleSubmit}>
              <div className="mb-3">
                <label className="form-label small text-secondary" htmlFor="login-username">
                  Nazwa użytkownika (Username)
                </label>
                <input
                  id="login-username"
                  type="text"
                  className="form-control bg-black text-light border-secondary"
                  value={username}
                  onChange={(e) => setUsername(e.target.value)}
                  autoFocus
                  required
                />
              </div>

              <div className="mb-4">
                <label className="form-label small text-secondary" htmlFor="login-password">
                  Hasło
                </label>
                <input
                  id="login-password"
                  type="password"
                  className="form-control bg-black text-light border-secondary"
                  value={password}
                  onChange={(e) => setPassword(e.target.value)}
                  required
                />
              </div>

              <button
                type="submit"
                className="btn btn-info text-dark fw-bold w-100 mb-3"
                disabled={submitting}
              >
                {submitting ? 'Logowanie...' : 'Zaloguj się'}
              </button>
            </form>

            <div className="text-center small text-secondary">
              Nie masz jeszcze konta?{' '}
              <Link to="/register" state={{ from: redirectTo }} className="text-info text-decoration-none">
                Zarejestruj się
              </Link>
            </div>
          </div>
        </div>
      </div>
    </div>
  );
}