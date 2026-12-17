import { defineConfig } from 'vite'
import vue from '@vitejs/plugin-vue'

// 时光公开站：SSG 预渲染六页（scripts/prerender.mjs），部署到 Cloudflare Pages
// 新项目，域名 shiguang.20250128.top。下载/日志数据运行时调 CloudApi
// （生产 VITE_API_BASE_URL=https://20250128.top，见 .env.production；
// 本地开发留空走下面的代理到本地后端 5080）。
export default defineConfig({
  plugins: [vue()],
  server: {
    port: 5174,
    proxy: {
      '/api': { target: 'http://127.0.0.1:5080', changeOrigin: true },
    },
  },
})
