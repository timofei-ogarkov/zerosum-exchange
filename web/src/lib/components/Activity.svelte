<script lang="ts">
  import { ex } from '$lib/state.svelte';
  import { clock, price, qty } from '$lib/format';
  import Glyph from './Glyph.svelte';

  const pro = $derived(ex.mode === 'pro');
  const trades = $derived(ex.ui.tab === 'trades');
</script>

<section class="card activity">
  <div class="tabsrow">
    <div role="tablist" aria-label="Activity" class="tabs">
      <button role="tab" aria-selected={trades} class:on={trades} onclick={() => (ex.ui.tab = 'trades')}>Trades<span class="line"></span></button>
      <button role="tab" aria-selected={!trades} class:on={!trades} onclick={() => (ex.ui.tab = 'orders')}>My orders{ex.myOrders.length ? ` · ${ex.myOrders.length}` : ''}<span class="line"></span></button>
    </div>
    {#if !trades && ex.myOrders.length > 1}<button class="btn" onclick={() => ex.cancelAll()}>Cancel all</button>{/if}
  </div>

  {#if trades}
    <div class="fade-in">
      <div class="thead"><span>Time</span><span class="r">Price, USD</span><span class="r">Amount, GOLD</span><span class="r">Started by</span></div>
      <div class="rows">
        {#each ex.trades.slice(0, 40) as t (t.id)}
          <div class="trow row" class:slide-in={t.live}>
            <span class="muted mono">{clock(t.time)}</span>
            <span class="r mono" class:strong={t.side === 'Buy'}>{price(t.price)}</span>
            <span class="r mono">{qty(t.quantity, pro)}</span>
            <span class="r side">{t.side === 'Buy' ? 'Buyer' : 'Seller'}<Glyph side={t.side} /></span>
          </div>
        {:else}
          <p class="empty">No trades yet. Place an order that crosses the book to make the first one.</p>
        {/each}
      </div>
    </div>
  {:else}
    <div class="fade-in">
      {#if !ex.me}
        <div class="empty block"><strong>Sign in to see your orders</strong><button class="btn btn-primary" onclick={() => (ex.ui.auth = 'login')}>Sign in</button></div>
      {:else if ex.myOrders.length === 0}
        <div class="empty block"><strong>No open orders</strong><span class="muted">Click a price in the order book to start.</span></div>
      {:else}
        <div class="scroll">
          <table class="t">
            <thead><tr><th scope="col" style="width: 12%">Order</th><th scope="col" style="width: 14%">Side</th><th scope="col" style="width: 16%" class="r">Price</th><th scope="col" style="width: 18%" class="r">Filled</th><th scope="col" style="width: 22%">Placed</th><th scope="col" style="width: 18%"><span class="sr-only">Actions</span></th></tr></thead>
            <tbody>
              {#each ex.myOrders as o (o.orderId)}
                <tr>
                  <td class="mono">#{o.orderId}</td>
                  <td><span class="side left"><Glyph side={o.side} />{o.side}</span></td>
                  <td class="mono r">{price(o.price)}</td>
                  <td class="mono r">{qty(o.quantity - o.remaining, pro)} of {qty(o.quantity, pro)}</td>
                  <td class="mono muted">{clock(o.createdAt)}</td>
                  <td class="r"><button class="btn" onclick={() => ex.cancel(o.orderId)}>Cancel</button></td>
                </tr>
              {/each}
            </tbody>
          </table>
        </div>
      {/if}
    </div>
  {/if}
</section>

<style>
  .activity { flex: 1; padding: 4px 16px 16px; min-height: 280px; }
  .tabsrow { display: flex; align-items: center; justify-content: space-between; border-bottom: 1px solid var(--fill); margin-bottom: 4px; }
  .tabs { display: flex; }
  .tabs button { position: relative; height: 48px; padding: 0 14px; border: 0; background: transparent; font-size: 14px; font-weight: 600; color: var(--mute); transition: color 0.22s; }
  .tabs button.on { color: var(--ink); }
  .line { position: absolute; left: 10px; right: 10px; bottom: -1px; height: 2px; border-radius: 1px; background: var(--ink); transform: scaleX(0); transition: transform 0.22s var(--ease); }
  .on .line { transform: scaleX(1); }
  .thead, .trow { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); align-items: center; padding: 0 10px; }
  .thead { font-size: 12px; color: var(--mute); padding-top: 8px; padding-bottom: 8px; }
  .trow { height: 36px; font-size: 14px; }
  .rows { overflow: hidden; }
  .r { text-align: right; justify-content: flex-end; }
  .strong { font-weight: 600; }
  .side { display: inline-flex; align-items: center; gap: 6px; font-size: 12px; color: var(--ink-2); justify-content: flex-end; }
  .side.left { justify-content: flex-start; font-size: 14px; color: var(--ink); }
  .empty { margin: 16px 10px; font-size: 14px; color: var(--mute); }
  .block { display: flex; flex-direction: column; align-items: center; gap: 8px; padding: 32px 12px; text-align: center; color: var(--ink); }
  .scroll { overflow-x: auto; }
  .t { width: 100%; min-width: 520px; border-collapse: separate; border-spacing: 0; overflow: clip; }
  .t th { text-align: left; font-size: 12px; font-weight: 500; color: var(--mute); padding: 10px; border-bottom: 1px solid var(--fill); }
  .t th.r { text-align: right; }
  .t td { padding: 8px 10px; font-size: 14px; border-bottom: 1px solid var(--fill); }
  .t tbody tr:last-child td { border-bottom: 0; }
</style>
