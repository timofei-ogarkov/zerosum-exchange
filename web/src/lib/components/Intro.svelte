<script lang="ts">
  import { ex } from '$lib/state.svelte';
  import { money, qty } from '$lib/format';

  let { onenter }: { onenter: () => void } = $props();
  let skipped = $state(false);
  let leaving = $state(false);
  let showHow = $state(false);

  function enter() {
    leaving = true;
    setTimeout(onenter, 380);
  }

  function onkey(e: KeyboardEvent) {
    if (!skipped && (e.key === 'Escape' || e.key === ' ')) skipped = true;
  }
</script>

<svelte:window onkeydown={onkey} />

<main class="intro" class:skip={skipped} class:leaving>
  <button class="btn skipbtn" onclick={() => (skipped = true)}>Skip intro</button>
  <div class="stack">
    <div class="logo" role="img" aria-label="ZeroSum">
      <div class="mark">
        <svg class="spring" width="100" height="100" viewBox="0 0 100 100" aria-hidden="true">
          <circle class="ring" cx="50" cy="50" r="32" fill="none" stroke="#0A0A0A" stroke-width="9" transform="rotate(-53 50 50)"></circle>
          <line class="cut" x1="80" y1="10" x2="20" y2="90" stroke="#0A0A0A" stroke-width="9"></line>
        </svg>
      </div>
      <div class="word" aria-hidden="true">
        {#each 'ZeroSum'.split('') as letter, i}<span class="l" style="animation-delay: {0.9 + i * 0.035}s">{letter}</span>{/each}
      </div>
    </div>
    <p class="in tagline" style="animation-delay: 1.35s">A live exchange where money never appears or disappears.</p>
    <p class="in offer" style="animation-delay: 1.45s">
      Free · fake money · you start with {money(10000).replace('.00', '')} USD + 10 GOLD · {ex.presence.players} {ex.presence.players === 1 ? 'player' : 'players'} online
    </p>
    <div class="in sum mono" style="animation-delay: 1.5s">
      <span class="live"><span class="dot" class:off={!ex.ledger}></span>{ex.ledger ? 'live ledger' : 'connecting'}</span>
      <span>Σ USD = {ex.ledger ? money(ex.ledger.usd) : '…'}</span><span class="slash">/</span><span>Σ GOLD = {ex.ledger ? qty(ex.ledger.gold, true) : '…'}</span>
    </div>
    <div class="in actions" style="animation-delay: 1.6s">
      <button class="btn btn-primary cta" onclick={enter}>
        Enter the exchange
        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="#FFFFFF" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M5 12h14M13 6l6 6-6 6"></path></svg>
      </button>
      <button class="how" aria-expanded={showHow} onclick={() => (showHow = !showHow)}>How it works</button>
    </div>
    {#if showHow}
      <ol class="explain fade-in">
        <li>Every new player gets 10&#8239;000 USD and 10 GOLD. None of it is real money.</li>
        <li>You place orders to buy or sell GOLD. Your money is reserved until the order fills or you cancel it.</li>
        <li>Every trade moves money between two players, so the total of each asset never changes. The Σ line proves it after every trade.</li>
      </ol>
    {/if}
  </div>
</main>

<style>
  .intro { position: fixed; inset: 0; background: #fff; display: flex; align-items: center; justify-content: center; padding: 24px; transition: opacity 0.38s var(--ease), transform 0.38s var(--ease); }
  .intro.leaving { opacity: 0; transform: scale(0.98); }
  .stack { display: flex; flex-direction: column; align-items: center; gap: 28px; text-align: center; }
  .logo { display: flex; align-items: center; gap: 28px; }
  .mark { width: 100px; height: 100px; flex-shrink: 0; animation: glide 0.6s var(--ease) 0.85s both; }
  .ring { stroke-dasharray: 202; stroke-dashoffset: 202; animation: draw 0.6s cubic-bezier(0.65, 0, 0.35, 1) forwards; }
  .cut { stroke-dasharray: 100; stroke-dashoffset: 100; animation: draw 0.3s var(--ease) 0.5s forwards; }
  .spring { animation: spring 0.6s linear(0, 0.36 8%, 0.86 20%, 1.06 32%, 1.04 44%, 0.99 60%, 1) 0.8s both; }
  .word { font: 700 92px/1.1 var(--mono); letter-spacing: -0.03em; white-space: nowrap; animation: reveal 0.6s var(--ease) 0.85s both; }
  .l { display: inline-block; opacity: 0; animation: rise 0.5s var(--ease) forwards; }
  .in { opacity: 0; animation: rise 0.6s var(--ease) forwards; }
  .tagline { margin: 0; max-width: 30ch; font-size: 22px; line-height: 1.45; text-wrap: balance; }
  .offer { margin: 0; font-size: 14px; color: var(--mute); }
  .sum { display: flex; align-items: center; gap: 14px; padding: 8px 14px; border-radius: var(--r-12); background: var(--paper-2); font-size: 14px; color: var(--ink-2); }
  .live { display: inline-flex; align-items: center; gap: 6px; font: 12px var(--sans); color: var(--mute); }
  .dot { width: 7px; height: 7px; border-radius: 50%; background: var(--ink); }
  .dot.off { background: transparent; border: 1.5px solid var(--edge); }
  .slash { color: var(--edge); }
  .actions { display: flex; gap: 20px; align-items: center; margin-top: 8px; }
  .cta { height: 52px; padding: 0 26px; border-radius: 26px; font-size: 16px; font-weight: 600; }
  .how { border: 0; background: none; font-size: 16px; font-weight: 500; text-decoration: underline; text-underline-offset: 4px; }
  .explain { margin: 0; max-width: 520px; text-align: left; font-size: 14px; line-height: 1.6; color: var(--ink-2); display: flex; flex-direction: column; gap: 6px; }
  .skipbtn { position: absolute; top: 24px; right: 24px; height: 40px; border-radius: 20px; color: var(--ink-2); animation: out 0.2s ease-out 1.8s forwards; }
  .skip * { animation-duration: 0s !important; animation-delay: 0s !important; }
  @keyframes draw { to { stroke-dashoffset: 0; } }
  @keyframes reveal { from { clip-path: inset(0 100% 0 0); } to { clip-path: inset(0 0 0 0); } }
  @keyframes spring { from { transform: scale(0.9); } to { transform: scale(1); } }
  @keyframes glide { from { transform: translateX(207px); } to { transform: translateX(0); } }
  @keyframes rise { from { opacity: 0; transform: translateY(16px); filter: blur(6px); } to { opacity: 1; transform: none; filter: blur(0); } }
  @keyframes out { to { opacity: 0; visibility: hidden; } }
  @media (max-width: 720px) {
    .word { font-size: 52px; }
    .mark { width: 60px; height: 60px; animation-name: none; }
    .mark svg { width: 60px; height: 60px; }
    .logo { gap: 16px; }
    .sum { flex-wrap: wrap; justify-content: center; }
  }
  @media (prefers-reduced-motion: reduce) {
    .ring, .cut { stroke-dashoffset: 0; }
    .l, .in { opacity: 1; }
    .skipbtn { display: none; }
  }
</style>
