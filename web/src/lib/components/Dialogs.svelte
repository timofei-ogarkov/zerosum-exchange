<script lang="ts">
  import { ex } from '$lib/state.svelte';
  import { ApiError } from '$lib/api';
  import Modal from './Modal.svelte';

  let oldPassword = $state('');
  let newPassword = $state('');
  let confirmName = $state('');
  let error = $state('');
  let busy = $state(false);

  function close() {
    ex.ui.dialog = null;
    error = '';
    oldPassword = newPassword = confirmName = '';
  }

  async function changePassword(e: SubmitEvent) {
    e.preventDefault();
    busy = true;
    error = '';
    try {
      await ex.changePassword(oldPassword, newPassword);
      oldPassword = newPassword = '';
    } catch (err) {
      error = err instanceof ApiError ? err.message : 'Something went wrong';
    } finally {
      busy = false;
    }
  }

  async function deleteAccount(e: SubmitEvent) {
    e.preventDefault();
    busy = true;
    error = '';
    try {
      await ex.deleteAccount();
      confirmName = '';
    } catch (err) {
      error = err instanceof ApiError ? err.message : 'Something went wrong';
    } finally {
      busy = false;
    }
  }
</script>

<Modal open={ex.ui.dialog === 'password'} title="Change password" onclose={close}>
  <form onsubmit={changePassword}>
    <label class="field">Current password<input class="input" type="password" bind:value={oldPassword} autocomplete="current-password" required /></label>
    <label class="field">New password<input class="input" type="password" bind:value={newPassword} autocomplete="new-password" minlength="8" required /></label>
    {#if error}<p class="error" role="alert">{error}</p>{/if}
    <button class="btn btn-primary btn-lg" type="submit" disabled={busy}>Change password</button>
  </form>
</Modal>

<Modal open={ex.ui.dialog === 'delete'} title="Close your account" onclose={close}>
  <form onsubmit={deleteAccount}>
    <p class="text">Your open orders are cancelled and you are signed out everywhere. Your past trades stay in the ledger, because removing them would change the total of the exchange. This cannot be undone.</p>
    <label class="field">Type your user name to confirm<input class="input" bind:value={confirmName} required /></label>
    {#if error}<p class="error" role="alert">{error}</p>{/if}
    <button class="btn btn-lg danger" type="submit" disabled={busy || confirmName !== ex.me?.userName}>Close account</button>
  </form>
</Modal>

<style>
  form { display: flex; flex-direction: column; gap: 12px; }
  .text { margin: 0; font-size: 14px; line-height: 1.5; color: var(--ink-2); }
  .error { margin: 0; padding: 10px 12px; border-radius: var(--r-12); border: 1px solid var(--ink); font-size: 14px; }
  .danger { border: 1.5px solid var(--ink); background: var(--paper); font-weight: 600; }
  .danger:disabled { opacity: 0.4; }
</style>
