<script lang="ts">
  import { untrack } from 'svelte';
  import { ex } from '$lib/state.svelte';
  import { price, qty } from '$lib/format';
  import type { Level, Side } from '$lib/api';
  import Glyph from './Glyph.svelte';

  const pro = $derived(ex.mode === 'pro');
  const depth = $derived(pro ? 10 : 5);

  // Fixed slots: the card never changes height and rows never jump under the cursor.
  type Slot = { level: Level | null; total: number; key: string };
  function slots(levels: Level[], n: number, side: Side): Slot[] {
    let total = 0;
    const filled = levels.slice(0, n).map((level) => ({ level, total: (total += level.quantity), key: `${side}-${level.price}` }));
    const empty = Array.from({ length: n - filled.length }, (_, i) => ({ level: null, total: 0, key: `${side}-empty-${i}` }));
    return [...filled, ...empty];
  }
  const asks = $derived(slots(ex.book.asks, depth, 'Sell').reverse());
  const bids = $derived(slots(ex.book.bids, depth, 'Buy'));
  const max = $derived(Math.max(1, ...[...ex.book.asks.slice(0, depth), ...ex.book.bids.slice(0, depth)].map((l) => l.quantity)));
  const mine = $derived(new Map(ex.myOrders.filter((o) => o.price !== null).map((o) => [`${o.side}-${o.price}`, o.remaining])));
  const mid = $derived(ex.bestBid !== null && ex.bestAsk !== null ? (ex.bestBid + ex.bestAsk) / 2 : null);

  // A level whose amount changed flashes once (opacity only, at most every 300 ms).
  let flashes = $state<Record<string, number>>({});
  let last = new Map<string, number>();
  let lastFlash = new Map<string, number>();
  $effect(() => {
    const now = Date.now();
    const next = new Map<string, number>();
    const bumps: Record<string, number> = {};
    for (const [side, list] of [['Sell', ex.book.asks], ['Buy', ex.book.bids]] as const) {
      for (const l of list) {
        const key = `${side}-${l.price}`;
        next.set(key, l.quantity);
        if (last.size > 0 && last.get(key) !== l.quantity && now - (lastFlash.get(key) ?? 0) > 300) {
          bumps[key] = (untrack(() => flashes)[key] ?? 0) + 1;
          lastFlash.set(key, now);
        }
      }
    }
    last = next;
    if (Object.keys(bumps).length) flashes = { ...untrack(() => flashes), ...bumps };
  });
</script>

<section class="card book" class:offline={ex.connection !== 'live'}>
  <div class="top">
    <h2>Order book</h2>
    <div class="seg density" role="radiogroup" aria-label="Book density">
      <span class="pill" style="width: calc(50% - 3px); transform: translateX({pro ? '100%' : '0'})"></span>
      <button role="radio" aria-checked={!pro} onclick={() => ex.setMode('simple')}>Simple</button>
      <button role="radio" aria-checked={pro} onclick={() => ex.setMode('pro')}>Pro</button>
    </div>
  </div>
  <div class="legend">
    <span><Glyph side="Buy" />buyers, solid</span><span><Glyph side="Sell" />sellers, outline</span>{#if mine.size}<span>● you</span>{/if}
  </div>
  <div class="cols" class:three={pro}><span>Price, USD</span><span>Amount</span>{#if pro}<span>Total</span>{/if}</div>

  {#snippet row(s: Slot, side: Side)}
    {#if s.level}
      {@const l = s.level}
      {@const own = mine.get(`${side}-${l.price}`)}
      {#key flashes[s.key] ?? 0}
        <button class="lvl row" class:three={pro} class:pro class:flash={(flashes[s.key] ?? 0) > 0} class:bid={side === 'Buy'}
          aria-label={`${side === 'Sell' ? 'Seller asks' : 'Buyer bids'} ${price(l.price)} for ${qty(l.quantity)} GOLD${own ? `, including your ${qty(own)}` : ''}. Use this price`}
          onclick={() => ex.pick(side === 'Sell' ? 'Buy' : 'Sell', l.price)}>
          <span class="p">{#if own}<span class="me">●</span>{/if}<Glyph side={side} size={9} />{price(l.price)}</span>
          <span class="q">{qty(l.quantity, pro)}</span>
          {#if pro}<span class="tot">{qty(s.total, true)}</span>{/if}
          <span class="depth" class:hollow={side === 'Sell'} style="transform: scaleX({(l.quantity / max).toFixed(3)})"></span>
        </button>
      {/key}
    {:else}
      <div class="lvl empty" class:three={pro} class:pro aria-hidden="true"><span class="p">—</span><span class="q">—</span>{#if pro}<span></span>{/if}</div>
    {/if}
  {/snippet}

  {#each asks as s (s.key)}{@render row(s, 'Sell')}{/each}
  <div class="spread">
    {#if pro}
      <span class="mono strong">Spread {price(ex.spread)}{ex.spread !== null && mid ? ` (${((ex.spread / mid) * 100).toFixed(2)}%)` : ''}</span><span class="muted">mid {price(mid)}</span>
    {:else}
      <span class="mono strong">Gap {price(ex.spread)}</span><span class="muted">between best seller and buyer</span>
    {/if}
  </div>
  {#each bids as s (s.key)}{@render row(s, 'Buy')}{/each}
  {#if !pro}<p class="hint">Click any price to put it in your order.</p>{/if}
</section>

<style>
  .book { padding: 16px; }
  .top { display: flex; justify-content: space-between; align-items: center; margin-bottom: 8px; }
  h2 { margin: 0; font-size: 16px; font-weight: 600; }
  .density { width: 128px; }
  .legend { display: flex; gap: 14px; font-size: 12px; color: var(--mute); padding: 0 6px 8px; }
  .legend span { display: inline-flex; align-items: center; gap: 5px; }
  .cols, .lvl { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); align-items: center; text-align: right; }
  .three { grid-template-columns: repeat(3, minmax(0, 1fr)); }
  .cols { font-size: 12px; color: var(--mute); padding: 0 8px 6px; }
  .lvl { width: 100%; height: 32px; padding: 0 8px; border: 0; background: transparent; font: 400 14px var(--mono); color: var(--ink); }
  .lvl.pro { height: 28px; font-size: 12px; }
  .lvl.bid .p { font-weight: 600; }
  .lvl.empty { color: var(--soft); }
  .p { display: inline-flex; justify-content: flex-end; align-items: center; gap: 6px; }
  .me { font-size: 12px; }
  .tot { color: var(--mute); }
  .depth { position: absolute; right: 8px; bottom: 3px; width: calc(100% - 16px); height: 3px; border-radius: 2px; background: var(--ink); transform-origin: right; transition: transform 0.2s var(--ease); pointer-events: none; }
  .depth.hollow { background: transparent; border: 1px solid var(--ink); }
  .spread { display: flex; justify-content: space-between; align-items: center; height: 40px; padding: 0 8px; margin: 4px 0; border-top: 1px solid var(--fill); border-bottom: 1px solid var(--fill); white-space: nowrap; font-size: 14px; gap: 8px; }
  .spread .muted { font-size: 12px; overflow: hidden; text-overflow: ellipsis; }
  .strong { font-weight: 600; }
  .hint { margin: 8px 8px 0; font-size: 12px; color: var(--mute); }
  .offline .lvl { color: var(--edge); }
</style>
