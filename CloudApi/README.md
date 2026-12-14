# CloudApi

一个轻量级的 ASP.NET Core Web API，用于学习和实践云端服务开发，
同时作为未来 Avalonia 客户端、ESP32/STM32 设备及个人项目的后端基础。

第一阶段目标是最小可运行产品（MVP）：先保证基础 API 稳定运行，
不做用户认证、数据库、设备通信、云存储、CI/CD 等额外功能。

## 技术栈

- C#、.NET 10、ASP.NET Core Minimal API
- Nullable、ImplicitUsings 均已开启
- 内置依赖注入（DI）和内置 `ILogger`、内置异常处理（ProblemDetails）
- 不使用第三方 Web 框架，不使用 Serilog 等第三方日志库
- 不使用数据库、Redis、Docker、消息队列，不做后台任务和内存缓存
- 本地开发：macOS / Windows；部署：Linux x64 / Linux ARM64 自包含发布

## 目录结构

```text
CloudApi/
├── CloudApi.csproj              # .NET 10，Nullable + ImplicitUsings
├── Program.cs                   # 启动、DI 注册、异常处理、端点挂载
├── appsettings.json             # 生产默认配置，监听 127.0.0.1:8080
├── appsettings.Development.json # 开发配置，监听 127.0.0.1:5080
├── Endpoints/
│   ├── HealthEndpoints.cs       # GET /、GET /health
│   ├── SystemEndpoints.cs       # GET /api/system/info
│   └── DeviceEndpoints.cs       # GET /api/devices
├── Models/
│   └── DeviceDto.cs             # 设备传输对象
├── Services/
│   ├── IDeviceService.cs        # 设备服务抽象，后续便于替换为 SQLite 等实现
│   └── DeviceService.cs         # 第一版：内存固定模拟数据
├── deploy/
│   ├── cloudapi.service         # systemd 服务单元
│   └── publish-linux.sh         # Linux 发布脚本
├── .gitignore
└── README.md
```

## API 一览

| 方法 | 路径 | 说明 |
| --- | --- | --- |
| GET | `/` | 返回服务名称、版本和问候语 |
| GET | `/health` | 返回 `ok` 和动态生成的 UTC 时间 |
| GET | `/api/system/info` | 返回应用、框架、操作系统、架构和运行时长（秒） |
| GET | `/api/devices` | 返回模拟设备列表 |

示例：

```bash
curl http://127.0.0.1:5080/
curl http://127.0.0.1:5080/health
curl http://127.0.0.1:5080/api/system/info
curl http://127.0.0.1:5080/api/devices
```

`GET /` 返回示例：

```json
{
  "name": "CloudApi",
  "version": "1.0.0",
  "message": "Hello from AWS Lightsail"
}
```

`GET /api/devices` 返回示例（`online` 只是演示数据，
不代表真实设备连接状态）：

```json
[
  {
    "id": 1,
    "name": "ESP32",
    "type": "IoT",
    "online": true
  },
  {
    "id": 2,
    "name": "STM32",
    "type": "Controller",
    "online": false
  }
]
```

`/api/system/info` 不返回服务器内网 IP、环境变量、用户名或其他敏感信息。

## 本地运行（macOS / Windows）

前置条件：安装 .NET 10 SDK。

```bash
cd CloudApi
dotnet build -c Release
dotnet run
```

默认开发环境监听 `http://127.0.0.1:5080`（见
`appsettings.Development.json`），用上面的 curl 命令测试即可。
`Properties/launchSettings.json` 让普通的 `dotnet run` 就默认走
Development 环境和 5080 端口；没有它时，`dotnet run` 默认是
Production 环境，会监听 8080，前端 Vite 代理（指向 5080）就会
报 ECONNREFUSED。launchSettings 只影响本地 `dotnet run`，
不会被发布到服务器。

也可以显式指定开发环境（Windows PowerShell 用 `$env:` 语法设置环境变量）：

```bash
ASPNETCORE_ENVIRONMENT=Development dotnet run
```

## 监听地址：用环境变量覆盖

监听地址的优先级是：环境变量 `ASPNETCORE_URLS` > 环境专属配置 >
`appsettings.json`。例如：

```bash
ASPNETCORE_URLS=http://127.0.0.1:8080 dotnet run
```

生产环境默认监听 `http://127.0.0.1:8080`，只接受本机连接，
对外服务应由本机上的 Nginx 或 Caddy 反向代理提供 HTTPS。

> HTTP 测试限制：初次公网连通性测试允许临时把监听地址改为
> `0.0.0.0:8080`（例如 `ASPNETCORE_URLS=http://0.0.0.0:8080`），
> 但该模式下只有明文 HTTP，没有加密和认证，**不要传输敏感数据**，
> 测试完成后务必改回 `127.0.0.1:8080` 并走反向代理。

## Linux 发布（x64 / ARM64）

发布脚本在 macOS 或 Linux 上均可执行，输出到
`artifacts/publish/<RID>/`，为 Release、自包含、单文件发布，
不要求服务器安装 .NET Runtime，不启用 Native AOT，不启用 Trim。

```bash
# 默认 linux-x64
./deploy/publish-linux.sh
./deploy/publish-linux.sh linux-x64

# ARM64 服务器用这一条
./deploy/publish-linux.sh linux-arm64
```

等价的手动命令（以 x64 为例）：

```bash
dotnet publish -c Release \
  -r linux-x64 \
  --self-contained true \
  -p:PublishSingleFile=true \
  -o artifacts/publish/linux-x64
```

发布失败时脚本返回非零退出码。发布产物不要提交到 Git
（已在 `.gitignore` 中忽略 `artifacts/`）。

如何确认服务器架构：登录服务器后执行 `uname -m`，
`x86_64` 对应 `linux-x64`，`aarch64` 对应 `linux-arm64`。
选错架构时程序无法启动，先核对再重新发布。

## 上传到服务器（SSH / SCP）

以下命令在本地执行，把 `<服务器>` 换成 Lightsail 实例的 IP 或域名，
把 `<用户名>` 换成服务器的登录用户（通常是 `ubuntu` 或 `ec2-user`，
以实例实际配置为准）：

```bash
# 先把发布目录传到服务器的临时位置
scp -r artifacts/publish/linux-x64 <用户名>@<服务器>:/tmp/cloudapi-publish
```

也可以只传单文件可执行程序（单文件发布的主要产物就是 `CloudApi`
这一个文件，外加同目录的 `appsettings*.json`）：

```bash
scp artifacts/publish/linux-x64/CloudApi <用户名>@<服务器>:/tmp/cloudapi-publish/
scp artifacts/publish/linux-x64/appsettings*.json <用户名>@<服务器>:/tmp/cloudapi-publish/
```

## Linux 部署：服务用户、systemd、文件权限

以下命令在服务器上执行。先创建专用非 root 用户并部署文件：

```bash
# 1. 创建专用用户（无登录 shell、无独立家目录之外的写权限需求）
sudo useradd --system --no-create-home --shell /usr/sbin/nologin cloudapi

# 2. 部署程序文件
sudo mkdir -p /opt/cloudapi
sudo cp /tmp/cloudapi-publish/CloudApi /tmp/cloudapi-publish/appsettings*.json /opt/cloudapi/

# 3. 文件归属与权限：属主为 cloudapi，可执行文件加执行权限，
#    配置文件普通用户不可写
sudo chown -R cloudapi:cloudapi /opt/cloudapi
sudo chmod 755 /opt/cloudapi
sudo chmod 755 /opt/cloudapi/CloudApi
sudo chmod 644 /opt/cloudapi/appsettings*.json

# 4. 安装 systemd 服务单元
sudo cp deploy/cloudapi.service /etc/systemd/system/cloudapi.service
sudo systemctl daemon-reload
```

`deploy/cloudapi.service` 的关键配置：以 `cloudapi` 用户运行，
`WorkingDirectory=/opt/cloudapi`，`ExecStart=/opt/cloudapi/CloudApi`，
`ASPNETCORE_ENVIRONMENT=Production`，默认监听 `127.0.0.1:8080`，
`Restart=on-failure`、`RestartSec=5`。

## systemctl 常用命令

```bash
sudo systemctl start cloudapi     # 启动
sudo systemctl stop cloudapi      # 停止
sudo systemctl restart cloudapi   # 重启
sudo systemctl status cloudapi    # 查看状态
sudo systemctl enable cloudapi    # 开机自启
sudo systemctl disable cloudapi   # 取消开机自启
```

修改 `cloudapi.service` 后必须先执行 `sudo systemctl daemon-reload`，
再 `restart` 才能生效。

## 查看日志（journalctl）

本项目默认使用控制台日志，systemd 会将其收集到 journal 中：

```bash
# 查看最近日志
sudo journalctl -u cloudapi -n 100

# 实时跟踪日志
sudo journalctl -u cloudapi -f

# 查看某次启动之后的日志
sudo journalctl -u cloudapi --since "2026-10-31 12:00"
```

生产环境异常统一返回 ProblemDetails，不向客户端暴露详细异常堆栈；
排查问题时看 journalctl 里的服务端日志，而不是客户端响应。

## AWS Lightsail 防火墙配置说明

Lightsail 防火墙（实例的“网络”设置）只控制进入实例的公网流量，
与服务器内部的 `ufw`/`iptables` 是两层配置，需要按需同时处理：

- 只走反向代理的正常部署：公网只需放行反向代理端口，
  通常是 `443`（HTTPS），如需 HTTP 跳转再放行 `80`；
  **不需要**在 Lightsail 防火墙放行 `8080`，因为 API 只监听本机。
- 初次 HTTP 连通性临时测试：如果把监听临时改为 `0.0.0.0:8080`，
  才需要在 Lightsail 防火墙临时放行 `8080`（TCP），
  测试完成后关闭该规则并把监听改回 `127.0.0.1:8080`。
- 不要放行 `22` 以外的管理端口给全网；SSH 建议只允许自己的 IP。

改完 Lightsail 防火墙规则后，规则一般立即生效，无需重启实例。

## 后续 HTTPS 建议（Caddy 或 Nginx）

生产环境不要直接把 Kestrel 暴露到公网，推荐二选一：

- **Caddy（更省事）**：自动申请和续期 Let's Encrypt 证书，
  反向代理到 `127.0.0.1:8080`，一行配置即可完成 HTTP 到 HTTPS 跳转。
- **Nginx（更常见）**：用 `proxy_pass http://127.0.0.1:8080;`
  做反向代理，配合 certbot 申请证书并配置自动续期。

两种方案都要做到：只代理到本机 `8080`，对外只开放 `80`/`443`，
证书到期前验证自动续期是否生效，HTTP 请求跳转到 HTTPS。

## 512MB 内存服务器的资源限制和注意事项

- 自包含单文件发布会让可执行文件变大（约几十 MB），
  但这是磁盘占用，不是常驻内存，20GB 磁盘足够。
- 本项目无数据库、无缓存、无后台任务，常驻内存主要来自
  .NET 运行时和 Kestrel，轻载下通常远低于 256MB。
- `cloudapi.service` 里 `MemoryMax=256M` 只是初始限制：
  若实测内存占用接近该值，systemd 可能触发 OOM 杀掉进程，
  表现为服务反复重启。请先用 `systemctl status cloudapi` 和
  `journalctl -u cloudapi` 确认是不是 OOM，再根据实测调整，
  不要盲目调大，也不要把系统内存全部交给一个服务。
- 512MB 机器上不要同时跑多个重型服务；部署 Caddy/Nginx 时
  留意它们本身的内存占用，并定期看剩余内存。
- 发布和解压这类一次性操作会短暂占用更多内存和磁盘，
  尽量在系统空闲时做，保留至少几百 MB 磁盘余量。

## 版本更新及回滚流程

更新（先在本地发布，再上传）：

```bash
# 本地
./deploy/publish-linux.sh linux-x64
scp -r artifacts/publish/linux-x64 <用户名>@<服务器>:/tmp/cloudapi-publish-new

# 服务器：先备份当前版本，再替换、重启
sudo cp -r /opt/cloudapi /opt/cloudapi.bak
sudo cp /tmp/cloudapi-publish-new/CloudApi /tmp/cloudapi-publish-new/appsettings*.json /opt/cloudapi/
sudo chown -R cloudapi:cloudapi /opt/cloudapi
sudo chmod 755 /opt/cloudapi/CloudApi
sudo systemctl restart cloudapi
sudo systemctl status cloudapi
curl http://127.0.0.1:8080/health
```

回滚（新版本出问题时，用备份恢复）：

```bash
sudo systemctl stop cloudapi
sudo cp -r /opt/cloudapi.bak/* /opt/cloudapi/
sudo chown -R cloudapi:cloudapi /opt/cloudapi
sudo systemctl start cloudapi
sudo systemctl status cloudapi
curl http://127.0.0.1:8080/health
```

备份目录 `/opt/cloudapi.bak` 只保留最近一个可用版本即可，
更新成功并验证通过后，可以删除旧备份以节省磁盘。

## 前端（CloudWeb，Vue 3）

另有独立前端项目 `CloudWeb`（Vue 3 + Vite + TypeScript + Element Plus），
与本项目前后端分离。本地开发时前端跑在 `http://localhost:5173`，
通过 Vite 代理调本地后端；生产构建时通过 `VITE_API_BASE_URL` 调线上 API。

本项目已为此加了 CORS：允许的来源来自 `appsettings.json` 里的
`Cors.AllowedOrigins`，默认是本地开发地址。前端上线域名确定后，
把那个域名加进这个列表并重启后端，否则浏览器会拦截跨域请求。
写接口公开之前，一定要先加认证，不要只靠 CORS 保护。

## 版本发布（第一阶段：Windows 手动下载）

给 Avalonia 桌面客户端用的版本发布功能，第一阶段只支持
Windows x64 手动下载，不做自动安装、不用 Velopack。

数据：SQLite 文件 `data/cloudapi.db`（配置 `Releases:DatabasePath`），
安装包文件存在 `releases/` 目录（配置 `Releases:Directory`），
数据库里只存元数据和文件路径，不把安装包存进数据库。
更新后端时，`data/` 和 `releases/` 两个目录必须保留，不能被新版本覆盖。

公开接口（客户端检查更新和下载用，不需要登录）：

```text
GET /api/releases/latest?app=AvaloniaApp&platform=windows-x64&channel=stable
GET /api/releases/{id}/download
```

管理接口（全部要求 JWT 登录）：

```text
POST /api/admin/login
GET  /api/admin/releases
POST /api/admin/releases          # multipart：file + app、version、platform、channel、releaseNotes、isMandatory、isPublished
POST /api/admin/releases/{id}/publish   # { "isPublished": true }
DELETE /api/admin/releases/{id}
```

规则：版本号用 SemVer 比较（`1.10` 大于 `1.9`）；第一阶段平台只支持
`windows-x64`，文件只支持 `.exe`、`.msi`、`.zip`，单个文件上限 500 MB；
同应用 + 同版本 + 同平台 + 同渠道不能重复上传；未发布的版本查不到、
也下载不到；删除版本会同时删掉数据库记录和安装包文件。

管理员账号：生产环境默认是未配置状态，登录会返回 503，这是故意的，
绝不能用默认密码上线。先在本地生成密码哈希：

```bash
cd CloudApi
dotnet run -- admin-hash <新密码>
```

把输出的哈希和一个至少 32 个字符的 `JwtKey` 一起填进服务器上
`/opt/cloudapi/appsettings.json` 的 `Admin` 一节，再重启服务。
也可以用环境变量代替改文件（systemd 里加
`Environment=Admin__PasswordHash=...` 和 `Environment=Admin__JwtKey=...`）。

注意：更新后端时如果直接覆盖服务器上的 `appsettings.json`，
会把上面配好的管理员密码哈希和密钥清空，更新前先备份服务器上的
`appsettings.json`，更新后再把 `Admin` 一节恢复，或者改用环境变量。

本地开发默认账号是 `admin` / `admin123`，只在
`appsettings.Development.json` 里有效，不要用到生产环境。

## 客户管理 + 客户端认证（Avalonia 客户端注册用）

客户账号不是网站登录账号：网站上没有客户登录页，
CloudWeb 登录页只给管理员用。客户在 Avalonia 客户端里注册、
登录，拿客户 token 调以后其他的云端接口。

确认过的规则（2026-11-01，用户亲口确认）：
版本和下载保持公开，不用登录也能查版本、下载安装包；
注册只是为了以后其他的云端数据；注册后默认直接可用，
不需要管理员审核；客户 token 有效期 7 天（配置
`CustomerAuth:TokenExpiresDays`，默认 7 天），管理员 token 仍是
24 小时。

数据：和版本共用同一个 SQLite 文件 `data/cloudapi.db`，新表
`Customers`。密码用和管理员一样的 PBKDF2 哈希，任何接口都不
返回密码哈希。用户名是邮箱格式，唯一，创建后不能改；
状态只有 `Normal`（正常）和 `Disabled`（禁用）两种；
授权日期为空表示不限制，填了才按日期检查。

客户端认证接口（Avalonia 客户端用）：

```text
POST /api/auth/register   # 公开：用户名、密码、公司、国家、职务、电话，成功直接返回 token + 客户资料
POST /api/auth/login      # 公开：用户名、密码，成功返回 token + 客户资料，同时更新最后登录时间
GET  /api/auth/me         # 客户 token：返回自己的资料
```

登录检查：密码错返回 401；账号禁用返回 403；授权过期或
尚未开始返回 403，客户端要把原因原样显示给用户。

管理接口（全部要求管理员角色，客户 token 调这些接口返回 403；
版本管理接口同样已收紧为管理员角色）：

```text
GET    /api/admin/customers/?username=&company=&country=&status=&page=1&pageSize=10
POST   /api/admin/customers/          # 后台添加，来源记为 Admin
PUT    /api/admin/customers/{id}      # 改公司、国家、职务、电话、授权日期，用户名不能改
POST   /api/admin/customers/{id}/reset-password   # { "newPassword": "至少 8 位" }
POST   /api/admin/customers/{id}/status           # { "status": "Normal" 或 "Disabled" }
GET    /api/admin/customers/export    # 按当前查询条件导出 CSV，不含密码哈希
```

注意：客户认证和管理员认证共用同一个 `Admin:JwtKey`，
生产环境这个密钥没配好时，客户注册、登录同样返回 503，
不是只有管理员登录受影响。JWT 是无状态的，管理员禁用
客户后，客户手里已有的 token 在过期前还能用一段时间，
这是第一阶段接受的限制，以后要立即失效再加 token 版本号校验。

## 后续扩展方向（第一阶段不做）

- 把 `DeviceService` 替换为 SQLite 或其他持久化实现
- 增加设备上报、用户认证、配置管理等端点
- 接入 Caddy/Nginx HTTPS、日志轮转和监控告警

## Spark 接口（2026-11-03 新增）

给已开发好的 Avalonia / EffectConsole 客户端用的接口，全部在
`/spark-control-boot/` 下面，全部返回 HTTP 200 + 统一外壳
`{ success, code, message, result, timestamp }`，业务失败也只看外壳里的 code。

| 方法 | 路径 | 说明 |
| --- | --- | --- |
| GET | `/spark-control-boot/sparkNew/api2/queryVerfyCode?reciverUser=邮箱` | 发注册验证码（QQ 邮箱 SMTP，10 分钟有效） |
| POST | `/spark-control-boot/sparkNew/api2/regiest` | 注册，body：username、password、verifyCode、country、company、duties、phone；成功只返回外壳，不返 token |
| POST | `/spark-control-boot/sparkNew/api2/authLogin` | 登录，token 放在 message 里，result 为 null；token 含 username 和 exp，7 天有效 |
| POST | `/spark-control-boot/sparkNew/api2/agentFileUpload?token=JWT` | 上传备份（.zip，200MB 上限，每客户只保留最新一份）；成功 message 是绝对下载地址 |
| GET | `/spark-control-boot/sparkNew/api2/agentFileDownload?token=JWT` | 取最新备份的绝对下载地址 |
| GET | `/spark-control-boot/sparkNew/api2/queryLatestFixtureLibrary?libraryCode=default` | 查最新灯库，头 Customer-Token；第一版只预留接口，无数据时返回 404 外壳 |
| GET | `/spark-control-boot/spark/api/versionCheck?type=2` | 版本检查，免登录；type=2 是 EffectConsole，type=0 是 Unity 渲染器；apkPath 公开下载，apkMd5 是 MD5 |
| GET | `/spark-control-boot/spark/api/technicalSupportList` | 技术支持列表，免登录；没数据时返回成功空数组 |

后台管理（管理员 token）：`GET/POST/PUT/DELETE /api/admin/support-links`、
`GET/POST/DELETE /api/admin/fixture-libraries`。CloudWeb 后台有“技术支持管理”页。

部署注意：服务器上的 appsettings.json 绝不能被包里的空配置整体覆盖，
要把 Spark 一节合并进去再重启，尤其要保留已有的 Admin 密码哈希和 JwtKey，
并填好 Spark:Smtp:Username（QQ 邮箱）和 Spark:Smtp:Password（QQ 邮箱授权码，
不是 QQ 登录密码），否则验证码接口会返回“邮件服务未配置”。
