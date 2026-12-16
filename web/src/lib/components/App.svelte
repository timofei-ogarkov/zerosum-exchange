<script lang="ts">
  import { onMount } from 'svelte';
  import { ex } from '$lib/state.svelte';
  import Intro from './Intro.svelte';
  import TradeScreen from './TradeScreen.svelte';
  import AuthDialog from './AuthDialog.svelte';
  import Dialogs from './Dialogs.svelte';
  import Toasts from './Toasts.svelte';

  // The full intro plays every time the site opens; Skip intro or Esc jumps to the end.
  let phase = $state<'intro' | 'app'>('intro');

  onMount(() => {
    ex.init();
  });

  function enter() {
    phase = 'app';
  }
</script>

{#if phase === 'intro'}
  <Intro onenter={enter} />
{:else}
  <TradeScreen />
{/if}

<AuthDialog />
<Dialogs />
<Toasts />
