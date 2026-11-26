import { type DependencyList, useCallback, useEffect, useState } from 'react';
import axios from 'axios';
import { getApiErrorMessage } from '../utils/formatters';

interface UseApiDataResult<T> {
  data: T | null;
  loading: boolean;
  error: string | null;
  refetch: () => void;
}

export function useApiData<T>(
  fetcher: (signal: AbortSignal) => Promise<T>,
  deps: DependencyList,
  pollMs?: number
): UseApiDataResult<T> {
  const [data, setData] = useState<T | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [reloadTick, setReloadTick] = useState(0);

  const refetch = useCallback(() => setReloadTick((n) => n + 1), []);

  useEffect(() => {
    const controller = new AbortController();
    let isFirst = true;

    const run = async () => {
      if (isFirst) setLoading(true);
      try {
        const result = await fetcher(controller.signal);
        if (!controller.signal.aborted) {
          setData(result);
          setError(null);
        }
      } catch (err) {
        if (!axios.isCancel(err) && !controller.signal.aborted) {
          setError(getApiErrorMessage(err));
        }
      } finally {
        if (!controller.signal.aborted) {
          setLoading(false);
          isFirst = false;
        }
      }
    };

    run();
    const timer = pollMs ? window.setInterval(run, pollMs) : undefined;

    return () => {
      controller.abort();
      if (timer) window.clearInterval(timer);
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [...deps, reloadTick, pollMs]);

  return { data, loading, error, refetch };
}