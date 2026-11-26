import { useEffect, useRef, useState } from 'react';
import { formatPrice } from '../../utils/formatters';

interface PriceCellProps {
  price: number;
  currency?: string;
  className?: string;
}

export function PriceCell({ price, currency, className = '' }: PriceCellProps) {
  const prevRef = useRef<number>(price);
  const [flashClass, setFlashClass] = useState<string>('');

  useEffect(() => {
    if (prevRef.current > 0 && price !== prevRef.current) {
      setFlashClass(price > prevRef.current ? 'price-flash-up' : 'price-flash-down');
      const timer = window.setTimeout(() => setFlashClass(''), 700);
      prevRef.current = price;
      return () => window.clearTimeout(timer);
    }
    prevRef.current = price;
  }, [price]);

  return (
    <span className={`px-1 rounded ${flashClass} ${className}`}>
      {formatPrice(price, currency)}
    </span>
  );
}