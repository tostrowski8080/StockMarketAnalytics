import { useEffect, useRef } from 'react';
import {
  AreaSeries,
  CandlestickSeries,
  ColorType,
  createChart,
  HistogramSeries,
  type UTCTimestamp,
} from 'lightweight-charts';
import type { ChartPoint } from '../../types';

interface StockPriceChartProps {
  data: ChartPoint[];
  chartType: 'Area' | 'Candlestick';
  range: string;
  height?: number;
}

export function StockPriceChart({ data, chartType, range, height = 410 }: StockPriceChartProps) {
  const containerRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    const container = containerRef.current;
    if (!container || data.length === 0) return;

    container.innerHTML = '';

    const chart = createChart(container, {
      width: container.clientWidth,
      height,
      layout: {
        background: { type: ColorType.Solid, color: '#181b20' },
        textColor: '#adb5bd',
      },
      grid: {
        vertLines: { color: '#2b3035' },
        horzLines: { color: '#2b3035' },
      },
      timeScale: {
        timeVisible: range === '1d' || range === '5d',
        borderColor: '#495057',
      },
      rightPriceScale: {
        borderColor: '#495057',
        scaleMargins: { top: 0.08, bottom: 0.25 },
      },
    });

    const isIntraday = range === '1d' || range === '5d';
    const effectiveType = isIntraday ? 'Area' : chartType;

    if (effectiveType === 'Candlestick') {
      const series = chart.addSeries(CandlestickSeries, {
        upColor: '#198754',
        downColor: '#dc3545',
        borderVisible: false,
        wickUpColor: '#198754',
        wickDownColor: '#dc3545',
      });
      series.setData(
        data.map((pt) => ({
          time: pt.unixTimestamp as UTCTimestamp,
          open: pt.open,
          high: pt.high,
          low: pt.low,
          close: pt.close,
        }))
      );
    } else {
      const series = chart.addSeries(AreaSeries, {
        lineColor: '#0dcaf0',
        topColor: 'rgba(13, 202, 240, 0.35)',
        bottomColor: 'rgba(13, 202, 240, 0.02)',
        lineWidth: 2,
      });
      series.setData(
        data.map((pt) => ({
          time: pt.unixTimestamp as UTCTimestamp,
          value: pt.close,
        }))
      );
    }

    const volumeSeries = chart.addSeries(HistogramSeries, {
      priceFormat: { type: 'volume' },
      priceScaleId: '',
    });

    volumeSeries.priceScale().applyOptions({
      scaleMargins: { top: 0.78, bottom: 0 },
    });

    volumeSeries.setData(
      data.map((pt) => ({
        time: pt.unixTimestamp as UTCTimestamp,
        value: pt.volume,
        color: pt.close >= pt.open ? 'rgba(25, 135, 84, 0.45)' : 'rgba(220, 53, 69, 0.45)',
      }))
    );

    chart.timeScale().fitContent();

    const observer = new ResizeObserver((entries) => {
      const width = entries[0]?.contentRect.width;
      if (width && width > 0) {
        chart.applyOptions({ width });
      }
    });
    observer.observe(container);

    return () => {
      observer.disconnect();
      chart.remove();
    };
  }, [data, chartType, range, height]);

  return <div ref={containerRef} style={{ width: '100%', height }} />;
}