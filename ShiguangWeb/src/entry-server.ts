import { createSSRApp } from 'vue'
import { renderToString } from 'vue/server-renderer'
import App from './App.vue'
import { createAppRouter } from './router'

// SSG 预渲染入口：scripts/prerender.mjs 对六条路由逐一调用。
export async function render(url: string): Promise<string> {
  const app = createSSRApp(App)
  const router = createAppRouter(true)
  app.use(router)
  await router.push(url)
  await router.isReady()
  return renderToString(app)
}
