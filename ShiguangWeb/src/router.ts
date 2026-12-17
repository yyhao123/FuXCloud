import { createMemoryHistory, createRouter, createWebHistory } from 'vue-router'
import HomeView from './views/HomeView.vue'
import DownloadView from './views/DownloadView.vue'
import ChangelogView from './views/ChangelogView.vue'
import FaqView from './views/FaqView.vue'
import PrivacyView from './views/PrivacyView.vue'
import AboutView from './views/AboutView.vue'

export interface PageMeta {
  title: string
  description: string
}

// 每页 SEO（预渲染时写入 head）。口径与正文一致，不夸大。
export const PAGE_META: Record<string, PageMeta> = {
  '/': {
    title: '时光 Shiguang — 本地优先的加密日记与个人工具集',
    description:
      '时光从加密日记开始，装下了密码保险库、SSH 终端与本地小说阅读。没有账号，没有云端，日记、口令与书只存在你的设备上。Android 与 Windows，下载即用。',
  },
  '/download': {
    title: '下载时光 — Android / Windows',
    description: '无需注册，下载即用。时光 Android APK 与 Windows 版官方下载，附版本号与 SHA-256 校验和。',
  },
  '/changelog': {
    title: '更新日志 — 时光 Shiguang',
    description: '时光每次更新改了什么，这里如实记。',
  },
  '/faq': {
    title: '常见问题 — 时光 Shiguang',
    description: '口令忘记怎么办、数据存在哪、WebDAV 同步状态——如实回答。',
  },
  '/privacy': {
    title: '隐私说明 — 时光 Shiguang',
    description: '加密的范围与边界、数据去向、网站收集什么：一页说清。',
  },
  '/about': {
    title: '关于 — 时光 Shiguang',
    description: '时光是什么：本地优先的个人工具集，从加密日记开始。以及如何联系我们。',
  },
}

export function createAppRouter(ssr = false) {
  return createRouter({
    history: ssr ? createMemoryHistory() : createWebHistory(),
    routes: [
      { path: '/', component: HomeView },
      { path: '/download', component: DownloadView },
      { path: '/changelog', component: ChangelogView },
      { path: '/faq', component: FaqView },
      { path: '/privacy', component: PrivacyView },
      { path: '/about', component: AboutView },
      { path: '/:pathMatch(.*)*', redirect: '/' },
    ],
    scrollBehavior(to) {
      if (to.hash) return { el: to.hash, top: 80 }
      return { top: 0 }
    },
  })
}
