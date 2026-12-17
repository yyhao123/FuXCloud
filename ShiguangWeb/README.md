# ShiguangWeb — 时光宣传网站（公开站）

Vue 3 + Vite，SSG 预渲染六页：`/`、`/download`、`/changelog`、`/faq`、`/privacy`、`/about`。
视觉按沈清和视觉稿（暗 + 琥珀，Element Plus 不进公开站）；文案单点源在 `src/content.ts`。

## 开发与构建

```bash
npm install
npm run dev     # http://localhost:5174，/api 代理到本地 CloudApi 5080
npm run build   # vue-tsc 类型检查 + vite 构建 + 六页预渲染，产物 dist/
```

- 生产 API 地址在 `.env.production`（`https://20250128.top`），后端 CORS 需含本站域名。
- 下载/更新日志数据运行时取 `GET /api/releases?app=shiguang`；无数据或接口失败时
  页面如实呈现空/失败状态，不写死版本号。
- 真机截图到位后：放 `public/shots/shot-{场景}-{平台}.webp`，替换
  `src/views/HomeView.vue` 的占位手机框与功能行（规格见视觉稿 §10）。

部署清单见仓库根 `deploy/SHIGUANG-WEBSITE.md`。
