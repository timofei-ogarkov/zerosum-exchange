<script lang="ts">
  import { ex, type Toast } from '$lib/state.svelte';
  import Icon from './Icon.svelte';
  import Glyph from './Glyph.svelte';

  // Each toast lives 4 s; hovering or focusing it pauses the clock.
  const timers = new Map<number, { left: number; started: number; handle: ReturnType<typeof setTimeout> | null }>();

  $effect(() => {
    for (const t of ex.toasts) {
      if (!timers.has(t.id)) {
        timers.set(t.id, { left: 4000, started: Date.now(), handle: setTimeout(() => ex.dismiss(t.id), 4000) });
      }
    }
    for (const id of [...timers.keys()]) {
      if (!ex.toasts.some((t) => t.id === id)) {
        const timer = timers.get(id)!;
        if (timer.handle) clearTimeout(timer.handle);
        timers.delete(id);
      }
    }
  });

  function pause(t: Toast) {
    const timer = timers.get(t.id);
    if (!timer || !timer.handle) return;
    clearTimeout(timer.handle);
    timer.handle = null;
    timer.left -= Date.now() - timer.started;
  }

  function resume(t: Toast) {
    const timer = timers.get(t.id);
    if (!timer || timer.handle) return;
    timer.started = Date.now();
    timer.handle = setTimeout(() => ex.dismiss(t.id), Math.max(timer.left, 1200));
  }
</script>

<div class="stack" role="status" aria-live="polite">
  {#each ex.toasts as t (t.id)}
    <div class="toast" onmouseenter={() => pause(t)} onmouseleave={() => resume(t)} onfocusin={() => pause(t)} onfocusout={() => resume(t)} role="group">
      <span class="icon"><Glyph side={t.hollow ? 'Sell' : 'Buy'} size={12} invert /></span>
      <span class="text"><strong>{t.title}</strong>{#if t.body}<span>{t.body}</span>{/if}</span>
      {#if t.action}<button class="act" onclick={() => { t.action!.run(); ex.dismiss(t.id); }}>{t.action.label}</button>{/if}
      <button class="x" aria-label="Dismiss" onclick={() => ex.dismiss(t.id)}><Icon name="close" size={14} color="#FFFFFF" weight={2} /></button>
    </div>
  {/each}
</div>

<style>
  .stack { position: fixed; top: 92px; left: 50%; transform: translateX(-50%); z-index: 60; display: flex; flex-direction: column; gap: 8px; align-items: center; pointer-events: none; }
  .toast { pointer-events: auto; display: flex; align-items: center; gap: 12px; padding: 10px 10px 10px 12px; max-width: min(560px, calc(100vw - 24px)); background: var(--ink); color: var(--paper); border-radius: var(--r-16); box-shadow: 0 20px 50px rgba(0, 0, 0, 0.25); animation: in 0.35s var(--ease); }
  .icon { width: 32px; height: 32px; flex-shrink: 0; border-radius: 50%; border: 1.5px solid var(--paper); display: flex; align-items: center; justify-content: center; }
  .text { display: flex; flex-direction: column; gap: 2px; font-size: 12px; color: var(--soft); min-width: 0; }
  .text strong { font-size: 14px; font-weight: 600; color: var(--paper); }
  .act { height: 36px; padding: 0 14px; border: 0; border-radius: var(--r-12); background: var(--ink-2); color: var(--paper); font-size: 14px; font-weight: 500; }
  .x { width: 36px; height: 36px; border: 0; border-radius: var(--r-12); background: transparent; display: flex; align-items: center; justify-content: center; }
  @keyframes in { from { opacity: 0; transform: translateY(-12px) scale(0.97); } to { opacity: 1; transform: none; } }
</style>
