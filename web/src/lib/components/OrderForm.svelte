<script lang="ts">
  import { ex, TICK } from '$lib/state.svelte';
  import { money, qty, floorTo } from '$lib/format';

  const f = ex.form;
  const buy = $derived(f.side === 'Buy');
  const market = $derived(f.type === 'Market');
  const pro = $derived(ex.mode === 'pro');
  const amount = $derived(Number(f.amount) || 0);
  const limit = $derived(Number(f.price) || 0);
  const refPrice = $derived(market ? (buy ? ex.bestAsk : ex.bestBid) ?? ex.lastPrice ?? 0 : limit);
  const total = $derived(amount * refPrice);
  const free = $derived(ex.me ? (buy ? ex.me.usdAvailable : ex.me.goldAvailable) : null);
  const offline = $derived(ex.connection === 'offline');
  const marketBuy = $derived(buy && market);
  const label = $derived(
    !ex.me ? 'Create an account to trade'
    : offline ? 'Offline · reconnecting'
    : marketBuy ? 'Market buy is not available yet'
    : `${buy ? 'Buy' : 'Sell'} ${qty(amount)} GOLD @ ${market ? 'best price' : limit.toFixed(2)}`
  );
  const disabled = $derived(!!ex.me && (offline || marketBuy || f.busy));

  let card: HTMLElement | undefined = $state();
  let amountInput: HTMLInputElement | undefined = $state();
  let pulsing = $state(false);
  $effect(() => {
    if (f.pulse > 0) {
      pulsing = false;
      requestAnimationFrame(() => (pulsing = true));
      amountInput?.focus();
    }
  });

  function step(dir: 1 | -1) {
    const base = Number(f.price) || ex.lastPrice || 0;
    f.price = Math.max(TICK, Math.round((base + dir * TICK) * 100) / 100).toFixed(2);
  }

  function share(pct: number) {
    if (!ex.me) return;
    if (buy) {
      const p = refPrice || ex.lastPrice || 0;
      if (p > 0) f.amount = String(floorTo((ex.me.usdAvailable * pct) / p, 4));
    } else {
      f.amount = String(floorTo(ex.me.goldAvailable * pct, 4));
    }
  }

  function submit(e: SubmitEvent) {
    e.preventDefault();
    ex.placeOrder();
  }

  // Pro keys work only while focus is inside the order card, so typing elsewhere is never hijacked.
  function keys(e: KeyboardEvent) {
    if (!pro) return;
    const typing = e.target instanceof HTMLInputElement;
    if (e.key === 'ArrowUp' && !typing) { e.preventDefault(); step(1); }
    else if (e.key === 'ArrowDown' && !typing) { e.preventDefault(); step(-1); }
    else if ((e.key === 'b' || e.key === 'B') && !typing) f.side = 'Buy';
    else if ((e.key === 's' || e.key === 'S') && !typing) f.side = 'Sell';
  }
</script>

<!-- Keys only enhance the focusable controls inside; every action also has a button. -->
<!-- svelte-ignore a11y_no_noninteractive_element_interactions -->
<section class="card form" class:pulse={pulsing} bind:this={card} onanimationend={() => (pulsing = false)} onkeydown={keys} aria-label="Place an order">
  <form onsubmit={submit}>
    <div class="side" role="radiogroup" aria-label="Side">
      <span class="pill" class:sell={!buy} style="transform: translateX({buy ? '0' : '100%'})"></span>
      <button type="button" role="radio" aria-checked={buy} class:on={buy} onclick={() => (f.side = 'Buy')}>Buy</button>
      <button type="button" role="radio" aria-checked={!buy} class:on={!buy} class:sellon={!buy} onclick={() => (f.side = 'Sell')}>Sell</button>
    </div>

    <div class="types" role="radiogroup" aria-label="Order type">
      <span class="tip"><button type="button" role="radio" aria-checked={!market} class:on={!market} aria-describedby="tip-limit" onclick={() => (f.type = 'Limit')}><span class="dotted">Limit</span></button><span class="pop" role="tooltip" id="tip-limit">You choose the price. The order waits in the book until someone matches it.</span></span>
      <span class="tip"><button type="button" role="radio" aria-checked={market} class:on={market} aria-describedby="tip-market" onclick={() => (f.type = 'Market')}><span class="dotted">Market</span></button><span class="pop" role="tooltip" id="tip-market">Trade right now at the best prices in the book. Whatever cannot fill is dropped.</span></span>
    </div>

    <div class="two">
      <label class="field">Price, USD
        <span class="stepper" class:disabled={market}>
          <button type="button" aria-label="Lower price by one tick" disabled={market} onclick={() => step(-1)}>−</button>
          <input inputmode="decimal" aria-label="Price, USD" disabled={market} value={market ? 'Best price' : f.price} oninput={(e) => (f.price = e.currentTarget.value)} />
          <button type="button" aria-label="Raise price by one tick" disabled={market} onclick={() => step(1)}>+</button>
        </span>
      </label>
      <label class="field">Amount, GOLD
        <input class="input mono" inputmode="decimal" bind:value={f.amount} bind:this={amountInput} />
      </label>
    </div>

    <div class="pct">
      {#each [[0.25, '25%'], [0.5, '50%'], [0.75, '75%'], [1, 'Max']] as [p, t]}
        <button type="button" class="btn" disabled={!ex.me} onclick={() => share(p as number)}>{t}</button>
      {/each}
    </div>

    <div class="sum">
      <div><span class="muted">{buy ? 'You pay' : 'You receive'}{market ? ' about' : ''}</span><span class="mono">{money(total)} USD</span></div>
      <div><span class="muted">Free to use</span><span class="mono">{free === null ? '—' : buy ? `${money(free)} USD` : `${qty(free)} GOLD`}</span></div>
    </div>

    {#if ex.me}
      <button class="btn btn-lg submit" class:sell={!buy} type="submit" {disabled}>{f.busy ? 'Placing…' : label}</button>
    {:else}
      <button class="btn btn-lg btn-primary" type="button" onclick={() => (ex.ui.auth = 'register')}>{label}</button>
      <button class="btn btn-ghost" type="button" onclick={() => (ex.ui.auth = 'login')}>I already have an account</button>
    {/if}
    <p class="note">
      {#if market}Whatever cannot fill right away is dropped. No fees, no real money.
      {:else}{buy ? `${money(total)} USD` : `${qty(amount)} GOLD`} will be reserved until the order fills or you cancel it. No fees, no real money.{/if}
    </p>
    {#if pro}<p class="note">Keys here: B / S side · ↑ ↓ price · Enter place</p>{/if}
  </form>
</section>

<style>
  .form { padding: 16px; }
  form { display: flex; flex-direction: column; gap: 12px; }
  .side { position: relative; display: grid; grid-template-columns: 1fr 1fr; background: var(--fill); border-radius: var(--r-12); padding: 4px; }
  .side .pill { position: absolute; top: 4px; bottom: 4px; left: 4px; width: calc(50% - 4px); border-radius: 9px; background: var(--ink); border: 1.5px solid var(--ink); transition: transform 0.22s var(--ease), background-color 0.22s; }
  .side .pill.sell { background: var(--paper); }
  .side button { position: relative; height: 40px; border: 0; background: transparent; font-size: 14px; font-weight: 600; color: var(--ink-2); transition: color 0.22s; }
  .side button.on { color: var(--paper); }
  .side button.sellon { color: var(--ink); }
  .types { display: flex; gap: 18px; }
  .types button { height: 32px; padding: 0; border: 0; border-bottom: 2px solid transparent; background: none; font-size: 14px; font-weight: 600; color: var(--mute); }
  .types button.on { color: var(--ink); border-bottom-color: var(--ink); }
  .dotted { border-bottom: 1px dotted var(--edge); }
  .two { display: grid; grid-template-columns: 1fr 1fr; gap: 10px; }
  .stepper { display: flex; align-items: center; height: 44px; border: 1px solid var(--edge); border-radius: var(--r-12); background: var(--paper); overflow: hidden; }
  .stepper:focus-within { box-shadow: 0 0 0 2px var(--paper), 0 0 0 4px var(--ink); }
  .stepper.disabled { background: var(--paper-2); }
  .stepper button { width: 32px; height: 100%; border: 0; background: transparent; font-size: 16px; color: var(--ink-2); }
  .stepper input { flex: 1; min-width: 0; width: 100%; height: 100%; border: 0; outline: none; background: transparent; text-align: center; font: 500 14px var(--mono); color: var(--ink); }
  .pct { display: grid; grid-template-columns: repeat(4, 1fr); gap: 6px; }
  .pct .btn { font-size: 12px; color: var(--ink-2); padding: 0; }
  .sum { display: flex; flex-direction: column; gap: 6px; padding: 12px; border-radius: var(--r-12); background: var(--paper-2); font-size: 14px; }
  .sum div { display: flex; justify-content: space-between; gap: 8px; }
  .submit { border: 1.5px solid var(--ink); background: var(--ink); color: var(--paper); }
  .submit.sell { background: var(--paper); color: var(--ink); }
  .submit:disabled { background: var(--fill); color: var(--mute); border-color: var(--soft); }
  .note { margin: 0; font-size: 12px; line-height: 1.5; color: var(--mute); }
</style>
