import { defineConfig } from 'vite'
import vue from '@vitejs/plugin-vue'

// 本地开发时，前端跑在 http://localhost:5173，
// /api 和 /health 通过下面这个代理转发到本地后端 http://127.0.0.1:5080，
// 这样开发阶段就不用给后端配 CORS。
// 生产部署时，前端用 .env.production 里的 VITE_API_BASE_URL 直接调线上 API，
// 那时后端 appsettings 里的 Cors.AllowedOrigins 必须包含前端的上线域名。
export default defineConfig({
  plugins: [vue()],
  server: {
    port: 5173,
    proxy: {
      '/api': {
        target: 'http://127.0.0.1:5080',
        changeOrigin: true,
      },
      '/health': {
        target: 'http://127.0.0.1:5080',
        changeOrigin: true,
      },
    },
  },
})
