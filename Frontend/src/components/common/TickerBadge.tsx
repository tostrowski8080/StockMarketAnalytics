import { Link } from 'react-router-dom';

interface TickerBadgeProps {
  ticker: string;
  isIndex?: boolean;
}

export function TickerBadge({ ticker, isIndex = false }: TickerBadgeProps) {
  return (
    <Link
      to={`/company/${encodeURIComponent(ticker)}`}
      className={`badge text-decoration-none ${isIndex ? 'bg-warning text-dark' : 'bg-primary'}`}
    >
      {ticker}
    </Link>
  );
}