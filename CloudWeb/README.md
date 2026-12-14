# CloudWeb

CloudApi 的 Vue 3 前端（方案 D：前后端分离的第一步）。

这是第一个可运行的前端骨架，不是完整 ERP：先把前后端调通，
再按模块扩展产品、订单、库存等页面。每个新模块基本都是同样的模式：
路由 + 页面 + API 客户端 + 表格 / 表单。

## 技术栈

- Vue 3 + Vite + TypeScript
- Vue Router（首页 / 设备 / 系统信息三个路由）
- Element Plus（表格、卡片、按钮、标签等后台常用组件）
- 原生 `fetch` 调接口，不再额外引入 axios

以后状态变复杂时再加 Pinia；以后要做产品增删改表单时，
再在页面里加 Element Plus 的表单组件即可，不用换框架。

## 目录结构

```text
CloudWeb/
├── index.html
├── package.json
├── vite.config.ts             # 本地开发代理：/api、/health 转发到本地后端
├── tsconfig.json
├── .env.development           # 本地开发：VITE_API_BASE_URL 留空，走代理
├── .env.production            # 生产构建：VITE_API_BASE_URL 指向线上 API
├── .env.example
├── src/
│   ├── main.ts                # 注册路由和 Element Plus
│   ├── App.vue                # 公开页顶栏 + 路由出口（/admin 走自己的壳子）
│   ├── router/index.ts        # 公开路由 + 后台父子路由 + 后台登录守卫
│   ├── layouts/
│   │   ├── AdminLayout.vue    # 后台壳子：顶部蓝条 + 左边菜单 + 面包屑 + 内容区
│   │   └── adminMenu.ts       # 后台菜单配置
│   ├── api/
│   │   ├── client.ts          # fetch 封装，三个接口都在这里
│   │   ├── types.ts           # 和后端 JSON 对应的类型
│   │   ├── releases.ts        # 版本接口 + 管理员 token
│   │   └── customers.ts       # 客户管理接口（列表、新增、编辑、重置、禁用、导出）
│   ├── views/
│   │   ├── DashboardView.vue  # 首页：健康、系统、设备数量
│   │   ├── DevicesView.vue    # 设备列表：搜索、刷新、在线状态
│   │   ├── SystemView.vue     # 系统信息：详情 + 原始 JSON
│   │   ├── DownloadView.vue   # 公开下载页：最新版 + 手动下载
│   │   ├── AdminLoginView.vue # 后台登录（壳子外）
│   │   └── admin/
│   │       ├── AdminDashboardView.vue # 后台仪表盘
│   │       ├── ReleaseListView.vue    # 版本列表
│   │       ├── ReleaseUploadView.vue  # 上传新版本
│   │       └── CustomerListView.vue   # 客户信息维护
│   └── assets/main.css
└── README.md
```

## 前置条件

Mac 上需要 Node.js，建议用 LTS 版本：

- 有 Homebrew：`brew install node`
- 没有 Homebrew：去 nodejs.org 下载 LTS 安装包
- 验证：`node --version`、`npm --version`，Node 20 以上即可

## 本地运行

前端和后端要同时跑，两个终端窗口：

```bash
# 终端 1：后端（在 CloudApi 目录里）
dotnet run
# 默认监听 http://127.0.0.1:5080

# 终端 2：前端（在 CloudWeb 目录里）
npm install
npm run dev
# 默认打开 http://localhost:5173
```

本地开发时，前端调 `/api/devices`、`/health` 会被 Vite 代理到
`http://127.0.0.1:5080`，所以开发阶段不用给后端配 CORS 也能调通。
如果后端没跑，页面会显示请求失败的提示，先去确认后端窗口有没有报错。

## 构建和预览

```bash
npm run build
# 产物在 dist/，这就是要部署的静态文件

npm run preview
# 本地预览构建产物，默认 http://localhost:4173
```

构建脚本目前只跑 `vite build`，没有跑严格的 TypeScript 类型检查，
先保证能跑起来；以后想加类型检查时，再把构建改成 `vue-tsc` + `vite build`。

## 部署到 Cloudflare Pages（以后上线时用）

1. 把 CloudWeb 推到 Git 仓库，Cloudflare Pages 里新建项目并关联它。
2. 构建命令：`npm run build`，输出目录：`dist`。
3. 生产构建会用 `.env.production` 里的 `VITE_API_BASE_URL`，
   目前是 `https://20250128.top`。以后 API 换成 `api.20250128.top`
   这样的域名时，改这里，并同步改后端 `appsettings.json` 里的
   `Cors.AllowedOrigins`，否则浏览器会拦截跨域请求。
4. 前端上线域名建议用 `app.20250128.top`，在 Cloudflare 里给它加
   CNAME 到 Pages 项目即可；根域名目前留给 API，不要抢。

## 后端 CORS 说明

后端 CloudApi 里已经加了 CORS，允许的来源来自
`appsettings.json` 里的 `Cors.AllowedOrigins`，默认是本地开发地址。
上线前端域名后，必须把那个域名加进这个列表，再重启后端服务，
否则生产环境的前端会被浏览器拦截。写接口公开之前，一定要先加认证，
不要只靠 CORS 保护写接口。

## 后台布局（顶部蓝条 + 左边菜单 + 中间内容）

后台和公开页用两套壳子：公开页是浅色顶栏，后台是
`src/layouts/AdminLayout.vue`（顶部蓝条 + 左边菜单 + 中间内容区 +
面包屑）。登录页在壳子外面，是单独的全屏页。

- `/admin/login`：管理员登录，token 存在浏览器 localStorage
- `/admin`：后台壳子，默认跳到仪表盘
- `/admin/dashboard`：仪表盘（进后台的落地页）：最新发布版本、
  已发布 / 草稿数量、后端状态、系统信息、快捷入口、最近版本
- `/admin/releases`：版本列表：发布 / 下线、删除、复制下载链接
- `/admin/releases/upload`：上传新版本（带上传进度），成功后回列表
- `/admin/customers`：客户信息维护：查询（用户名、公司名称、国家）、
  新增、编辑、重置密码、禁用 / 启用、导出 CSV、分页。管的是
  Avalonia 客户端的注册账号，不是网站登录账号
- `/admin/system`：系统信息（复用公开的系统页）
- `/download`：公开下载页，查最新版、看更新说明和 SHA256、手动下载安装包

菜单在 `src/layouts/adminMenu.ts` 里配置，以后加一个模块，
只要在菜单、路由、页面三处各加一行，布局不用改。
第一阶段先不做多标签页，只用面包屑 + 单页；以后想要截图里那种
标签页栏时，再加已访问页面的状态和 `el-tabs`。

## 版本管理页（第一阶段：Windows 手动下载）

第一阶段只支持 `windows-x64`，文件只支持 `.exe`、`.msi`、`.zip`，
应用名默认是 `AvaloniaApp`，必须和 Avalonia 客户端检查更新时用的
应用名一致。本地开发默认账号是 `admin` / `admin123`，
生产环境必须先在后端服务器上配好管理员密码哈希，否则登录返回 503，
具体步骤见 CloudApi README 的“版本发布”一节。

## 下一步扩展方向

1. 后端产品模块 + SQLite：`GET /api/products` 先只读，再做增删改
2. 前端产品页面：复制 DevicesView 的模式，改成产品表格 + 搜索 + 分页
3. 再按模块复制：订单、库存、客户等
4. 版本发布扩展：macOS / Linux / 手机端平台、强制更新拦截、下载统计
