# SparkCloud 部署文档

本文档记录当前线上的实际部署方式和每次更新的正确顺序。
本地开发在 Windows 上进行，下面的本地命令默认是 Windows PowerShell；
服务器命令在服务器的 SSH 终端里执行。两边不要搞混。

## 1. 架构总览

```text
浏览器 / Avalonia 客户端 / 微信小程序(云函数代理)
        │
        ├─ 前端 CloudWeb（Vue 3 构建后的静态文件）
        │    Cloudflare Pages，域名 app.20250128.top
        │
        └─ 后端 CloudApi（.NET 10 Minimal API）
             AWS Lightsail（Debian 13，512MB，x86_64）
             Caddy 监听 80/443，反向代理到 127.0.0.1:8080，自动 HTTPS
             systemd 服务 cloudapi，只监听本机，不对公网开放 8080
             域名 20250128.top
```

要点：

- 前后端分开部署。前端构建完只是静态文件，放在 Cloudflare Pages；
  后端是程序，必须跑在 Lightsail 上。两者域名不同，所以后端配了 CORS。
- 域名在 NameSilo 购买，DNS 在 Cloudflare 管理（域名服务器是 Cloudflare 的，
  改 DNS 必须去 Cloudflare 改，不要改域名服务器）。
  根域名 `@` 的 A 记录指向 Lightsail 公网 IP，代理状态必须是
  **仅 DNS（灰色云朵）**，不能开 Cloudflare 代理。
- 后端数据都在服务器 `/opt/cloudapi/` 下：
  `data/cloudapi.db`（SQLite）、`releases/`（版本安装包）、
  `backups/`（用户备份）、`fixture-libraries/`（灯具库）。
  **更新后端时这些目录必须原样保留，不要删、不要覆盖。**
- 服务器上还跑着其他服务（sing-box、cloudflared 等），
  操作前先确认每个服务是干什么的，不要随手停掉不认识的服务。

## 2. 密钥与仓库的约定（重要）

- 仓库里的 `CloudApi/appsettings.json` 是生产配置**模板**：
  `Admin.PasswordHash`、`Admin.JwtKey`、`Spark.Smtp.Password` 都是空的。
  真实的生产密钥只存在于服务器 `/opt/cloudapi/appsettings.json` 里，
  **永远不要把真实密钥提交到 GitHub**，也不要发到聊天或截图里。
- 仓库里的 `appsettings.Development.json` 同样清空了管理员密码哈希和 JwtKey，
  本地运行前自己生成（见下一节）。本地生成的开发密钥也不要提交回仓库，
  如果仓库是公开的更要小心。
- `data/`、`releases/`、`backups/`、`fixture-libraries/`、`bin/`、`obj/`、
  `node_modules/`、`dist/` 都已写进 `.gitignore`，不要提交。

## 3. 本地开发

前置条件：.NET 10 SDK、Node.js（LTS）。

> 如果 Node 是用 fnm 装的：fnm 的环境只在当前 PowerShell 窗口生效，
> 关掉重开后 `node`/`npm` 会找不到，需要重新执行
> `fnm env --use-on-cd --shell powershell | Out-String | Invoke-Expression`
> 和 `fnm use 26`（版本号按自己装的改）。
> 如果 PowerShell 报 `npm.ps1` 无法加载，执行一次
> `Set-ExecutionPolicy -Scope CurrentUser -ExecutionPolicy RemoteSigned`。

### 3.1 本地管理员账号（第一次运行前）

生成管理员密码哈希：

```powershell
cd CloudApi
dotnet run -- admin-hash 你想用的本地管理员密码
```

把输出的哈希填到 `appsettings.Development.json` 的 `Admin.PasswordHash`，
再给 `Admin.JwtKey` 填一个自己随机生成的、至少 32 个字符的字符串。
两处任何一处为空，管理员和客户登录都会返回 503（故意的安全设计）。

### 3.2 启动后端

```powershell
cd CloudApi
dotnet run
```

监听 `http://127.0.0.1:5080`。验证：

```powershell
curl.exe http://127.0.0.1:5080/health
curl.exe http://127.0.0.1:5080/api/system/info
```

`/health` 应返回 `{"status":"ok",...}`。

### 3.3 启动前端

另开一个 PowerShell 窗口：

```powershell
cd CloudWeb
npm install
npm run dev
```

打开 `http://localhost:5173`。本地开发时 `.env.development` 里的
`VITE_API_BASE_URL` 是空的，Vite 会把 `/api` 和 `/health` 代理到本地后端 5080，
不用配 CORS。

## 4. 后端部署（更新线上 CloudApi）

顺序不能跳：先本地发布并确认产物，再上传替换，最后重启验证。
前端部署在后端验证通过之后再做（见第 6 节）。

### 4.1 本地发布（Windows PowerShell）

```powershell
cd CloudApi
dotnet publish -c Release -r linux-x64 --self-contained true -p:PublishSingleFile=true -o artifacts\publish\linux-x64
```

产物在 `artifacts\publish\linux-x64\`，需要用到的文件：

- `CloudApi`（Linux 可执行文件，约 98MB，不要在 Windows 上双击运行）
- `libe_sqlite3.so`（SQLite 原生库，**必须和 CloudApi 一起上传**，漏了版本/客户功能会挂）
- `appsettings.json`（只是模板，**不要**用它覆盖服务器上的配置，见 4.3）

macOS/Linux 上也可以用 `CloudApi/deploy/publish-linux.sh`（默认 linux-x64）。

### 4.2 上传并替换（本地 PowerShell 上传，服务器 SSH 操作）

本地上传到服务器临时目录（IP 换成服务器公网 IP，不要用内网地址）：

```powershell
scp artifacts\publish\linux-x64\CloudApi artifacts\publish\linux-x64\libe_sqlite3.so root@<服务器公网IP>:/tmp/
```

服务器上替换：

```bash
systemctl stop cloudapi
cp /tmp/CloudApi /opt/cloudapi/CloudApi
cp /tmp/libe_sqlite3.so /opt/cloudapi/libe_sqlite3.so
chown cloudapi:cloudapi /opt/cloudapi/CloudApi /opt/cloudapi/libe_sqlite3.so
chmod 755 /opt/cloudapi/CloudApi
```

不要动 `/opt/cloudapi/` 下的 `data/`、`releases/`、`backups/`、
`fixture-libraries/`，也不要动现有的 `appsettings.json`（除非走 4.3 的合并流程）。

### 4.3 服务器配置（只在需要改配置时做）

服务器 `/opt/cloudapi/appsettings.json` 里有真实的管理员密码哈希、JwtKey、
QQ 邮箱授权码等密钥。**绝对不要把仓库里空的模板直接覆盖上去**，
否则管理员和客户都登不了、验证码邮件也发不了。

正确做法是合并：

1. 先备份：`cp /opt/cloudapi/appsettings.json /opt/cloudapi/appsettings.json.bak`
2. 在现有配置基础上增删字段（手动编辑，或用脚本合并）。
   需要确认的关键项：
   - `Urls`：`http://127.0.0.1:8080`
   - `Cors.AllowedOrigins`：包含 `https://app.20250128.top`
   - `Admin.Username` / `Admin.PasswordHash` / `Admin.JwtKey`：真实值，哈希和密钥不要打印出来
   - `CustomerAuth.TokenExpiresDays`：7
   - `Spark.PublicBaseUrl`：`https://20250128.top`（下载链接用它拼接，不能用请求里的地址）
   - `Spark.VersionCheckApps`：`{"2": "EffectConsole", "0": "UnityRenderer"}`
   - `Spark.Smtp`：`smtp.qq.com`、端口 587、启用 SSL；
     用户名和发件人是同一个 QQ 邮箱，密码是 QQ 邮箱的**授权码**，不是 QQ 密码
3. 检查 JSON 格式：`python3 -m json.tool /opt/cloudapi/appsettings.json > /dev/null`
   再检查关键密钥字段是否都还在（只看有无，不要把值打印到日志或截图里）。
4. 如果格式检查不过：用备份还原 `cp /opt/cloudapi/appsettings.json.bak /opt/cloudapi/appsettings.json`，
   然后停下来查原因，**不要**在配置坏掉的状态下重启服务。

### 4.4 重启并验证

```bash
systemctl restart cloudapi
systemctl status cloudapi --no-pager
journalctl -u cloudapi -n 50 --no-pager
```

状态应为 `active (running)`。然后在任意能联网的机器上验证公网入口：

```bash
curl https://20250128.top/health
curl https://20250128.top/spark-control-boot/spark/api/technicalSupportList
curl "https://20250128.top/spark-control-boot/spark/api/versionCheck?type=2"
```

预期：`health` 返回 `ok`；技术支持列表返回 `success: true`
（没加链接时 `result` 是空数组，这是正常的）；
`versionCheck` 在还没上传 EffectConsole 版本时返回 404 的信封
（`success: false, code: 404`），这也是预期结果，不是故障。

后端验证通过之前，不要部署前端，也不要让真实客户端去试。

## 5. 服务器首次搭建要点（已完成，备查）

换新服务器重建时按这个顺序，细节以当时实际操作为准：

1. Lightsail 防火墙只放行 TCP 80、443（SSH 22 保持原样），**不要开放 8080**。
2. 安装依赖：Debian 13 上需要 `libicu-dev`，缺了服务会启动失败并反复重启
   （日志里报找不到 ICU）。再安装 Caddy。
3. 创建专用用户 `cloudapi`，程序放在 `/opt/cloudapi/`，
   systemd 单元用仓库里的 `CloudApi/deploy/cloudapi.service`
   （以 `cloudapi` 用户运行，内存上限 256MB，只监听 127.0.0.1:8080）。
4. Caddyfile（`/etc/caddy/Caddyfile`）核心就一行反向代理：

   ```text
   20250128.top {
       reverse_proxy 127.0.0.1:8080
   }
   ```

   Caddy 会自动申请 Let's Encrypt 证书并把 HTTP 跳转到 HTTPS。
   如果 Caddy 起不来先看 80 端口被谁占了（曾经是 nginx 占着，
   确认它只服务默认页之后才停用它）。
5. 按第 4 节的流程发布、上传、写生产配置、重启、验证。

## 6. 前端部署（更新线上 CloudWeb）

### 6.1 本地构建（Windows PowerShell）

```powershell
cd CloudWeb
npm install
npm run build
```

产物在 `dist\`：`index.html` 加 `assets\` 里的 js/css。
生产构建用的 API 地址来自 `.env.production`（`https://20250128.top`）。

### 6.2 上传到 Cloudflare Pages

1. 打开 Cloudflare 控制台，进 **Workers & Pages**。
2. 找到已经绑着 `app.20250128.top` 的那个项目，**不要新建项目**。
3. 进它的**部署**页，点**新部署**，选上传静态文件，
   上传的是 `dist\` **里面的内容**（`index.html` 和 `assets\`），
   不是整个 CloudWeb 文件夹，也不是 `src\`。
4. 已绑定的自定义域名 `app.20250128.top` 不要动、不要删、不要重新添加。
5. 部署完成后浏览器按 `Ctrl+F5` 强制刷新，再判断结果。

## 7. 每次部署后的验证清单

- [ ] `https://20250128.top/health` 返回 `ok`
- [ ] `https://app.20250128.top` 能打开，首页数据能加载（不是报错页）
- [ ] 管理后台能登录（`app.20250128.top/admin/login`）
- [ ] 公开下载页能显示最新版本（如果已经上传过版本包）
- [ ] Spark 接口：技术支持列表返回 `success: true`；
      `versionCheck?type=2` 的结果符合预期（有版本时返回版本信息，
      没版本时返回 404 信封）
- [ ] 如果动了注册/邮件相关配置，用真实客户端走一遍
      获取验证码 → 注册 → 登录

## 8. 第一次推到 GitHub

建议建**私有仓库**。在解压后的仓库根目录（有 README.md 的那一层）执行：

```powershell
git init
git add .
git status
git commit -m "Initial commit: CloudApi + CloudWeb"
git branch -M main
git remote add origin https://github.com/<你的用户名>/<仓库名>.git
git push -u origin main
```

`git add .` 之后先看一眼 `git status` 的文件列表，
确认没有 `data/`、`releases/`、`node_modules/`、`dist/` 和任何真实密钥文件，
再提交。以后每次改完代码：`git add .` → `git commit -m "说明"` → `git push`。

## 9. 常见问题

- **本地管理员登录返回 503**：`appsettings.Development.json` 里的
  `Admin.PasswordHash` 或 `Admin.JwtKey` 还是空的，按 3.1 生成填上。
- **线上管理员/客户都登不了**：多半是服务器配置被空模板覆盖了，
  按 4.3 用备份还原或重新填真实值。
- **验证码邮件发不出去**：检查服务器配置里 QQ 邮箱授权码是否过期
  （改 QQ 密码会让旧授权码失效），以及发件邮箱和授权码是不是同一个账号。
- **前端页面能打开但数据加载失败**：先查后端 `/health` 是否正常，
  再查后端 `Cors.AllowedOrigins` 是否包含前端域名，
  最后确认前端构建用的 `.env.production` API 地址对不对。
- **本地 DNS 查到 198.18.0.245 之类的地址**：这是本机 VPN/Clash 的
  fake-ip 拦截，不是域名配置错误。用 `nslookup 20250128.top 8.8.8.8`
  绕过本机解析来验证，正确结果应是服务器公网 IP。
