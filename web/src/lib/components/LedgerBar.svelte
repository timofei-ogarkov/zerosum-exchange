<script lang="ts">
  import { ex } from '$lib/state.svelte';
  import { money, qty } from '$lib/format';
  import Mark from './Mark.svelte';

  // Ticks so "checked n s ago" stays honest.
  let now = $state(Date.now());
  $effect(() => {
    const id = setInterval(() => (now = Date.now()), 1000);
    return () => clearInterval(id);
  });

  const live = $derived(ex.connection === 'live');
  const ago = $derived(ex.ledger ? Math.max(0, Math.round((now - new Date(ex.ledger.checkedAt).getTime()) / 1000)) : null);
  const status = $derived(
    ex.connection === 'live' ? 'Live' : ex.connection === 'connecting' ? 'Connecting…' : ex.connection === 'reconnecting' ? 'Reconnecting…' : 'Offline'
  );
</script>

<footer class="surface bar" aria-label="Ledger status">
  <span class="ring" title="Zero-sum check"><Mark size={18} color={live ? '#0A0A0A' : '#8A8A8A'} dashed={!live} beat={ex.ledgerBeat} /></span>
  {#if ex.ledger}
    <span class="mono">Σ USD {money(ex.ledger.usd)}</span>
    <span class="mono">Σ GOLD {qty(ex.ledger.gold)}</span>
    <span class="muted">{ex.ledger.balanced ? 'zero-sum check passed' : 'ledger does not sum to zero'} · {ago === 0 ? 'just now' : `${ago} s ago`}</span>
  {:else}
    <span class="muted">Waiting for the first ledger check…</span>
  {/if}
  <span class="grow"></span>
  <span class="state" role="status"><span class="dot" class:on={live}></span>{status}</span>
  <span class="muted">{ex.presence.players} {ex.presence.players === 1 ? 'player' : 'players'} · {ex.presence.watching} watching</span>
</footer>

<style>
  .bar { height: 40px; flex-shrink: 0; display: flex; align-items: center; gap: 14px; padding: 0 16px; font-size: 12px; color: var(--ink-2); white-space: nowrap; overflow: hidden; }
  .ring { display: inline-flex; }
  .grow { flex: 1; }
  .state { display: inline-flex; align-items: center; gap: 6px; }
  .dot { width: 8px; height: 8px; border-radius: 50%; border: 1.5px solid var(--ink); }
  .dot.on { background: var(--ink); }
  @media (max-width: 760px) { .bar .muted:last-child { display: none; } }
</style>
