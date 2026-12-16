<script lang="ts">
  import { ex } from '$lib/state.svelte';
  import Icon from './Icon.svelte';

  const steps = $derived([
    { label: 'Buy your first GOLD →', done: ex.progress.placed, primary: true, go: () => { ex.form.side = 'Buy'; ex.form.type = 'Limit'; if (ex.bestAsk !== null) ex.form.price = ex.bestAsk.toFixed(2); ex.form.pulse++; } },
    { label: 'Get your first fill', done: ex.progress.filled, primary: false, go: () => ex.form.pulse++ },
    { label: 'Say hi in Global chat', done: ex.progress.chatted, primary: false, go: () => ex.openChat(null) },
    { label: 'Finish in the top 3', done: !!ex.myRank && ex.myRank.rank <= 3, primary: false, go: () => ex.openPanel('board') }
  ]);
</script>

<section class="card starter" aria-label="Getting started">
  <div class="title">
    <span class="t">Getting started · {ex.stepsDone} of 4</span>
    <span class="bar"><span style="width: {ex.stepsDone * 25}%"></span></span>
  </div>
  {#each steps as s, i}
    <button class="btn step" class:btn-primary={s.primary && !s.done} class:done={s.done} onclick={s.go}>{i + 1} · {s.label}</button>
  {/each}
  <button class="icon-btn close" aria-label="Hide getting started" onclick={() => ex.mark('dismissed')}><Icon name="close" size={14} weight={2} /></button>
</section>

<style>
  .starter { min-height: 56px; display: flex; flex-wrap: wrap; align-items: center; gap: 10px 12px; padding: 10px 12px 10px 16px; animation: drop 0.35s var(--ease); }
  .title { display: flex; flex-direction: column; gap: 6px; min-width: 150px; }
  .t { font-size: 14px; font-weight: 600; }
  .bar { width: 120px; height: 4px; border-radius: 2px; background: var(--fill); overflow: hidden; }
  .bar span { display: block; height: 100%; background: var(--ink); transition: width 0.45s var(--ease); }
  .step { white-space: nowrap; }
  .done { color: var(--mute); text-decoration: line-through; border-color: var(--soft); }
  .close { margin-left: auto; }
  @keyframes drop { from { opacity: 0; transform: translateY(-8px); } to { opacity: 1; transform: none; } }
</style>
