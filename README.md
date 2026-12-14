# SparkCloud

个人项目的前后端代码仓库：后端 `CloudApi` + 前端 `CloudWeb`，用 GitHub 做版本管理。

- **CloudApi**：.NET 10 / ASP.NET Core Minimal API。轻量后端，跑在 AWS Lightsail
  （512MB）上，Caddy 反向代理提供 HTTPS。包含版本发布/下载、管理员登录、
  客户注册登录，以及 Spark 客户端接口（邮箱验证码注册、备份上传下载、
  灯具库查询、版本检查、技术支持列表）。数据存 SQLite + 本地文件目录。
- **CloudWeb**：Vue 3 + Vite + TypeScript + Element Plus 的前端。
  公开页（仪表盘、设备、系统信息、下载页）+ 管理后台
  （版本管理、客户管理、技术支持管理）。构建后是静态文件，
  部署在 Cloudflare Pages。

线上地址：

- 后端 API：https://20250128.top
- 前端：https://app.20250128.top

## 仓库结构

```text
SparkCloud/
├── README.md          # 本文件
├── DEPLOYMENT.md      # 部署文档（本地开发、后端部署、前端部署、验证清单）
├── .gitignore
├── CloudApi/          # 后端（自带 README.md，含接口说明）
└── CloudWeb/          # 前端（自带 README.md，含页面说明）
```

## 本地快速启动

前置条件：.NET 10 SDK、Node.js（建议 LTS）。

后端（Windows PowerShell / macOS / Linux 均可）：

```powershell
cd CloudApi
dotnet run
# 监听 http://127.0.0.1:5080，打开 http://127.0.0.1:5080/health 应返回 ok
```

> 注意：仓库里的 `appsettings.Development.json` 中管理员密码哈希和 JwtKey
> 已清空。本地第一次运行前，要按 DEPLOYMENT.md 里「本地管理员账号」一节
> 自己生成并填进去，否则管理员/客户登录会返回 503（这是故意的安全设计）。

前端（另开一个终端）：

```powershell
cd CloudWeb
npm install
npm run dev
# 打开 http://localhost:5173，/api 和 /health 会由 Vite 代理到本地后端 5080
```

## 部署

完整步骤见 [DEPLOYMENT.md](DEPLOYMENT.md)，包括：

- 后端发布（linux-x64 自包含单文件）与上传到 Lightsail 的顺序
- 服务器配置合并的注意事项（**不要**用仓库里的空配置覆盖服务器上的真实配置）
- 前端构建与上传到已有 Cloudflare Pages 项目
- 每次部署后的验证清单
- 密钥与 GitHub 的注意事项（生产密钥只放在服务器上，永不提交到仓库）
