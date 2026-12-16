<script lang="ts">
  import { untrack } from 'svelte';
  import { ex } from '$lib/state.svelte';
  import { price, qty, signedMoney, clock } from '$lib/format';
  import Icon from './Icon.svelte';
  import Mark from './Mark.svelte';

  // Only the digits that changed roll, upwards on an uptick and downwards on a downtick.
  let shown = $state('');
  let keys = $state<number[]>([]);
  let dir = $state<'up' | 'down'>('up');
  let flash = $state(0);

  $effect(() => {
    const text = price(ex.lastPrice);
    const old = untrack(() => shown);
    if (old && text !== old && ex.lastPrice !== null) {
      dir = Number(text) >= Number(old) ? 'up' : 'down';
      keys = text.split('').map((c, i) => (old[i] === c ? (untrack(() => keys)[i] ?? 0) : (untrack(() => keys)[i] ?? 0) + 1));
      flash++;
    } else if (!old) {
      keys = text.split('').map(() => 0);
    }
    shown = text;
  });

  const changePct = $derived(ex.change !== null && ex.hour ? (ex.change / ex.hour.open) * 100 : null);
  const offline = $derived(ex.connection !== 'live');

  function toggleBell() {
    ex.ui.bell = !ex.ui.bell;
    if (ex.ui.bell) ex.unreadNotes = 0;
  }
</script>

<header class="card header" class:offline>
  <div class="pair">
    <span class="tile"><Mark size={20} color="#FFFFFF" stroke={11} /></span>
    <div class="col"><span class="pairname">GOLD / USD</span><span class="muted small">Simulated gold</span></div>
  </div>
  <div class="cells">
    <div class="cell" style="min-width: 9ch">
      <span class="lbl">Last price</span>
      {#key flash}
        <span class="last mono" class:chip={flash > 0}>
          {#each shown.split('') as c, i}
            {#key keys[i]}<span class="digit" class:roll-up={keys[i] > 0 && dir === 'up'} class:roll-down={keys[i] > 0 && dir === 'down'}>{c}</span>{/key}
          {/each}
        </span>
      {/key}
    </div>
    <div class="cell" style="min-width: 16ch">
      <span class="lbl">Change, 1 h</span>
      <span class="val mono">
        {#if ex.change !== null}
          <svg width="10" height="10" viewBox="0 0 10 10" aria-hidden="true" class="tri" class:flip={ex.change < 0}><path d="M5 1l4 7H1z" fill={ex.change < 0 ? '#FFFFFF' : '#0A0A0A'} stroke="#0A0A0A" stroke-width="1.2" stroke-linejoin="round"></path></svg>
          {signedMoney(ex.change)} ({changePct !== null ? `${changePct >= 0 ? '+' : '−'}${Math.abs(changePct).toFixed(2)}%` : '—'})
        {:else}—{/if}
      </span>
    </div>
    {#if ex.mode === 'simple'}
      <div class="cell opt" style="min-width: 8ch">
        <span class="tip lbl"><button class="term" aria-describedby="tip-bid">Best bid</button><span class="pop" role="tooltip" id="tip-bid">The highest price a buyer is offering right now. Sell at this price to trade instantly.</span></span>
        <span class="val mono">{price(ex.bestBid)}</span>
      </div>
      <div class="cell opt" style="min-width: 8ch">
        <span class="tip lbl"><button class="term" aria-describedby="tip-ask">Best ask</button><span class="pop" role="tooltip" id="tip-ask">The lowest price a seller will accept right now. Buy at this price to trade instantly.</span></span>
        <span class="val mono">{price(ex.bestAsk)}</span>
      </div>
      <div class="cell" style="min-width: 7ch">
        <span class="tip lbl"><button class="term" aria-describedby="tip-spread">Spread</button><span class="pop" role="tooltip" id="tip-spread">The gap between the best seller and the best buyer.</span></span>
        <span class="val mono">{price(ex.spread)}</span>
      </div>
    {:else}
      <div class="cell opt" style="min-width: 8ch"><span class="lbl">High, 1 h</span><span class="val mono">{price(ex.hour?.high)}</span></div>
      <div class="cell opt" style="min-width: 8ch"><span class="lbl">Low, 1 h</span><span class="val mono">{price(ex.hour?.low)}</span></div>
      <div class="cell" style="min-width: 10ch"><span class="lbl">Volume, GOLD</span><span class="val mono">{qty(ex.hour?.volume ?? null, true)}</span></div>
    {/if}
  </div>
  <div class="spacer"></div>
  <div class="bellwrap">
    <button class="bell" aria-label={ex.unreadNotes ? `Notifications, ${ex.unreadNotes} new` : 'Notifications'} aria-expanded={ex.ui.bell} onclick={toggleBell}>
      <Icon name="bell" size={20} weight={1.7} />
      {#if ex.unreadNotes}<span class="count">{ex.unreadNotes}</span>{/if}
    </button>
    {#if ex.ui.bell}
      <div class="notes fade-in">
        <span class="lbl">Your activity this session</span>
        {#each ex.notes as n (n.id)}
          <div class="note"><span class="muted small mono">{clock(n.time)}</span><span>{n.text}</span></div>
        {:else}
          <p class="muted small">Fills and cancels of your orders show up here.</p>
        {/each}
      </div>
    {/if}
  </div>
</header>

<style>
  .header { container-type: inline-size; height: 72px; flex-shrink: 0; display: flex; align-items: center; padding: 0 12px 0 16px; white-space: nowrap; position: relative; z-index: 5; }
  .pair { display: flex; align-items: center; gap: 12px; padding-right: 16px; flex-shrink: 0; }
  .tile { width: 40px; height: 40px; border-radius: var(--r-12); background: var(--ink); display: flex; align-items: center; justify-content: center; }
  .col { display: flex; flex-direction: column; gap: 2px; }
  .pairname { font-size: 16px; font-weight: 600; }
  .small { font-size: 12px; }
  .cells { display: flex; align-items: flex-end; height: 44px; }
  .cell { display: flex; flex-direction: column; gap: 4px; padding: 0 16px; border-left: 1px solid var(--fill); }
  .lbl { font-size: 12px; color: var(--mute); }
  .val { display: inline-flex; align-items: center; gap: 6px; font-size: 14px; line-height: 28px; }
  .last { display: inline-flex; font-size: 22px; font-weight: 500; line-height: 28px; height: 28px; overflow: hidden; border-radius: var(--r-8); }
  .chip { animation: chip 0.3s ease-out; }
  .digit { display: inline-block; }
  .roll-up { animation: rollup 0.16s var(--ease); }
  .roll-down { animation: rolldown 0.16s var(--ease); }
  .tri { transition: transform 0.22s var(--ease); }
  .tri.flip { transform: rotate(180deg); }
  .offline .last, .offline .val { color: var(--edge); }
  .spacer { flex: 1; }
  .bellwrap { position: relative; }
  .bell { position: relative; width: 44px; height: 44px; border-radius: var(--r-12); border: 1px solid var(--edge); background: var(--paper); display: flex; align-items: center; justify-content: center; }
  .count { position: absolute; top: -6px; right: -6px; min-width: 20px; height: 20px; padding: 0 5px; border-radius: 10px; background: var(--ink); color: var(--paper); font-size: 12px; font-weight: 600; display: flex; align-items: center; justify-content: center; border: 2px solid var(--paper); }
  .notes { position: absolute; right: 0; top: 52px; width: 340px; max-height: 360px; overflow-y: auto; padding: 12px; border-radius: var(--r-16); background: var(--paper); box-shadow: 0 16px 40px rgba(0, 0, 0, 0.16), 0 0 0 1px rgba(0, 0, 0, 0.05); white-space: normal; display: flex; flex-direction: column; gap: 10px; }
  .note { display: flex; flex-direction: column; gap: 2px; font-size: 14px; }
  @keyframes rollup { from { transform: translateY(100%); } to { transform: none; } }
  @keyframes rolldown { from { transform: translateY(-100%); } to { transform: none; } }
  @keyframes chip { 0%, 100% { background: transparent; color: inherit; } 40% { background: var(--ink); color: var(--paper); } }
  @container (max-width: 860px) { .opt { display: none; } }
  @container (max-width: 560px) { .pair .col { display: none; } }
  @media (max-width: 760px) { .header { overflow-x: auto; overflow-y: visible; } .notes { position: fixed; left: 8px; right: 8px; top: 88px; width: auto; } }
</style>
