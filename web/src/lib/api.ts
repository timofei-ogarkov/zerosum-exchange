// Thin wrappers around the ZeroSum HTTP API. Every call is same-origin, so the
// login cookie travels with it (Vite proxies in dev, ASP.NET serves the site in prod).

export type Side = 'Buy' | 'Sell';
export type OrderType = 'Limit' | 'Market';
export type OrderStatus = 'Open' | 'Filled' | 'Cancelled';

export interface Level { price: number; quantity: number }
export interface Book { bids: Level[]; asks: Level[] }
export interface Candle { minute: string; open: number; high: number; low: number; close: number; volume: number }
export interface Trade { price: number; quantity: number; side: Side; time: string }
export interface OrderView {
  orderId: number; side: Side; type: OrderType; price: number | null;
  quantity: number; remaining: number; status: OrderStatus; createdAt: string;
}
export interface Balance { usdAvailable: number; usdReserved: number; goldAvailable: number; goldReserved: number }
export interface Me extends Balance { userName: string }
export interface LedgerCheck { usd: number; gold: number; balanced: boolean; checkedAt: string }
export interface BoardEntry { rank: number; userName: string; value: number; profit: number }
export interface Leaderboard { price: number | null; entries: BoardEntry[] }
export interface Presence { players: number; watching: number }
export interface ChatMessage { id: number; from: string; to: string | null; text: string; time: string }
export interface PlaceResult { orderId: number; trades: { buyOrderId: number; sellOrderId: number; price: number; quantity: number }[] }

export class ApiError extends Error {
  constructor(public status: number, message: string) {
    super(message);
  }
}

async function request<T>(method: string, path: string, body?: unknown): Promise<T> {
  let response: Response;
  try {
    response = await fetch(path, {
      method,
      credentials: 'same-origin',
      headers: body === undefined ? undefined : { 'Content-Type': 'application/json' },
      body: body === undefined ? undefined : JSON.stringify(body)
    });
  } catch {
    throw new ApiError(0, 'The exchange is not reachable. Is the API running?');
  }
  if (!response.ok) {
    let message = response.status === 401 ? 'Please sign in' : response.status === 403 ? 'Not allowed' : `Request failed (${response.status})`;
    try {
      const data = await response.json();
      if (data && typeof data.error === 'string') message = data.error;
    } catch {
      /* no body */
    }
    throw new ApiError(response.status, message);
  }
  const text = await response.text();
  return (text ? JSON.parse(text) : undefined) as T;
}

export const api = {
  register: (userName: string, email: string, password: string) => request<{ userName: string }>('POST', '/auth/register', { userName, email, password }),
  login: (userName: string, password: string) => request<void>('POST', '/auth/login', { userName, password }),
  logout: () => request<void>('POST', '/auth/logout'),
  me: () => request<Me>('GET', '/me'),
  changePassword: (oldPassword: string, newPassword: string) => request<void>('POST', '/me/password', { oldPassword, newPassword }),
  deleteAccount: () => request<void>('DELETE', '/me'),
  book: () => request<Book>('GET', '/book'),
  candles: (minutes: number) => request<Candle[]>('GET', `/candles?minutes=${minutes}`),
  trades: (limit = 50) => request<Trade[]>('GET', `/trades?limit=${limit}`),
  myOrders: () => request<OrderView[]>('GET', '/orders/mine'),
  placeOrder: (side: Side, type: OrderType, price: number | null, quantity: number) =>
    request<PlaceResult>('POST', '/orders', { side, type, price, quantity }),
  cancelOrder: (id: number) => request<void>('DELETE', `/orders/${id}`),
  ledgerCheck: () => request<LedgerCheck>('GET', '/ledger/check'),
  leaderboard: () => request<Leaderboard>('GET', '/leaderboard'),
  presence: () => request<Presence>('GET', '/presence'),
  globalChat: () => request<ChatMessage[]>('GET', '/chat/global'),
  directChat: () => request<ChatMessage[]>('GET', '/chat/direct')
};
