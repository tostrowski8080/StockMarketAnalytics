interface StatusViewProps {
  loading?: boolean;
  error?: string | null;
  empty?: boolean;
  emptyMessage?: string;
  onRetry?: () => void;
}

export function StatusView({
  loading,
  error,
  empty,
  emptyMessage = 'Brak danych do wyświetlenia.',
  onRetry,
}: StatusViewProps) {
  if (loading) {
    return (
      <div className="d-flex justify-content-center align-items-center gap-2 py-5 text-secondary">
        <div className="spinner-border spinner-border-sm text-info" role="status" />
        <span>Ładowanie danych...</span>
      </div>
    );
  }

  if (error) {
    return (
      <div className="alert alert-danger d-flex justify-content-between align-items-center my-3">
        <span>{error}</span>
        {onRetry && (
          <button className="btn btn-outline-light btn-sm" onClick={onRetry}>
            Spróbuj ponownie
          </button>
        )}
      </div>
    );
  }

  if (empty) {
    return <div className="text-center py-4 text-secondary">{emptyMessage}</div>;
  }

  return null;
}