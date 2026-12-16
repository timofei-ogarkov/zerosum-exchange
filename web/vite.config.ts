import { sveltekit } from '@sveltejs/kit/vite';
import { defineConfig } from 'vite';

const api = process.env.ZEROSUM_API ?? 'http://localhost:5068';

export default defineConfig({
  plugins: [sveltekit()],
  server: {
    port: 5173,
    // In development the site runs on Vite and every API call goes through this proxy,
    // so the browser sees one origin and sends the login cookie.
    proxy: {
      '^/(auth|book|candles|orders|me|trades|ledger|leaderboard|presence|chat)(?:[/?]|$)': { target: api, changeOrigin: false },
      '/hubs': { target: api, ws: true, changeOrigin: false }
    }
  }
});
