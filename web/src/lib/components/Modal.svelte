<script lang="ts">
  import type { Snippet } from 'svelte';
  import Icon from './Icon.svelte';

  let { open, title, onclose, children }: { open: boolean; title: string; onclose: () => void; children: Snippet } = $props();
  let dialog: HTMLDialogElement | undefined = $state();

  $effect(() => {
    if (!dialog) return;
    if (open && !dialog.open) dialog.showModal();
    if (!open && dialog.open) dialog.close();
  });
</script>

<dialog bind:this={dialog} onclose={onclose} aria-label={title}>
  {#if open}
    <div class="head">
      <h2>{title}</h2>
      <button class="icon-btn" aria-label="Close" onclick={onclose}><Icon name="close" size={16} /></button>
    </div>
    {@render children()}
  {/if}
</dialog>

<style>
  dialog { width: min(420px, calc(100vw - 32px)); border: 0; border-radius: var(--r-24); padding: 20px; box-shadow: 0 30px 80px rgba(0, 0, 0, 0.25); color: var(--ink); }
  dialog[open] { animation: pop 0.3s var(--ease); }
  dialog::backdrop { background: rgba(10, 10, 10, 0.32); backdrop-filter: blur(4px); }
  .head { display: flex; align-items: center; justify-content: space-between; margin-bottom: 14px; }
  h2 { margin: 0; font-size: 22px; font-weight: 600; }
  @keyframes pop { from { opacity: 0; transform: translateY(8px) scale(0.98); } to { opacity: 1; transform: none; } }
</style>
