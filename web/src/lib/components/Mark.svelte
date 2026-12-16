<script lang="ts">
  // The ZeroSum mark: a ring cut by a slash. `beat` restarts the slash sweep.
  let { size = 24, color = 'currentColor', stroke = 10, dashed = false, beat = 0 }: { size?: number; color?: string; stroke?: number; dashed?: boolean; beat?: number } = $props();
</script>

<svg width={size} height={size} viewBox="0 0 100 100" aria-hidden="true">
  <circle cx="50" cy="50" r="32" fill="none" stroke={color} stroke-width={stroke} stroke-dasharray={dashed ? '12 10' : 'none'}></circle>
  {#key beat}
    <line class:beat={beat > 0} x1="80" y1="10" x2="20" y2="90" stroke={color} stroke-width={stroke}></line>
  {/key}
</svg>

<style>
  line { stroke-dasharray: 100; stroke-dashoffset: 0; }
  .beat { animation: sweep 0.3s var(--ease); }
  @keyframes sweep { from { stroke-dashoffset: 100; } to { stroke-dashoffset: 0; } }
</style>
