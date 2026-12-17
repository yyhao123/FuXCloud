// SSG 预渲染：把六条路由渲染成静态 HTML 写入 dist/，每页注入
// title / description / OG / canonical。页面内链接均为相对路径，
// 换独立域名时只需改 SITE_ORIGIN 与部署、App 常量（视觉稿 §12.4）。
import { mkdir, readFile, writeFile } from 'node:fs/promises'
import path from 'node:path'
import { fileURLToPath } from 'node:url'

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..')
const SITE_ORIGIN = 'https://shiguang.20250128.top'

const PAGES = {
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

function escapeHtml(s) {
  return s.replaceAll('&', '&amp;').replaceAll('<', '&lt;').replaceAll('>', '&gt;').replaceAll('"', '&quot;')
}

function headFor(route, meta) {
  const url = SITE_ORIGIN + (route === '/' ? '/' : route)
  return [
    `<title>${escapeHtml(meta.title)}</title>`,
    `<meta name="description" content="${escapeHtml(meta.description)}" />`,
    `<link rel="canonical" href="${url}" />`,
    `<meta property="og:type" content="website" />`,
    `<meta property="og:site_name" content="时光 Shiguang" />`,
    `<meta property="og:title" content="${escapeHtml(meta.title)}" />`,
    `<meta property="og:description" content="${escapeHtml(meta.description)}" />`,
    `<meta property="og:url" content="${url}" />`,
    `<meta property="og:image" content="${SITE_ORIGIN}/og.png" />`,
    `<meta name="twitter:card" content="summary_large_image" />`,
    `<meta name="theme-color" content="#242729" />`,
  ].join('\n    ')
}

const template = await readFile(path.join(root, 'dist/index.html'), 'utf-8')
const { render } = await import(path.join(root, 'dist-server/entry-server.js'))

for (const [route, meta] of Object.entries(PAGES)) {
  const appHtml = await render(route)
  const html = template
    .replace('<!--app-head-->', headFor(route, meta))
    .replace('<!--app-html-->', appHtml)
  const outFile =
    route === '/'
      ? path.join(root, 'dist/index.html')
      : path.join(root, 'dist', route.slice(1), 'index.html')
  await mkdir(path.dirname(outFile), { recursive: true })
  await writeFile(outFile, html)
  console.log(`prerendered ${route} -> ${path.relative(root, outFile)}`)
}
