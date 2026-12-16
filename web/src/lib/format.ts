const THIN = ' ';

function group(text: string): string {
  const [whole, fraction] = text.split('.');
  const grouped = whole.replace(/\B(?=(\d{3})+(?!\d))/g, THIN);
  return fraction === undefined ? grouped : `${grouped}.${fraction}`;
}

/** USD amounts and prices: always two decimals, thin-space thousands. */
export function money(value: number | null | undefined): string {
  if (value === null || value === undefined || Number.isNaN(value)) return '—';
  const sign = value < 0 ? '−' : '';
  return sign + group(Math.abs(value).toFixed(2));
}

export function signedMoney(value: number): string {
  if (Math.abs(value) < 0.005) return '±0.00';
  return (value > 0 ? '+' : '−') + group(Math.abs(value).toFixed(2));
}

/** GOLD quantities. Pro shows all four decimals, Simple drops trailing zeros (never rounds). */
export function qty(value: number | null | undefined, pro = false): string {
  if (value === null || value === undefined || Number.isNaN(value)) return '—';
  const fixed = value.toFixed(4);
  return group(pro ? fixed : String(Number(fixed)));
}

export function price(value: number | null | undefined): string {
  return value === null || value === undefined ? '—' : value.toFixed(2);
}

export function clock(iso: string | Date): string {
  const date = typeof iso === 'string' ? new Date(iso) : iso;
  return date.toLocaleTimeString([], { hour: '2-digit', minute: '2-digit', second: '2-digit', hour12: false });
}

export function roundTo(value: number, step: number): number {
  return Math.round(value / step) * step;
}

export function floorTo(value: number, decimals: number): number {
  const factor = 10 ** decimals;
  return Math.floor(value * factor + 1e-9) / factor;
}
