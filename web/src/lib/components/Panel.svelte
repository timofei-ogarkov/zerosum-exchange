<script lang="ts">
  import { tick } from 'svelte';
  import { ex } from '$lib/state.svelte';
  import { money, signedMoney, qty, price, clock } from '$lib/format';
  import Icon from './Icon.svelte';

  let search = $state('');
  let draft = $state('');
  let newTo = $state('');
  let composing = $state(false);
  let gsOpen = $state(false);
  let log: HTMLDivElement | undefined = $state();

  const second = $derived(ex.ui.view !== 'home');
  const players = $derived(
    ex.board.entries.filter((e) => e.userName !== ex.me?.userName && e.userName.toLowerCase().includes(search.trim().toLowerCase()))
  );
  const messages = $derived(
    ex.ui.chatWith === null
      ? ex.globalChat
      : ex.directs.filter((m) => m.from === ex.ui.chatWith || m.to === ex.ui.chatWith)
  );
  const steps = $derived([
    { label: 'Place your first order', done: ex.progress.placed, go: () => ex.form.pulse++ },
    { label: 'Get your first fill', done: ex.progress.filled, go: () => ex.form.pulse++ },
    { label: 'Say hi in Global chat', done: ex.progress.chatted, go: () => ex.openChat(null) },
    { label: 'Finish in the top 3', done: !!ex.myRank && ex.myRank.rank <= 3, go: () => ex.openPanel('board') }
  ]);

  $effect(() => {
    void messages.length;
    void ex.ui.view;
    tick().then(() => log?.scrollTo({ top: log.scrollHeight }));
  });

  async function send(e: SubmitEvent) {
    e.preventDefault();
    const text = draft.trim();
    if (!text) return;
    draft = '';
    if (ex.ui.chatWith === null) await ex.sendGlobal(text);
    else await ex.sendDirect(ex.ui.chatWith, text);
  }

  function startDm(e: SubmitEvent) {
    e.preventDefault();
    const to = newTo.trim();
    if (!to) return;
    composing = false;
    newTo = '';
    ex.openChat(to);
  }

  async function copyInvite() {
    try {
      await navigator.clipboard.writeText(location.origin);
      ex.toast({ title: 'Link copied', body: 'Send it to a friend: same start, see who ends higher.' });
    } catch {
      ex.toast({ title: location.origin, body: 'Copy this address and send it to a friend.' });
    }
  }
</script>

<aside class="panel" aria-label="Account panel">
  <div class="head">
    {#if ex.me}
      <span class="avatar">{ex.me.userName.slice(0, 1).toUpperCase()}</span>
      <button class="who" aria-haspopup="menu" aria-expanded={ex.ui.menu} onclick={() => (ex.ui.menu = !ex.ui.menu)}>
        <span class="name">{ex.me.userName}<span class="chev" class:up={ex.ui.menu}><Icon name="chevron" size={16} weight={2} /></span></span>
        <span class="muted small">Signed in</span>
      </button>
    {:else}
      <span class="avatar ghost"><Icon name="login" size={18} /></span>
      <div class="who static"><span class="name">Guest</span><span class="muted small">Watching the market</span></div>
    {/if}
    <button class="icon-btn" aria-label="Hide panel" aria-expanded={ex.ui.panel} onclick={() => ex.setPanel(false)}><Icon name="sidebar" size={20} weight={1.7} /></button>
    {#if ex.me}
      <div class="menu" role="menu" class:open={ex.ui.menu} aria-hidden={!ex.ui.menu}>
        <button role="menuitem" class="item" tabindex={ex.ui.menu ? 0 : -1} onclick={() => { ex.ui.menu = false; ex.ui.dialog = 'password'; }}><Icon name="lock" size={18} />Change password</button>
        <button role="menuitem" class="item" tabindex={ex.ui.menu ? 0 : -1} onclick={() => ex.logout()}><Icon name="logout" size={18} />Log out</button>
        <div class="sep"></div>
        <button role="menuitem" class="item" tabindex={ex.ui.menu ? 0 : -1} onclick={() => { ex.ui.menu = false; ex.ui.dialog = 'delete'; }}><Icon name="trash" size={18} />Close account</button>
      </div>
    {/if}
  </div>

  <div class="panes">
    <div class="pane home" class:away={second} aria-hidden={second} inert={second}>
      {#if ex.me}
        <div class="balance dark">
          <span class="muted small">Portfolio value · GOLD at {price(ex.lastPrice)}</span>
          <span class="value mono">{money(ex.portfolio)} <small>USD</small></span>
          <span class="pnl"><span class="mono strong chipup">{signedMoney(ex.profit)} USD</span><span class="muted">profit since start</span></span>
          <div class="split">
            <div><span class="muted small">USD free</span><span class="mono">{money(ex.me.usdAvailable)}</span><span class="muted small">in orders {money(ex.me.usdReserved)}</span></div>
            <div><span class="muted small">GOLD free</span><span class="mono">{qty(ex.me.goldAvailable)}</span><span class="muted small">in orders {qty(ex.me.goldReserved)}</span></div>
          </div>
          <button class="details" onclick={() => ex.openPanel('wallet')}>Portfolio details<Icon name="right" size={16} weight={2} /></button>
        </div>
      {:else}
        <div class="balance">
          <span class="strongline">Trade with fake money</span>
          <span class="muted small">Get 10&#8239;000 USD and 10 GOLD, place orders, chat and climb the leaderboard.</span>
          <div class="row2">
            <button class="btn btn-primary" onclick={() => (ex.ui.auth = 'register')}>Create account</button>
            <button class="btn" onclick={() => (ex.ui.auth = 'login')}>Sign in</button>
          </div>
        </div>
      {/if}

      <button class="item tall" onclick={() => ex.openPanel('board')}>
        <Icon name="board" size={20} weight={1.7} />
        <span class="grow"><span>Leaderboard</span><span class="muted small">{ex.board.entries.length} players ranked by value</span></span>
        <span class="mono strong">{ex.myRank ? `#${ex.myRank.rank} of ${ex.board.entries.length}` : '—'}</span>
      </button>

      {#if ex.me && (ex.progress.filled || ex.progress.dismissed) && ex.stepsDone < 4}
        <button class="item mid" aria-expanded={gsOpen} onclick={() => (gsOpen = !gsOpen)}>
          <span class="progress" style="background: conic-gradient(#0A0A0A 0 {ex.stepsDone * 25}%, transparent {ex.stepsDone * 25}% 100%)"></span>
          <span class="grow">Getting started</span><span class="muted small">{ex.stepsDone} of 4</span>
          <span class="chev" class:right={!gsOpen}><Icon name="chevron" size={16} weight={2} /></span>
        </button>
        {#if gsOpen}
          <div class="steps fade-in">
            {#each steps as s}
              <button class="item step" class:done={s.done} onclick={s.go}><span class="tick" class:on={s.done}></span>{s.label}</button>
            {/each}
          </div>
        {/if}
      {/if}

      <span class="label">Chat</span>
      <button class="item tall" onclick={() => ex.openChat(null)}>
        <Icon name="globe" size={20} weight={1.7} />
        <span class="grow clip"><span>Global chat</span><span class="muted small ellipsis">{ex.globalChat.at(-1) ? `${ex.globalChat.at(-1)!.from}: ${ex.globalChat.at(-1)!.text}` : 'Say hi to everyone on the exchange'}</span></span>
        {#if ex.unreadGlobal}<span class="badge">{ex.unreadGlobal}</span>{/if}
      </button>

      {#if ex.me}
        <div class="labelrow"><span class="label">Direct messages</span>
          <button class="circle" aria-label="New message" aria-expanded={composing} onclick={() => (composing = !composing)}><Icon name="plus" size={14} weight={2} /></button>
        </div>
        {#if composing}
          <form class="newdm fade-in" onsubmit={startDm}>
            <input class="input" placeholder="Player name" aria-label="Player name" bind:value={newTo} />
            <button class="btn btn-primary" type="submit">Open</button>
          </form>
        {/if}
        {#each ex.conversations as c (c.with)}
          <button class="item tall" onclick={() => ex.openChat(c.with)}>
            <span class="mini">{c.with.slice(0, 1).toUpperCase()}</span>
            <span class="grow clip"><span>{c.with}</span><span class="muted small ellipsis">{c.last.from === ex.me.userName ? 'You: ' : ''}{c.last.text}</span></span>
            {#if ex.unreadDirect[c.with]}<span class="badge strong">{ex.unreadDirect[c.with]}</span>{/if}
          </button>
        {:else}
          {#if !composing}<p class="empty">No messages yet. Pick a player below to start.</p>{/if}
        {/each}
      {/if}

      <span class="label">Players · {ex.presence.players} online</span>
      {#each players.slice(0, 12) as p (p.userName)}
        <button class="item tall" onclick={() => (ex.me ? ex.openChat(p.userName) : (ex.ui.auth = 'login'))} aria-label={`Message ${p.userName}`}>
          <span class="mini light">{p.userName.slice(0, 1).toUpperCase()}</span>
          <span class="grow"><span>{p.userName}</span><span class="muted small">#{p.rank} · {signedMoney(p.profit)} USD</span></span>
          <Icon name="chat" size={16} />
        </button>
      {:else}
        <p class="empty">{search ? 'No player with that name.' : 'No other players yet. Invite a friend.'}</p>
      {/each}

      <div class="invite">
        <span class="strongline">Invite a friend</span>
        <span class="muted small">Same start for both of you. See who ends higher.</span>
        <button class="btn" onclick={copyInvite}><Icon name="link" size={16} />Copy link</button>
      </div>

      <div class="grow-space"></div>
      <label class="search">
        <Icon name="search" size={18} color="#6B6B6B" />
        <input placeholder="Find a player" aria-label="Find a player" bind:value={search} />
      </label>
    </div>

    <div class="pane second" class:here={second} aria-hidden={!second} inert={!second}>
      <div class="bar">
        <button class="icon-btn" aria-label="Back" onclick={() => ex.openPanel('home')}><Icon name="back" size={20} weight={2} /></button>
        {#if ex.ui.view === 'wallet'}
          <div class="titles"><span class="title">Portfolio</span><span class="muted small">GOLD valued at the last price, {price(ex.lastPrice)}</span></div>
        {:else if ex.ui.view === 'board'}
          <div class="titles"><span class="title">Leaderboard</span><span class="muted small">Value of USD + GOLD at {price(ex.board.price)}</span></div>
        {:else}
          <div class="titles"><span class="title">{ex.ui.chatWith ?? 'Global chat'}</span><span class="muted small">{ex.ui.chatWith ? 'Direct message' : `Everyone on the exchange · ${ex.presence.players} online`}</span></div>
        {/if}
      </div>

      {#if ex.ui.view === 'wallet' && ex.me}
        {@const goldValue = ex.goldTotal * (ex.lastPrice ?? 0)}
        {@const usdShare = ex.portfolio > 0 ? (ex.usdTotal / ex.portfolio) * 100 : 0}
        <div class="wallet">
          <div class="hero">
            <span class="muted small">Total value</span>
            <span class="big mono">{money(ex.portfolio)} <small>USD</small></span>
            <span class="pnl"><span class="mono strong">{signedMoney(ex.profit)} USD ({ex.profitPct >= 0 ? '+' : '−'}{Math.abs(ex.profitPct).toFixed(2)}%)</span><span class="muted">since start</span></span>
            <span class="muted small">Start: 10&#8239;000 USD + 10 GOLD{ex.myRank ? ` · #${ex.myRank.rank} of ${ex.board.entries.length} on the leaderboard` : ''}</span>
          </div>

          <div class="alloc" aria-label="Split between USD and GOLD">
            <div class="meter"><span style="width: {usdShare}%"></span></div>
            <div class="legend"><span><i class="k usd"></i>USD {usdShare.toFixed(0)}%</span><span><i class="k gold"></i>GOLD {(100 - usdShare).toFixed(0)}%</span></div>
          </div>

          <div class="assets">
            <div class="asset">
              <div class="arow"><span class="strong">USD</span><span class="mono strong">{money(ex.usdTotal)}</span></div>
              <div class="arow muted small"><span>Free <span class="mono">{money(ex.me.usdAvailable)}</span></span><span>In orders <span class="mono">{money(ex.me.usdReserved)}</span></span></div>
            </div>
            <div class="asset">
              <div class="arow"><span class="strong">GOLD</span><span class="mono strong">{qty(ex.goldTotal)} <span class="muted small">≈ {money(goldValue)} USD</span></span></div>
              <div class="arow muted small"><span>Free <span class="mono">{qty(ex.me.goldAvailable)}</span></span><span>In orders <span class="mono">{qty(ex.me.goldReserved)}</span></span></div>
            </div>
          </div>

          <button class="item tall" onclick={() => (ex.ui.tab = 'orders')}>
            <Icon name="trade" size={20} weight={1.7} />
            <span class="grow"><span>Open orders</span><span class="muted small">Money in orders is reserved until they fill or you cancel</span></span>
            <span class="mono strong">{ex.myOrders.length}</span>
          </button>

          <span class="label">Your fills this session</span>
          {#each ex.fills.slice(0, 8) as f}
            <div class="fill"><span class="muted mono small">{clock(f.time)}</span><span>{f.side === 'Buy' ? 'Bought' : 'Sold'} GOLD</span><span class="mono">{f.price !== null ? `@ ${price(f.price)}` : ''}</span></div>
          {:else}
            <p class="empty">No fills yet. When one of your orders trades, it shows up here.</p>
          {/each}
        </div>
      {:else if ex.ui.view === 'board'}
        <ol class="board">
          {#each ex.board.entries as e (e.userName)}
            <li class:me={e.userName === ex.me?.userName}>
              <span class="mono rank">#{e.rank}</span>
              <span class="grow"><span>{e.userName}{e.userName === ex.me?.userName ? ' (you)' : ''}</span><span class="muted small mono">{money(e.value)} USD</span></span>
              <span class="mono">{signedMoney(e.profit)}</span>
            </li>
          {:else}
            <li class="empty">Nobody has traded yet.</li>
          {/each}
        </ol>
      {:else}
        <div class="log" role="log" aria-label="Messages" bind:this={log}>
          {#each messages as m (m.id)}
            {@const mine = m.from === ex.me?.userName}
            <div class="msg" class:mine>
              {#if !mine && ex.ui.chatWith === null}<span class="muted small">{m.from} · {clock(m.time)}</span>{/if}
              <div class="bubble">{m.text}</div>
            </div>
          {:else}
            <p class="empty">No messages yet.</p>
          {/each}
        </div>
        {#if ex.me}
          <form class="compose" onsubmit={send}>
            <input class="input round" placeholder="Message" aria-label="Message" maxlength="500" bind:value={draft} />
            <button class="send" type="submit" aria-label="Send"><Icon name="send" size={18} color="#FFFFFF" weight={2} /></button>
          </form>
        {:else}
          <button class="btn btn-primary" onclick={() => (ex.ui.auth = 'login')}>Sign in to chat</button>
        {/if}
      {/if}
    </div>
  </div>
</aside>

<style>
  .panel { height: 100%; display: flex; flex-direction: column; background: var(--paper-2); border: 1px solid var(--paper); border-radius: var(--r-24); box-shadow: var(--shadow); overflow: hidden; }
  .head { position: relative; z-index: 3; display: flex; align-items: center; gap: 12px; padding: 16px 12px 12px 16px; }
  .avatar { width: 44px; height: 44px; flex-shrink: 0; border-radius: 50%; background: var(--ink); color: var(--paper); display: flex; align-items: center; justify-content: center; font-weight: 600; box-shadow: 0 0 0 3px var(--paper); }
  .avatar.ghost { background: var(--paper); color: var(--ink); border: 1px solid var(--edge); }
  .who { flex: 1; min-width: 0; display: flex; flex-direction: column; align-items: flex-start; gap: 2px; border: 0; background: transparent; padding: 2px 4px; border-radius: var(--r-8); text-align: left; }
  .name { display: flex; align-items: center; gap: 4px; font-size: 16px; font-weight: 600; }
  .chev { display: inline-flex; transition: transform 0.3s var(--ease); }
  .chev.up { transform: rotate(180deg); }
  .chev.right { transform: rotate(-90deg); }
  .small { font-size: 12px; }
  .strong { font-weight: 600; }
  .menu { position: absolute; top: 70px; left: 12px; right: 12px; display: flex; flex-direction: column; padding: 6px; border-radius: var(--r-16); background: rgba(255, 255, 255, 0.88); backdrop-filter: blur(20px) saturate(1.4); box-shadow: 0 16px 40px rgba(0, 0, 0, 0.16), 0 0 0 1px rgba(0, 0, 0, 0.05); opacity: 0; transform: translateY(-8px) scale(0.97); transform-origin: 30% 0; visibility: hidden; transition: opacity 0.2s, transform 0.3s var(--ease), visibility 0s linear 0.3s; }
  .menu.open { opacity: 1; transform: none; visibility: visible; transition-delay: 0s; }
  .menu .item { height: 44px; font-size: 14px; font-weight: 500; }
  .sep { height: 1px; background: var(--fill); margin: 4px 8px; }
  .panes { position: relative; flex: 1; overflow: hidden; }
  .pane { position: absolute; inset: 0; padding: 4px 12px 12px; display: flex; flex-direction: column; gap: 6px; overflow-y: auto; transition: transform 0.45s var(--ease), opacity 0.45s; }
  .home.away { transform: translateX(-25%); opacity: 0.5; }
  .second { background: var(--paper-2); box-shadow: -1px 0 0 var(--soft); transform: translateX(100%); gap: 10px; }
  .second.here { transform: none; }
  .balance, .invite { background: var(--paper); border-radius: var(--r-16); box-shadow: var(--shadow); padding: 16px; display: flex; flex-direction: column; gap: 6px; }
  .invite { gap: 8px; margin-top: 6px; }
  .invite .btn { align-self: flex-start; }
  .value { font-size: 28px; font-weight: 500; letter-spacing: -0.02em; white-space: nowrap; }
  .value small { font-size: 14px; color: var(--mute); }
  .pnl { display: flex; gap: 6px; font-size: 14px; white-space: nowrap; }
  .split { display: grid; grid-template-columns: 1fr 1fr; gap: 10px; margin-top: 8px; padding-top: 12px; border-top: 1px solid var(--fill); }
  .split > div { display: flex; flex-direction: column; gap: 2px; font-size: 14px; }
  .details { display: flex; align-items: center; justify-content: space-between; margin-top: 6px; padding: 10px 0 0; border: 0; border-top: 1px solid var(--fill); background: transparent; font-size: 14px; font-weight: 600; color: inherit; }
  .balance.dark { background: var(--ink); color: var(--paper); box-shadow: 0 12px 28px rgba(0, 0, 0, 0.22); padding: 18px; }
  .balance.dark .muted { color: var(--edge); }
  .balance.dark .value { font-size: 34px; }
  .balance.dark .value small { color: var(--edge); }
  .balance.dark .split, .balance.dark .details { border-color: var(--ink-2); }
  .chipup { background: var(--paper); color: var(--ink); border-radius: 6px; padding: 0 6px; }
  .wallet { display: flex; flex-direction: column; gap: 10px; overflow-y: auto; }
  .hero { display: flex; flex-direction: column; gap: 6px; padding: 16px; border-radius: var(--r-16); background: var(--paper); box-shadow: var(--shadow); }
  .big { font-size: 32px; font-weight: 500; letter-spacing: -0.02em; white-space: nowrap; }
  .big small { font-size: 14px; color: var(--mute); }
  .alloc { display: flex; flex-direction: column; gap: 6px; padding: 0 4px; }
  .meter { height: 8px; border-radius: 4px; background: var(--soft); overflow: hidden; }
  .meter span { display: block; height: 100%; background: var(--ink); transition: width 0.45s var(--ease); }
  .legend { display: flex; justify-content: space-between; font-size: 12px; color: var(--mute); }
  .legend span { display: inline-flex; align-items: center; gap: 6px; }
  .k { width: 8px; height: 8px; border-radius: 2px; display: inline-block; }
  .k.usd { background: var(--ink); }
  .k.gold { background: var(--soft); border: 1px solid var(--edge); }
  .assets { display: flex; flex-direction: column; background: var(--paper); border-radius: var(--r-16); box-shadow: var(--shadow); }
  .asset { display: flex; flex-direction: column; gap: 4px; padding: 12px 16px; }
  .asset + .asset { border-top: 1px solid var(--fill); }
  .arow { display: flex; justify-content: space-between; gap: 8px; font-size: 15px; white-space: nowrap; }
  .arow.small { font-size: 12px; }
  .fill { display: flex; gap: 10px; align-items: baseline; padding: 6px 12px; font-size: 14px; }
  .fill .mono:last-child { margin-left: auto; }
  .strongline { font-size: 14px; font-weight: 600; }
  .row2 { display: flex; gap: 8px; margin-top: 6px; }
  .item.tall { height: 54px; font-size: 14px; font-weight: 500; }
  .item.mid { height: 44px; font-size: 14px; font-weight: 500; }
  .grow { flex: 1; min-width: 0; display: flex; flex-direction: column; gap: 1px; }
  .clip { overflow: hidden; }
  .ellipsis { white-space: nowrap; overflow: hidden; text-overflow: ellipsis; font-weight: 400; }
  .label { font-size: 12px; color: var(--mute); padding: 10px 12px 2px; }
  .labelrow { display: flex; align-items: center; justify-content: space-between; padding-right: 6px; }
  .circle { width: 32px; height: 32px; border-radius: 50%; border: 1px solid var(--edge); background: transparent; display: flex; align-items: center; justify-content: center; }
  .newdm { display: flex; gap: 8px; padding: 0 4px; }
  .mini { width: 32px; height: 32px; flex-shrink: 0; border-radius: 50%; background: var(--ink); color: var(--paper); display: flex; align-items: center; justify-content: center; font-size: 12px; font-weight: 600; }
  .mini.light { background: var(--soft); color: var(--ink); }
  .progress { width: 20px; height: 20px; border-radius: 50%; border: 1.5px solid var(--ink); }
  .steps { display: flex; flex-direction: column; padding: 0 8px 4px 20px; }
  .step { min-height: 36px; font-size: 14px; }
  .step.done { color: var(--mute); text-decoration: line-through; }
  .tick { width: 16px; height: 16px; flex-shrink: 0; border-radius: 50%; border: 1.5px solid var(--ink); }
  .tick.on { background: var(--ink); }
  .empty { margin: 4px 12px; font-size: 12px; color: var(--mute); }
  .grow-space { flex: 1; min-height: 12px; }
  .search { display: flex; align-items: center; gap: 10px; height: 44px; padding: 0 12px; border: 1px solid var(--edge); border-radius: var(--r-12); background: var(--paper); }
  .search:focus-within { box-shadow: 0 0 0 2px var(--paper), 0 0 0 4px var(--ink); }
  .search input { flex: 1; min-width: 0; border: 0; outline: none; background: transparent; font-size: 14px; }
  .bar { display: flex; align-items: center; gap: 8px; padding-bottom: 10px; border-bottom: 1px solid var(--fill); }
  .titles { display: flex; flex-direction: column; gap: 1px; min-width: 0; }
  .title { font-size: 16px; font-weight: 600; }
  .board { list-style: none; margin: 0; padding: 0; display: flex; flex-direction: column; gap: 4px; overflow-y: auto; }
  .board li { display: flex; align-items: center; gap: 12px; padding: 10px 12px; border-radius: var(--r-12); font-size: 14px; }
  .board li.me { background: var(--paper); box-shadow: var(--shadow); font-weight: 600; }
  .rank { width: 36px; font-weight: 600; }
  .log { flex: 1; display: flex; flex-direction: column; gap: 10px; overflow-y: auto; }
  .msg { display: flex; flex-direction: column; gap: 3px; align-items: flex-start; }
  .msg.mine { align-items: flex-end; }
  .bubble { max-width: 84%; padding: 9px 12px; font-size: 14px; line-height: 1.4; background: var(--paper); border: 1px solid var(--soft); border-radius: 16px 16px 16px 4px; overflow-wrap: anywhere; }
  .mine .bubble { background: var(--ink); color: var(--paper); border-color: var(--ink); border-radius: 16px 16px 4px 16px; }
  .compose { display: flex; gap: 8px; }
  .round { border-radius: 22px; padding: 0 16px; }
  .send { width: 44px; height: 44px; flex-shrink: 0; border-radius: 50%; border: 0; background: var(--ink); display: flex; align-items: center; justify-content: center; }
</style>
