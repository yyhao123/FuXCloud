# 时光宣传网站上线清单（M4）

> 2026-12-14，林澈。代码在分支 `feature/shiguang-website`，**尚未部署生产**。
> 本清单是上线时照着执行的顺序；需要用户提供访问或亲自执行的步骤标了「用户」。

## 0. 上线前置（用户）

- [ ] Cloudflare 账号访问（Pages 新项目 + DNS）：给 Muse 临时 API Token
      （Pages Edit + DNS Edit，限 20250128.top zone），或用户自己执行第 2 节命令。
- [ ] Lightsail 服务器 SSH 访问（后端上线 + 备份安装）：给 Muse SSH，或用户自己执行第 1 节命令。
- [ ] 时光首个公开安装包：Android APK（arm64 Release）+ Windows 包，
      及面向用户的更新日志文案（后台上传时填）。
- [ ] 真机截图 10–11 张（视觉稿 §10.2 清单，演示数据虚构）：到位后替换
      落地页占位并重新部署；不阻塞先行上线（当前为诚实占位）。

## 1. 后端上线（Lightsail，同一 CloudApi 进程）

顺序不可跳：**先备份 → 再换二进制 → 验证**。迁移在服务启动时自动幂等执行
（Releases 补 Product/Changelog/Md5 列，存量回填 spark），已用旧结构库本地演练
（`tests/smoke.py` 28 项全过，含重启幂等与 Spark versionCheck 回归）。

```bash
# 1) 上线前整库备份（在服务器上）
mkdir -p /opt/cloudapi-backups
cp -a /opt/cloudapi/data /opt/cloudapi/releases /opt/cloudapi/backups \
      /opt/cloudapi/fixture-libraries /opt/cloudapi/appsettings.json \
      /opt/cloudapi-backups/pre-shiguang-$(date +%Y%m%d)/  # 目录需先建
# 或直接用新备份脚本（见第 3 节，先装脚本再上线更稳）

# 2) 本地发布（仓库根目录）
cd CloudApi && ./deploy/publish-linux.sh linux-x64

# 3) 上传并替换（按 DEPLOYMENT.md §4.2：只换 CloudApi + libe_sqlite3.so，
#    不动 data/releases/backups/fixture-libraries 与 appsettings.json）
scp artifacts/publish/linux-x64/CloudApi artifacts/publish/linux-x64/libe_sqlite3.so \
    root@<服务器IP>:/tmp/
# 服务器上：
systemctl stop cloudapi
cp /tmp/CloudApi /opt/cloudapi/CloudApi
cp /tmp/libe_sqlite3.so /opt/cloudapi/libe_sqlite3.so
chown cloudapi:cloudapi /opt/cloudapi/CloudApi /opt/cloudapi/libe_sqlite3.so
chmod 755 /opt/cloudapi/CloudApi
```

4) 配置合并（DEPLOYMENT.md §4.3 纪律：先备份、只合并、不覆盖密钥）：
   在 `/opt/cloudapi/appsettings.json` 的 `Cors.AllowedOrigins` 中**新增**
   `https://shiguang.20250128.top`（保留既有 `https://app.20250128.top`），
   其余字段不动；`python3 -m json.tool` 校验格式后再重启。

```bash
systemctl restart cloudapi
systemctl status cloudapi --no-pager
journalctl -u cloudapi -n 50 --no-pager   # 应看到迁移补列日志（首次）与正常启动
curl https://20250128.top/health
curl "https://20250128.top/api/releases?app=shiguang"        # 上线初期应为 []
curl "https://20250128.top/api/releases/latest?app=EffectConsole&platform=windows-x64"  # Spark 回归
curl "https://20250128.top/spark-control-boot/spark/api/versionCheck?type=2"           # Spark 回归
```

**回滚**：`systemctl stop cloudapi` → 还原上线前备份的二进制与（必要时）数据目录 →
`systemctl start cloudapi` → curl /health。新增列对旧二进制无害（旧代码不读新列），
一般只需回滚二进制、不必还原数据。

## 2. 公开站上线（Cloudflare Pages 新项目）

```bash
cd ShiguangWeb
npm install
npm run build            # vue-tsc + vite + SSG 预渲染六页，产物 dist/
npx wrangler pages deploy dist --project-name shiguang
```

- [ ] 首次：Cloudflare 控制台建 Pages 项目 `shiguang`（或
      `npx wrangler pages project create shiguang`），绑定自定义域名
      `shiguang.20250128.top`（DNS 在 Cloudflare，自动加 CNAME 记录并签证书）。
- [ ] 部署后核对：`https://shiguang.20250128.top/` 六页可访问；
      下载页在未发布版本时显示「首个公开版本准备中」（诚实空状态），
      后台发布时光版本后刷新应出现真实版本号/大小/SHA-256。
- [ ] 管理后台（现有 CloudWeb）同批更新部署，上传页才有产品选择与更新日志框；
      旧后台上传的版本默认 product=spark，不影响 Spark。

## 3. 定时备份（借本次上线补齐）

```bash
# 服务器上
apt install -y sqlite3   # 备份脚本用 .backup 做一致性快照
cp CloudApi/deploy/backup-cloudapi.sh /opt/cloudapi/
chmod +x /opt/cloudapi/backup-cloudapi.sh
cp CloudApi/deploy/cloudapi-backup.{service,timer} /etc/systemd/system/
systemctl daemon-reload
systemctl enable --now cloudapi-backup.timer
/opt/cloudapi/backup-cloudapi.sh   # 手动跑一次验证，检查 /opt/cloudapi-backups 产物
systemctl list-timers cloudapi-backup.timer
```

脚本保留最近 14 份；恢复方法见脚本头注释。备份仍在同一台机器上，
异地备份（如同步到对象存储）留完整版。

## 4. 发布首个时光版本

1. 登录管理后台 → 上传新版本 → 产品选「时光 Shiguang」→
   Android（.apk）与 Windows 各传一份，填版本号、更新说明与**更新日志**；
2. 官网下载页与更新日志页刷新核对（版本号/大小/SHA-256 与后台一致）；
3. App 关于页官网行随下一版 App 填入 `https://shiguang.20250128.top`
   （M5 补丁已备，见实施报告）。

## 5. 已知边界

- 下载带宽走 Lightsail 直出，无 CDN 缓冲；量大后按完整版迁 R2/缓存。
- 后台 token 存 localStorage 的 XSS 面维持现状，完整版再迁独立子域。
- 域名先子域后独立：换域名时改 `ShiguangWeb/scripts/prerender.mjs` 的
  SITE_ORIGIN、sitemap/robots、后端 CORS 与 App 常量，页面链接为相对路径不用改。
