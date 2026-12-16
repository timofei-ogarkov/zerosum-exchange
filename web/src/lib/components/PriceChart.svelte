<script lang="ts">
  import { onMount } from 'svelte';
  import {
    createChart, createSeriesMarkers, CandlestickSeries, HistogramSeries, ColorType, CrosshairMode, LineStyle,
    type IChartApi, type ISeriesApi, type IPriceLine, type ISeriesMarkersPluginApi, type UTCTimestamp, type Time
  } from 'lightweight-charts';
  import { ex } from '$lib/state.svelte';
  import type { Candle } from '$lib/api';
  import { price, qty } from '$lib/format';

  let host: HTMLDivElement | undefined = $state();
  let frame = $state<1 | 5 | 60>(1);
  let hover = $state<{ open: number; high: number; low: number; close: number } | null>(null);

  let chart: IChartApi | null = null;
  let candleSeries: ISeriesApi<'Candlestick'> | null = null;
  let volumeSeries: ISeriesApi<'Histogram'> | null = null;
  let markers: ISeriesMarkersPluginApi<Time> | null = null;
  let lines: IPriceLine[] = [];

  // Lightweight Charts draws in UTC; shifting by the local offset shows local clock times.
  const offset = new Date().getTimezoneOffset() * 60;
  const toTime = (iso: string | Date) => (Math.floor(new Date(iso).getTime() / 1000) - offset) as UTCTimestamp;

  function aggregate(list: Candle[], minutes: number): Candle[] {
    if (minutes === 1) return list;
    const out: Candle[] = [];
    for (const c of list) {
      const t = new Date(c.minute).getTime();
      const bucket = new Date(t - (t % (minutes * 60_000))).toISOString();
      const last = out.at(-1);
      if (last && last.minute === bucket) {
        last.high = Math.max(last.high, c.high);
        last.low = Math.min(last.low, c.low);
        last.close = c.close;
        last.volume += c.volume;
      } else {
        out.push({ ...c, minute: bucket });
      }
    }
    return out;
  }

  const bars = $derived(aggregate(ex.candles, frame));
  const lastBar = $derived(bars.at(-1) ?? null);
  const readout = $derived(hover ?? lastBar);

  onMount(() => {
    if (!host) return;
    chart = createChart(host, {
      autoSize: true,
      layout: { background: { type: ColorType.Solid, color: '#FFFFFF' }, textColor: '#6B6B6B', fontFamily: "'JetBrains Mono', monospace", fontSize: 12 },
      grid: { vertLines: { visible: false }, horzLines: { color: '#EDEDED' } },
      rightPriceScale: { borderVisible: false },
      timeScale: { borderVisible: false, timeVisible: true, secondsVisible: false, rightOffset: 6 },
      crosshair: { mode: CrosshairMode.Normal, vertLine: { color: '#8A8A8A', labelBackgroundColor: '#0A0A0A' }, horzLine: { color: '#8A8A8A', labelBackgroundColor: '#0A0A0A' } }
    });
    // Rise = filled black, fall = hollow: the same solid/outline grammar as the rest of the site.
    candleSeries = chart.addSeries(CandlestickSeries, {
      upColor: '#0A0A0A', downColor: '#FFFFFF', borderUpColor: '#0A0A0A', borderDownColor: '#0A0A0A',
      wickUpColor: '#0A0A0A', wickDownColor: '#0A0A0A', priceFormat: { type: 'price', precision: 2, minMove: 0.01 },
      priceLineColor: '#0A0A0A', priceLineStyle: LineStyle.Dotted
    });
    candleSeries.priceScale().applyOptions({ scaleMargins: { top: 0.08, bottom: 0.24 } });
    volumeSeries = chart.addSeries(HistogramSeries, { color: '#D9D9D9', priceFormat: { type: 'volume' }, priceScaleId: '', lastValueVisible: false, priceLineVisible: false });
    volumeSeries.priceScale().applyOptions({ scaleMargins: { top: 0.82, bottom: 0 } });
    markers = createSeriesMarkers(candleSeries, []);
    chart.subscribeCrosshairMove((param) => {
      const bar = candleSeries ? (param.seriesData.get(candleSeries) as { open: number; high: number; low: number; close: number } | undefined) : undefined;
      hover = bar && 'open' in bar ? bar : null;
    });
    return () => {
      chart?.remove();
      chart = null;
    };
  });

  // Push candles and volume whenever the data or the frame changes.
  $effect(() => {
    const data = bars;
    if (!candleSeries || !volumeSeries) return;
    candleSeries.setData(data.map((c) => ({ time: toTime(c.minute), open: c.open, high: c.high, low: c.low, close: c.close })));
    volumeSeries.setData(data.map((c) => ({ time: toTime(c.minute), value: c.volume, color: c.close >= c.open ? '#BDBDBD' : '#D9D9D9' })));
  });

  // Dashed lines at the prices of your open orders.
  $effect(() => {
    const orders = ex.myOrders;
    if (!candleSeries) return;
    for (const line of lines) candleSeries.removePriceLine(line);
    lines = orders
      .filter((o) => o.price !== null)
      .map((o) => candleSeries!.createPriceLine({
        price: o.price!, color: '#6B6B6B', lineWidth: 1, lineStyle: LineStyle.Dashed, axisLabelVisible: true,
        title: `● You ${o.side === 'Buy' ? 'buy' : 'sell'} ${qty(o.remaining)}`
      }));
  });

  // Marks where your orders filled.
  $effect(() => {
    const fills = ex.fills;
    const frameMs = frame * 60_000;
    if (!markers) return;
    markers.setMarkers(fills.map((f) => {
      const t = f.time.getTime();
      return {
        time: toTime(new Date(t - (t % frameMs))),
        position: f.side === 'Buy' ? ('belowBar' as const) : ('aboveBar' as const),
        shape: f.side === 'Buy' ? ('arrowUp' as const) : ('arrowDown' as const),
        color: f.side === 'Buy' ? '#0A0A0A' : '#6B6B6B',
        text: f.side === 'Buy' ? 'you bought' : 'you sold'
      };
    }));
  });
</script>

<section class="card chart">
  <div class="top">
    <div class="meta">
      <h2>Price</h2>
      {#if readout}
        <span class="mono muted small">O {price(readout.open)} H {price(readout.high)} L {price(readout.low)} C {price(readout.close)}</span>
      {/if}
      <span class="legend"><span class="sw solid"></span>rise</span>
      <span class="legend"><span class="sw hollow"></span>fall</span>
    </div>
    <div class="seg frames" role="radiogroup" aria-label="Candle size">
      <span class="pill" style="width: calc((100% - 6px) / 3); transform: translateX({frame === 1 ? 0 : frame === 5 ? 100 : 200}%)"></span>
      <button role="radio" aria-checked={frame === 1} onclick={() => (frame = 1)}>1m</button>
      <button role="radio" aria-checked={frame === 5} onclick={() => (frame = 5)}>5m</button>
      <button role="radio" aria-checked={frame === 60} onclick={() => (frame = 60)}>1h</button>
    </div>
  </div>
  <div class="host" bind:this={host} role="img" aria-label="Candlestick chart of GOLD in USD with volume"></div>
  {#if ex.candles.length === 0}
    <p class="empty muted">No trades yet. The first trade draws the first candle.</p>
  {/if}
</section>

<style>
  .chart { position: relative; padding: 16px 16px 8px; }
  .top { display: flex; justify-content: space-between; align-items: center; flex-wrap: wrap; gap: 10px; margin-bottom: 8px; }
  .meta { display: flex; align-items: center; flex-wrap: wrap; gap: 14px; }
  h2 { margin: 0; font-size: 16px; font-weight: 600; }
  .small { font-size: 12px; }
  .legend { display: flex; align-items: center; gap: 6px; font-size: 12px; color: var(--mute); }
  .sw { width: 8px; height: 12px; border-radius: 2px; }
  .solid { background: var(--ink); }
  .hollow { border: 1.2px solid var(--ink); }
  .frames { width: 156px; }
  .host { height: 360px; }
  .empty { position: absolute; left: 0; right: 0; top: 50%; text-align: center; font-size: 14px; margin: 0; pointer-events: none; }
</style>
