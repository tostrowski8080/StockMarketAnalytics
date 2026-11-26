import React, { useState } from 'react';
import { Link, Navigate, useLocation, useNavigate } from 'react-router-dom';
import { authApi } from '../api/authApi';
import { useAuth } from '../context/AuthContext';
import { getApiErrorMessage } from '../utils/formatters';

export default function RegisterPage() {
  const { token, setAuthData } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();
  const redirectTo = (location.state as { from?: string } | null)?.from || '/watchlists';

  const [username, setUsername] = useState('');
  const [password, setPassword] = useState('');
  const [confirmPassword, setConfirmPassword] = useState('');
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);

  if (token) {
    return <Navigate to={redirectTo} replace />;
  }

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);

    if (username.trim().length < 3) {
      setError('Nazwa użytkownika musi mieć co najmniej 3 znaki.');
      return;
    }
    if (password.length < 4) {
      setError('Hasło musi mieć co najmniej 4 znaki.');
      return;
    }
    if (password !== confirmPassword) {
      setError('Podane hasła nie są identyczne.');
      return;
    }

    setSubmitting(true);
    try {
      const res = await authApi.register({ username, password });
      setAuthData(res.token, res.username, res.role);
      navigate(redirectTo, { replace: true });
    } catch (err) {
      setError(getApiErrorMessage(err, 'Nie udało się utworzyć konta.'));
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div className="row justify-content-center py-5">
      <div className="col-sm-10 col-md-6 col-lg-4">
        <div className="card bg-dark border-secondary text-light shadow">
          <div className="card-body p-4">
            <h4 className="fw-bold mb-1">Rejestracja Konta</h4>
            <p className="text-secondary small mb-4">
              Utwórz konto, aby zapisywać własne listy obserwowanych spółek. Na start otrzymasz domyślną listę.
            </p>

            {error && <div className="alert alert-danger py-2 small">{error}</div>}

            <form onSubmit={handleSubmit}>
              <div className="mb-3">
                <label className="form-label small text-secondary" htmlFor="reg-username">
                  Nazwa użytkownika (min. 3 znaki)
                </label>
                <input
                  id="reg-username"
                  type="text"
                  className="form-control bg-black text-light border-secondary"
                  value={username}
                  onChange={(e) => setUsername(e.target.value)}
                  autoFocus
                  required
                />
              </div>

              <div className="mb-3">
                <label className="form-label small text-secondary" htmlFor="reg-password">
                  Hasło (min. 4 znaki)
                </label>
                <input
                  id="reg-password"
                  type="password"
                  className="form-control bg-black text-light border-secondary"
                  value={password}
                  onChange={(e) => setPassword(e.target.value)}
                  required
                />
              </div>

              <div className="mb-4">
                <label className="form-label small text-secondary" htmlFor="reg-confirm">
                  Powtórz hasło
                </label>
                <input
                  id="reg-confirm"
                  type="password"
                  className="form-control bg-black text-light border-secondary"
                  value={confirmPassword}
                  onChange={(e) => setConfirmPassword(e.target.value)}
                  required
                />
              </div>

              <button
                type="submit"
                className="btn btn-success fw-bold w-100 mb-3"
                disabled={submitting}
              >
                {submitting ? 'Tworzenie konta...' : 'Utwórz konto'}
              </button>
            </form>

            <div className="text-center small text-secondary">
              Masz już konto?{' '}
              <Link to="/login" state={{ from: redirectTo }} className="text-info text-decoration-none">
                Przejdź do logowania
              </Link>
            </div>
          </div>
        </div>
      </div>
    </div>
  );
}