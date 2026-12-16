<script lang="ts">
  import { ex } from '$lib/state.svelte';
  import Icon from './Icon.svelte';
  import Mark from './Mark.svelte';

  const unreadChat = $derived(ex.unreadGlobal + Object.values(ex.unreadDirect).reduce((a, b) => a + b, 0));
  function account() {
    if (!ex.me) {
      ex.ui.auth = 'login';
      return;
    }
    ex.setPanel(!ex.ui.panel);
  }
  const on = (view: string) => ex.ui.panel && ex.ui.view === view;
  function wallet() {
    if (!ex.me) {
      ex.ui.auth = 'register';
      return;
    }
    ex.openPanel('wallet');
  }
  function settings() {
    if (!ex.me) {
      ex.ui.auth = 'login';
      return;
    }
    ex.openPanel('home');
    ex.ui.menu = true;
  }
</script>

<nav class="rail" aria-label="Main">
  <div class="logo"><Mark size={28} color="#FFFFFF" /><span class="sr-only">ZeroSum</span></div>
  <div class="divider"></div>
  <button class="nav" class:current={!ex.ui.panel || ex.ui.view === 'home'} aria-label="Trade" onclick={() => ex.ui.panel && ex.openPanel('home')}><Icon name="trade" size={22} weight={1.9} /></button>
  <button class="nav" class:current={on('wallet')} aria-label="Portfolio" onclick={wallet}><Icon name="wallet" size={22} /></button>
  <button class="nav tall" class:current={on('board')} aria-label={ex.myRank ? `Leaderboard, you are number ${ex.myRank.rank}` : 'Leaderboard'} onclick={() => ex.openPanel('board')}>
    <Icon name="board" size={22} />{#if ex.myRank}<span class="rank mono">#{ex.myRank.rank}</span>{/if}
  </button>
  <button class="nav" class:current={on('chat')} aria-label={unreadChat ? `Chat, ${unreadChat} unread` : 'Chat'} onclick={() => ex.openChat(null)}>
    <Icon name="chat" size={22} />{#if unreadChat}<span class="dot"></span>{/if}
  </button>
  <button class="nav" aria-label="Players" onclick={() => ex.openPanel('home')}><Icon name="users" size={22} /></button>
  <div class="spacer"></div>
  <button class="nav" aria-label="Settings" onclick={settings}><Icon name="settings" size={22} weight={1.7} /></button>
  <button class="avatar" aria-label={ex.me ? 'Account panel' : 'Sign in'} aria-expanded={ex.me ? ex.ui.panel : undefined} onclick={account}>
    {#if ex.me}{ex.me.userName.slice(0, 1).toUpperCase()}{:else}<Icon name="login" size={18} color="#0A0A0A" />{/if}
  </button>
</nav>

<style>
  .rail { position: sticky; top: 12px; width: 76px; height: calc(100vh - 24px); flex-shrink: 0; margin-right: 12px; background: var(--ink); border-radius: var(--r-24); padding: 14px 0; display: flex; flex-direction: column; align-items: center; gap: 8px; }
  .logo { width: 48px; height: 48px; display: flex; align-items: center; justify-content: center; }
  .divider { width: 36px; height: 1px; background: var(--ink-2); margin: 4px 0 6px; }
  .nav { position: relative; width: 48px; height: 48px; border: 0; border-radius: var(--r-12); background: transparent; color: var(--edge); display: flex; flex-direction: column; align-items: center; justify-content: center; gap: 2px; transition: background-color 0.2s; }
  .nav:hover { background: #262626; }
  .nav.current { background: var(--paper); color: var(--ink); }
  .nav.tall { height: 56px; }
  .rank { font-size: 12px; font-weight: 600; color: var(--paper); }
  .current .rank { color: var(--ink); }
  .dot { position: absolute; top: 9px; right: 9px; width: 9px; height: 9px; border-radius: 50%; background: var(--paper); border: 2px solid var(--ink); }
  .spacer { flex: 1; }
  .avatar { width: 40px; height: 40px; margin-top: 4px; border-radius: 50%; border: 2px solid var(--ink-2); background: var(--paper); color: var(--ink); font-weight: 600; font-size: 15px; display: flex; align-items: center; justify-content: center; }
  @media (max-width: 760px) {
    .rail { position: fixed; top: auto; left: 8px; right: 8px; bottom: 8px; width: auto; height: 64px; margin: 0; padding: 0 12px; flex-direction: row; justify-content: space-between; z-index: 40; }
    .logo, .divider, .spacer { display: none; }
    .nav.tall { height: 48px; }
    .rank { display: none; }
  }
</style>
