import * as signalR from '@microsoft/signalr';
import { api, ApiError } from './api';
import type { Balance, Book, Candle, ChatMessage, LedgerCheck, Leaderboard, Me, OrderView, Presence, Side, OrderType, Trade } from './api';
import { load, save } from './store';
import { money, qty, price as fmtPrice } from './format';

export type Connection = 'connecting' | 'live' | 'reconnecting' | 'offline';
export type PanelView = 'home' | 'chat' | 'board' | 'wallet';
export interface Toast { id: number; key?: string; title: string; body?: string; action?: { label: string; run: () => void }; hollow?: boolean }
export interface Note { id: number; text: string; time: Date }
export interface LiveTrade extends Trade { id: number; live: boolean }

export const START_USD = 10_000;
export const START_GOLD = 10;
export const TICK = 0.01;
export const STEP = 0.0001;

let nextId = 1;

class Exchange {
  // server state
  me = $state<Me | null>(null);
  ready = $state(false);
  book = $state<Book>({ bids: [], asks: [] });
  trades = $state<LiveTrade[]>([]);
  candles = $state<Candle[]>([]);
  myOrders = $state<OrderView[]>([]);
  ledger = $state<LedgerCheck | null>(null);
  ledgerBeat = $state(0);
  presence = $state<Presence>({ players: 0, watching: 0 });
  board = $state<Leaderboard>({ price: null, entries: [] });
  globalChat = $state<ChatMessage[]>([]);
  directs = $state<ChatMessage[]>([]);
  connection = $state<Connection>('connecting');
  fills = $state<{ time: Date; side: Side; price: number | null }[]>([]);

  // client state
  toasts = $state<Toast[]>([]);
  notes = $state<Note[]>([]);
  unreadNotes = $state(0);
  unreadGlobal = $state(0);
  unreadDirect = $state<Record<string, number>>({});
  mode = $state<'simple' | 'pro'>(load('zs-mode', 'simple'));
  progress = $state({ placed: false, filled: false, chatted: false, dismissed: false });
  form = $state({ side: 'Buy' as Side, type: 'Limit' as OrderType, price: '', amount: '1', pulse: 0, busy: false });
  ui = $state({
    panel: load('zs-panel', true) && (typeof window === 'undefined' || window.innerWidth > 760),
    view: 'home' as PanelView,
    chatWith: null as string | null,
    menu: false,
    auth: null as null | 'login' | 'register',
    dialog: null as null | 'password' | 'delete' | 'how',
    tab: 'trades' as 'trades' | 'orders',
    bell: false
  });

  // derived
  lastPrice = $derived(this.trades[0]?.price ?? this.candles.at(-1)?.close ?? null);
  bestBid = $derived(this.book.bids[0]?.price ?? null);
  bestAsk = $derived(this.book.asks[0]?.price ?? null);
  spread = $derived(this.bestBid !== null && this.bestAsk !== null ? this.bestAsk - this.bestBid : null);
  hour = $derived.by(() => {
    const last = this.candles.slice(-60);
    if (last.length === 0) return null;
    return {
      open: last[0].open,
      high: Math.max(...last.map((c) => c.high)),
      low: Math.min(...last.map((c) => c.low)),
      volume: last.reduce((sum, c) => sum + c.volume, 0)
    };
  });
  change = $derived(this.hour && this.lastPrice !== null ? this.lastPrice - this.hour.open : null);
  usdTotal = $derived(this.me ? this.me.usdAvailable + this.me.usdReserved : 0);
  goldTotal = $derived(this.me ? this.me.goldAvailable + this.me.goldReserved : 0);
  portfolio = $derived(this.me ? this.usdTotal + this.goldTotal * (this.lastPrice ?? 0) : 0);
  profit = $derived(this.me ? this.portfolio - (START_USD + START_GOLD * (this.lastPrice ?? 0)) : 0);
  profitPct = $derived(this.me && this.lastPrice ? (this.profit / (START_USD + START_GOLD * this.lastPrice)) * 100 : 0);
  myRank = $derived(this.me ? (this.board.entries.find((e) => e.userName === this.me!.userName) ?? null) : null);
  stepsDone = $derived(
    [this.progress.placed, this.progress.filled, this.progress.chatted, !!this.myRank && this.myRank.rank <= 3].filter(Boolean).length
  );
  conversations = $derived.by(() => {
    if (!this.me) return [] as { with: string; last: ChatMessage }[];
    const name = this.me.userName;
    const map = new Map<string, ChatMessage>();
    for (const m of this.directs) map.set(m.from === name ? m.to! : m.from, m);
    return [...map.entries()].map(([w, last]) => ({ with: w, last })).sort((a, b) => b.last.id - a.last.id);
  });

  private hub: signalR.HubConnection | null = null;
  private ledgerTimer: ReturnType<typeof setTimeout> | null = null;
  private boardTimer: ReturnType<typeof setTimeout> | null = null;

  async init() {
    this.form.price = '';
    await Promise.all([this.loadPublic(), this.loadMe()]);
    if (this.form.price === '' && this.lastPrice !== null) this.form.price = this.lastPrice.toFixed(2);
    this.ready = true;
    await this.startHub();
    setInterval(() => this.refreshBoard(), 30_000);
  }

  private async loadPublic() {
    const [book, trades, candles, ledger, board, presence, chat] = await Promise.allSettled([
      api.book(), api.trades(60), api.candles(1440), api.ledgerCheck(), api.leaderboard(), api.presence(), api.globalChat()
    ]);
    if (book.status === 'fulfilled') this.book = book.value;
    if (trades.status === 'fulfilled') this.trades = trades.value.map((t) => ({ ...t, id: nextId++, live: false }));
    if (candles.status === 'fulfilled') this.candles = candles.value;
    if (ledger.status === 'fulfilled') this.ledger = ledger.value;
    if (board.status === 'fulfilled') this.board = board.value;
    if (presence.status === 'fulfilled') this.presence = presence.value;
    if (chat.status === 'fulfilled') this.globalChat = chat.value;
    if (book.status === 'rejected') this.connection = 'offline';
  }

  private async loadMe() {
    try {
      this.me = await api.me();
    } catch {
      this.me = null;
    }
    if (this.me) {
      this.progress = load(`zs-progress-${this.me.userName}`, { placed: false, filled: false, chatted: false, dismissed: false });
      const [orders, directs] = await Promise.allSettled([api.myOrders(), api.directChat()]);
      this.myOrders = orders.status === 'fulfilled' ? orders.value : [];
      this.directs = directs.status === 'fulfilled' ? directs.value : [];
      if (this.myOrders.length > 0) this.mark('placed');
    } else {
      this.myOrders = [];
      this.directs = [];
    }
  }

  mark(step: 'placed' | 'filled' | 'chatted' | 'dismissed') {
    if (!this.me || this.progress[step]) return;
    this.progress[step] = true;
    save(`zs-progress-${this.me.userName}`, this.progress);
  }

  // ---------- live updates ----------
  private async startHub() {
    const hub = new signalR.HubConnectionBuilder()
      .withUrl('/hubs/market')
      .withAutomaticReconnect([0, 1000, 3000, 5000, 10000, 10000, 30000])
      .configureLogging(signalR.LogLevel.Warning)
      .build();
    hub.on('BookUpdated', (book: Book) => (this.book = book));
    hub.on('TradeExecuted', (trade: Trade) => this.onTrade(trade));
    hub.on('BalanceChanged', (balance: Balance) => {
      if (this.me) this.me = { ...this.me, ...balance };
    });
    hub.on('OrderChanged', (order: OrderView) => this.onOrder(order));
    hub.on('PresenceChanged', (presence: Presence) => (this.presence = presence));
    hub.on('ChatMessage', (message: ChatMessage) => {
      this.globalChat = [...this.globalChat, message].slice(-100);
      const watching = this.ui.panel && this.ui.view === 'chat' && this.ui.chatWith === null;
      if (!watching && message.from !== this.me?.userName) this.unreadGlobal++;
    });
    hub.on('DirectMessage', (message: ChatMessage) => {
      if (this.directs.some((m) => m.id === message.id)) return;
      this.directs = [...this.directs, message];
      const other = message.from;
      const watching = this.ui.panel && this.ui.view === 'chat' && this.ui.chatWith === other;
      if (message.from !== this.me?.userName && !watching) {
        this.unreadDirect = { ...this.unreadDirect, [other]: (this.unreadDirect[other] ?? 0) + 1 };
        this.toast({ key: `dm-${other}`, title: `Message from ${other}`, body: message.text, action: { label: 'Open', run: () => this.openChat(other) } });
      }
    });
    hub.onreconnecting(() => (this.connection = 'reconnecting'));
    hub.onreconnected(async () => {
      this.connection = 'live';
      await Promise.all([this.loadPublic(), this.loadMe()]);
    });
    hub.onclose(() => {
      this.connection = 'offline';
      if (this.hub === hub) setTimeout(() => this.connectHub(hub), 5000);
    });
    this.hub = hub;
    await this.connectHub(hub);
  }

  private async connectHub(hub: signalR.HubConnection) {
    if (this.hub !== hub || hub.state !== signalR.HubConnectionState.Disconnected) return;
    this.connection = this.connection === 'offline' ? 'reconnecting' : 'connecting';
    try {
      await hub.start();
      this.connection = 'live';
    } catch {
      this.connection = 'offline';
      setTimeout(() => this.connectHub(hub), 5000);
    }
  }

  /** The hub knows who you are from the cookie at connect time, so reconnect after sign in or out. */
  private async restartHub() {
    const old = this.hub;
    this.hub = null;
    if (old) await old.stop().catch(() => {});
    await this.startHub();
  }

  private onTrade(trade: Trade) {
    this.trades = [{ ...trade, id: nextId++, live: true }, ...this.trades].slice(0, 100);
    const time = new Date(trade.time).getTime();
    const minute = new Date(time - (time % 60_000)).toISOString();
    const last = this.candles.at(-1);
    if (last && new Date(last.minute).getTime() === new Date(minute).getTime()) {
      this.candles[this.candles.length - 1] = {
        ...last,
        high: Math.max(last.high, trade.price),
        low: Math.min(last.low, trade.price),
        close: trade.price,
        volume: last.volume + trade.quantity
      };
    } else {
      this.candles = [...this.candles, { minute, open: trade.price, high: trade.price, low: trade.price, close: trade.price, volume: trade.quantity }];
    }
    this.scheduleLedgerCheck();
    this.scheduleBoard();
  }

  private onOrder(order: OrderView) {
    const before = this.myOrders.find((o) => o.orderId === order.orderId);
    const filledNow = before ? before.remaining - order.remaining : order.quantity - order.remaining;
    if (order.status === 'Open') {
      this.myOrders = before ? this.myOrders.map((o) => (o.orderId === order.orderId ? order : o)) : [...this.myOrders, order];
    } else {
      this.myOrders = this.myOrders.filter((o) => o.orderId !== order.orderId);
    }
    if (filledNow > 0 && order.status !== 'Cancelled') {
      this.mark('filled');
      this.fills = [...this.fills, { time: new Date(), side: order.side, price: order.price }].slice(-50);
      const verb = order.side === 'Buy' ? 'bought' : 'sold';
      const title = order.status === 'Filled' ? `Order #${order.orderId} filled` : `Order #${order.orderId} partly filled`;
      const body = `You ${verb} ${qty(filledNow)} GOLD${order.price !== null ? ` at up to ${fmtPrice(order.price)}` : ''}`;
      this.toast({ key: `order-${order.orderId}`, title, body, hollow: order.side === 'Sell', action: { label: 'View', run: () => (this.ui.tab = 'orders') } });
      this.note(`${title}. ${body}.`);
    } else if (order.status === 'Cancelled') {
      this.note(`Order #${order.orderId} cancelled. ${qty(order.remaining)} GOLD returned to your reserve.`);
    }
  }

  private scheduleLedgerCheck() {
    if (this.ledgerTimer) return;
    this.ledgerTimer = setTimeout(async () => {
      this.ledgerTimer = null;
      try {
        this.ledger = await api.ledgerCheck();
        this.ledgerBeat++;
      } catch {
        /* the footer shows the connection state */
      }
    }, 1500);
  }

  private scheduleBoard() {
    if (this.boardTimer) return;
    this.boardTimer = setTimeout(() => {
      this.boardTimer = null;
      this.refreshBoard();
    }, 4000);
  }

  async refreshBoard() {
    try {
      this.board = await api.leaderboard();
    } catch {
      /* keep the last board */
    }
  }

  // ---------- notifications ----------
  toast(t: Omit<Toast, 'id'>) {
    const id = nextId++;
    const kept = this.toasts.filter((x) => !t.key || x.key !== t.key);
    this.toasts = [...kept, { ...t, id }].slice(-3);
  }

  dismiss(id: number) {
    this.toasts = this.toasts.filter((t) => t.id !== id);
  }

  note(text: string) {
    this.notes = [{ id: nextId++, text, time: new Date() }, ...this.notes].slice(0, 30);
    this.unreadNotes++;
  }

  error(err: unknown) {
    const message = err instanceof ApiError ? err.message : 'Something went wrong';
    this.toast({ key: 'error', title: message });
  }

  // ---------- account ----------
  async register(userName: string, email: string, password: string) {
    await api.register(userName, email, password);
    await this.afterAuth();
    this.toast({ title: `Welcome, ${userName}`, body: `You start with ${money(START_USD)} USD and ${START_GOLD} GOLD. No real money.` });
  }

  async login(userName: string, password: string) {
    await api.login(userName, password);
    await this.afterAuth();
  }

  private async afterAuth() {
    this.ui.auth = null;
    await this.loadMe();
    await this.refreshBoard();
    await this.restartHub();
  }

  async logout() {
    await api.logout().catch(() => {});
    this.me = null;
    this.myOrders = [];
    this.directs = [];
    this.ui.menu = false;
    this.ui.chatWith = null;
    this.ui.view = 'home';
    await this.restartHub();
  }

  async changePassword(oldPassword: string, newPassword: string) {
    await api.changePassword(oldPassword, newPassword);
    this.ui.dialog = null;
    this.toast({ title: 'Password changed' });
  }

  async deleteAccount() {
    await api.deleteAccount();
    this.ui.dialog = null;
    this.me = null;
    this.myOrders = [];
    this.directs = [];
    await this.restartHub();
    this.toast({ title: 'Account closed', body: 'Your open orders were cancelled. Your trade history stays in the ledger.' });
  }

  // ---------- trading ----------
  async placeOrder() {
    if (!this.me) {
      this.ui.auth = 'register';
      return;
    }
    const f = this.form;
    const amount = Number(f.amount);
    const limit = f.type === 'Limit' ? Number(f.price) : null;
    if (!(amount > 0)) return this.toast({ key: 'error', title: 'Enter an amount above 0' });
    if (Math.abs(Math.round(amount / STEP) * STEP - amount) > 1e-9) return this.toast({ key: 'error', title: 'Amount must be a multiple of 0.0001' });
    if (f.type === 'Limit' && !(limit! > 0)) return this.toast({ key: 'error', title: 'Enter a price above 0' });
    if (f.type === 'Market' && f.side === 'Buy') return this.toast({ key: 'error', title: 'Market buys are not available yet' });
    f.busy = true;
    try {
      const priceToSend = limit === null ? null : Math.round(limit * 100) / 100;
      const result = await api.placeOrder(f.side, f.type, priceToSend, Math.round(amount * 10_000) / 10_000);
      this.mark('placed');
      const traded = result.trades.reduce((sum, t) => sum + t.quantity, 0);
      if (traded === 0) {
        const reserved = f.side === 'Buy' ? `${money(priceToSend! * amount)} USD` : `${qty(amount)} GOLD`;
        this.toast({ key: `order-${result.orderId}`, title: `Order #${result.orderId} placed`, body: `${reserved} reserved until it fills`, hollow: f.side === 'Sell', action: { label: 'View', run: () => (this.ui.tab = 'orders') } });
      }
    } catch (err) {
      this.error(err);
    } finally {
      f.busy = false;
    }
  }

  async cancel(id: number) {
    try {
      await api.cancelOrder(id);
    } catch (err) {
      this.error(err);
    }
  }

  async cancelAll() {
    for (const order of [...this.myOrders]) await this.cancel(order.orderId);
  }

  pick(side: Side, p: number) {
    this.form.side = side;
    this.form.type = 'Limit';
    this.form.price = p.toFixed(2);
  }

  setMode(mode: 'simple' | 'pro') {
    this.mode = mode;
    save('zs-mode', mode);
  }

  // ---------- chat ----------
  async sendGlobal(text: string) {
    if (!this.hub) return;
    try {
      await this.hub.invoke('SendGlobal', text);
      this.mark('chatted');
    } catch (err) {
      this.toast({ key: 'error', title: cleanHubError(err) });
    }
  }

  async sendDirect(to: string, text: string) {
    if (!this.hub) return;
    try {
      const message = (await this.hub.invoke('SendDirect', to, text)) as ChatMessage;
      if (!this.directs.some((m) => m.id === message.id)) this.directs = [...this.directs, message];
    } catch (err) {
      this.toast({ key: 'error', title: cleanHubError(err) });
    }
  }

  // ---------- panel ----------
  setPanel(open: boolean) {
    this.ui.panel = open;
    this.ui.menu = false;
    save('zs-panel', open);
  }

  openPanel(view: PanelView) {
    this.ui.view = view;
    this.ui.menu = false;
    if (view !== 'chat') this.ui.chatWith = null;
    if (!this.ui.panel) this.setPanel(true);
  }

  openChat(withUser: string | null) {
    this.ui.chatWith = withUser;
    this.openPanel('chat');
    if (withUser === null) this.unreadGlobal = 0;
    else this.unreadDirect = { ...this.unreadDirect, [withUser]: 0 };
  }
}

function cleanHubError(err: unknown): string {
  const text = err instanceof Error ? err.message : String(err);
  const marker = 'HubException: ';
  const at = text.lastIndexOf(marker);
  return at >= 0 ? text.slice(at + marker.length) : 'Could not send the message';
}

export const ex = new Exchange();
