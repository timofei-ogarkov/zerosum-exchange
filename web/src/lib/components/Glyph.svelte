<script lang="ts">
  // Buyers are solid ▲, sellers are an outlined ▽: the one no-colour rule used everywhere.
  let { side, size = 10, invert = false }: { side: 'Buy' | 'Sell'; size?: number; invert?: boolean } = $props();
  const ink = $derived(invert ? '#FFFFFF' : '#0A0A0A');
  const paper = $derived(invert ? '#0A0A0A' : '#FFFFFF');
</script>

<svg width={size} height={size} viewBox="0 0 10 10" aria-hidden="true">
  {#if side === 'Buy'}
    <path d="M5 1.5l3.5 6.5h-7z" fill={ink}></path>
  {:else}
    <path d="M5 8.5L1.5 2h7z" fill={paper} stroke={ink} stroke-width="1.3" stroke-linejoin="round"></path>
  {/if}
</svg>
