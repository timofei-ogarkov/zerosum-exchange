<script lang="ts">
  import { ex, START_USD, START_GOLD } from '$lib/state.svelte';
  import { ApiError } from '$lib/api';
  import { money } from '$lib/format';
  import Modal from './Modal.svelte';

  let userName = $state('');
  let email = $state('');
  let password = $state('');
  let error = $state('');
  let busy = $state(false);
  const isLogin = $derived(ex.ui.auth === 'login');

  async function submit(e: SubmitEvent) {
    e.preventDefault();
    error = '';
    busy = true;
    try {
      if (isLogin) await ex.login(userName.trim(), password);
      else await ex.register(userName.trim(), email.trim(), password);
      password = '';
    } catch (err) {
      error = err instanceof ApiError ? err.message : 'Something went wrong';
    } finally {
      busy = false;
    }
  }

  function switchTo(mode: 'login' | 'register') {
    error = '';
    ex.ui.auth = mode;
  }
</script>

<Modal open={ex.ui.auth !== null} title={isLogin ? 'Sign in' : 'Create your account'} onclose={() => (ex.ui.auth = null)}>
  <div class="seg tabs" role="tablist">
    <span class="pill" style="width: calc(50% - 3px); transform: translateX({isLogin ? '100%' : '0'})"></span>
    <button role="tab" aria-selected={!isLogin} onclick={() => switchTo('register')}>Create account</button>
    <button role="tab" aria-selected={isLogin} onclick={() => switchTo('login')}>Sign in</button>
  </div>
  <form onsubmit={submit}>
    <label class="field">{isLogin ? 'User name or email' : 'User name'}
      <!-- svelte-ignore a11y_autofocus -->
      <input class="input" bind:value={userName} autofocus autocomplete="username" required minlength={isLogin ? 1 : 3} maxlength={isLogin ? 200 : 20} pattern={isLogin ? undefined : '[A-Za-z0-9]{3,20}'} />
    </label>
    {#if !isLogin}
      <span class="hint">3 to 20 letters or digits. Other players see this name.</span>
      <label class="field">Email
        <input class="input" type="email" bind:value={email} autocomplete="email" required />
      </label>
    {/if}
    <label class="field">Password
      <input class="input" type="password" bind:value={password} autocomplete={isLogin ? 'current-password' : 'new-password'} required minlength={isLogin ? 1 : 8} />
    </label>
    {#if !isLogin}<span class="hint">At least 8 characters.</span>{/if}
    {#if error}<p class="error" role="alert">{error}</p>{/if}
    <button class="btn btn-primary btn-lg" type="submit" disabled={busy}>{busy ? 'One moment…' : isLogin ? 'Sign in' : 'Create account'}</button>
    {#if !isLogin}<p class="note">You start with {money(START_USD)} USD and {START_GOLD} GOLD. Free, and no real money.</p>{/if}
  </form>
</Modal>

<style>
  .tabs { margin-bottom: 16px; }
  form { display: flex; flex-direction: column; gap: 12px; }
  .hint, .note { font-size: 12px; color: var(--mute); margin: -4px 0 0; }
  .note { margin: 0; text-align: center; }
  .error { margin: 0; padding: 10px 12px; border-radius: var(--r-12); border: 1px solid var(--ink); font-size: 14px; }
</style>
