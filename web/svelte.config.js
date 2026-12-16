import adapter from '@sveltejs/adapter-static';
import { vitePreprocess } from '@sveltejs/vite-plugin-svelte';

/** @type {import('@sveltejs/kit').Config} */
const config = {
  preprocess: vitePreprocess(),
  kit: {
    // The ASP.NET Core API serves the built site from its wwwroot folder,
    // so the site and the API share one origin and the login cookie just works.
    adapter: adapter({
      pages: '../src/ZeroSum.Api/wwwroot',
      assets: '../src/ZeroSum.Api/wwwroot',
      fallback: 'index.html',
      strict: true
    })
  }
};

export default config;
