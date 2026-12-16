<script lang="ts">
  import { ex } from '$lib/state.svelte';
  import { untrack } from 'svelte';
  import Rail from './Rail.svelte';
  import Panel from './Panel.svelte';
  import Header from './Header.svelte';
  import Starter from './Starter.svelte';
  import PriceChart from './PriceChart.svelte';
  import Activity from './Activity.svelte';
  import OrderBook from './OrderBook.svelte';
  import OrderForm from './OrderForm.svelte';
  import LedgerBar from './LedgerBar.svelte';

  // The panel slides with transform; the trading column changes width once, at the end (FLIP),
  // so the chart re-lays out one time instead of on every frame.
  type Phase = 'open' | 'closing' | 'closed' | 'pre';
  let phase = $state<Phase>(ex.ui.panel ? 'open' : 'closed');

  $effect(() => {
    const want = ex.ui.panel;
    const current = untrack(() => phase);
    if (want && (current === 'closed' || current === 'closing')) {
      phase = 'pre';
      setTimeout(() => (phase = 'open'), 30);
    } else if (!want && (current === 'open' || current === 'pre')) {
      phase = 'closing';
      setTimeout(() => {
        if (!ex.ui.panel) phase = 'closed';
      }, 330);
    }
  });

  const ease = 'cubic-bezier(.32,.72,0,1)';
  const wrapW = $derived(phase === 'closed' ? '0px' : '316px');
  const panelX = $derived(phase === 'open' ? '0%' : '-104%');
  const panelT = $derived(phase === 'open' ? `transform .45s ${ease}, opacity .3s` : phase === 'closing' ? `transform .32s ${ease}, opacity .32s` : 'none');
  const contentX = $derived(phase === 'closing' || phase === 'pre' ? '-316px' : '0px');
  const contentT = $derived(phase === 'open' ? `transform .45s ${ease}` : phase === 'closing' ? `transform .32s ${ease}` : 'none');
  const showStarter = $derived(!!ex.me && !ex.progress.filled && !ex.progress.dismissed);
</script>

<div class="screen" class:panel-open={phase !== 'closed'}>
  <Rail />
  <div class="panel-wrap" style="width: {wrapW}; visibility: {phase === 'closed' ? 'hidden' : 'visible'}">
    <div class="panel-slide" style="transform: translateX({panelX}); opacity: {phase === 'open' ? 1 : 0}; transition: {panelT}">
      <Panel />
    </div>
  </div>
  <div class="content" style="transform: translateX({contentX}); transition: {contentT}">
    <Header />
    {#if showStarter}<Starter />{/if}
    <div class="grid">
      <div class="left">
        <PriceChart />
        <Activity />
      </div>
      <div class="right">
        <OrderBook />
        <OrderForm />
      </div>
    </div>
    <LedgerBar />
  </div>
</div>

<style>
  .screen { display: flex; align-items: stretch; min-height: 100vh; padding: 12px; animation: appear 0.45s var(--ease); }
  .panel-wrap { flex-shrink: 0; position: relative; }
  .panel-slide { position: sticky; top: 12px; width: 304px; height: calc(100vh - 24px); }
  .content { flex: 1; min-width: 0; display: flex; flex-direction: column; gap: 12px; }
  .grid { flex: 1; display: flex; flex-wrap: wrap; gap: 12px; align-items: stretch; }
  .left { flex: 999 1 520px; min-width: 0; display: flex; flex-direction: column; gap: 12px; }
  .right { flex: 1 1 300px; max-width: 380px; display: flex; flex-direction: column; gap: 12px; }
  @keyframes appear { from { opacity: 0; transform: scale(0.99); } to { opacity: 1; transform: none; } }
  @media (max-width: 760px) {
    .screen { padding: 8px 8px 84px; }
    .panel-wrap { position: fixed; inset: 0 0 72px 0; z-index: 30; width: 100% !important; }
    .panel-slide { position: absolute; inset: 8px; width: auto; height: auto; }
    .content { transform: none !important; }
    .left, .right { flex-basis: 100%; max-width: 100%; }
  }
</style>
