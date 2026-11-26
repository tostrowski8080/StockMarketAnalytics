import { formatSignedPercent } from '../../utils/formatters';

interface PercentChangeProps {
  value: number | null | undefined;
  digits?: number;
  badge?: boolean;
  className?: string;
}

export function PercentChange({ value, digits = 2, badge = false, className = '' }: PercentChangeProps) {
  if (value === null || value === undefined) {
    return <span className={`text-secondary ${className}`}>—</span>;
  }

  const text = formatSignedPercent(value, digits);

  if (badge) {
    const bg = value > 0 ? 'bg-success' : value < 0 ? 'bg-danger' : 'bg-secondary';
    return <span className={`badge ${bg} ${className}`}>{text}</span>;
  }

  const color = value > 0 ? 'text-success' : value < 0 ? 'text-danger' : 'text-secondary';
  return <span className={`${color} ${className}`}>{text}</span>;
}