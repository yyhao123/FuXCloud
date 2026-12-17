#!/usr/bin/env python3
"""CloudApi 冒烟测试（鉴权 / 发布 / 下载 / 迁移 / Spark 回归）。

用法：python3 tests/smoke.py
- 先构建 CloudApi，再用临时目录起一个本地实例（随机高位端口、临时库）。
- 启动前先按旧表结构造一个存量库（无 Product/Changelog/Md5 列 + 一条
  Spark 已发布版本），验证幂等迁移与回填；重复启动一次验证幂等。
- 全部检查通过退出码 0，任一失败打印原因并退出 1。
不访问生产、不需要真实密钥（管理员密码为本脚本临时生成）。
"""
import hashlib
import shutil
import json
import os
import pathlib
import sqlite3
import subprocess
import sys
import tempfile
import time
import urllib.error
import urllib.request
import uuid

ROOT = pathlib.Path(__file__).resolve().parent.parent
DOTNET = shutil.which("dotnet") or str(pathlib.Path.home() / ".dotnet/dotnet")
PORT = 18080
BASE = f"http://127.0.0.1:{PORT}"
ADMIN_PW = "smoke-test-password-123"
FAILURES = []


def check(name, cond, detail=""):
    status = "PASS" if cond else "FAIL"
    print(f"[{status}] {name}" + (f" — {detail}" if detail and not cond else ""))
    if not cond:
        FAILURES.append(name)


def req(method, path, body=None, headers=None, raw=False):
    data = None
    hdrs = dict(headers or {})
    if body is not None and not raw:
        data = json.dumps(body).encode()
        hdrs["Content-Type"] = "application/json"
    elif raw:
        data = body
    r = urllib.request.Request(BASE + path, data=data, headers=hdrs, method=method)
    try:
        with urllib.request.urlopen(r, timeout=10) as resp:
            payload = resp.read()
            return resp.status, payload
    except urllib.error.HTTPError as e:
        return e.code, e.read()


def req_json(method, path, body=None, headers=None):
    status, payload = req(method, path, body, headers)
    try:
        return status, json.loads(payload or b"null")
    except json.JSONDecodeError:
        return status, None


def upload(token, fields, filename, content):
    boundary = "----smoke" + uuid.uuid4().hex
    parts = []
    for k, v in fields.items():
        parts.append(
            f"--{boundary}\r\nContent-Disposition: form-data; name=\"{k}\"\r\n\r\n{v}\r\n".encode()
        )
    parts.append(
        (
            f"--{boundary}\r\nContent-Disposition: form-data; name=\"file\"; "
            f"filename=\"{filename}\"\r\nContent-Type: application/octet-stream\r\n\r\n"
        ).encode()
        + content
        + b"\r\n"
    )
    parts.append(f"--{boundary}--\r\n".encode())
    status, payload = req(
        "POST",
        "/api/admin/releases",
        b"".join(parts),
        {"Authorization": f"Bearer {token}", "Content-Type": f"multipart/form-data; boundary={boundary}"},
        raw=True,
    )
    try:
        return status, json.loads(payload or b"null")
    except json.JSONDecodeError:
        return status, None


def make_legacy_db(db_path, releases_dir):
    """旧结构：无 Product/Changelog/Md5 列，含一条 Spark 已发布版本。"""
    releases_dir.mkdir(parents=True, exist_ok=True)
    stored = "legacy-effectconsole.exe"
    content = b"legacy-spark-installer-bytes"
    (releases_dir / stored).write_bytes(content)
    conn = sqlite3.connect(db_path)
    conn.execute(
        """CREATE TABLE Releases (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            App TEXT NOT NULL, Version TEXT NOT NULL, Platform TEXT NOT NULL,
            Channel TEXT NOT NULL, ReleaseNotes TEXT NOT NULL DEFAULT '',
            IsMandatory INTEGER NOT NULL DEFAULT 0,
            IsPublished INTEGER NOT NULL DEFAULT 0,
            OriginalFileName TEXT NOT NULL, StoredFileName TEXT NOT NULL,
            FileSize INTEGER NOT NULL, Sha256 TEXT NOT NULL,
            DownloadKind TEXT NOT NULL DEFAULT 'file', StoreUrl TEXT,
            CreatedAt TEXT NOT NULL, PublishedAt TEXT,
            UNIQUE(App, Version, Platform, Channel))"""
    )
    conn.execute(
        "INSERT INTO Releases (App,Version,Platform,Channel,ReleaseNotes,IsMandatory,"
        "IsPublished,OriginalFileName,StoredFileName,FileSize,Sha256,DownloadKind,"
        "StoreUrl,CreatedAt,PublishedAt) VALUES (?,?,?,?,?,?,?,?,?,?,?,?,?,?,?)",
        (
            "EffectConsole", "1.0.0", "windows-x64", "stable", "存量版本说明", 0, 1,
            "EffectConsole-1.0.0.exe", stored, len(content),
            hashlib.sha256(content).hexdigest(), "file", None,
            "2026-01-01T00:00:00+00:00", "2026-01-01T00:00:00+00:00",
        ),
    )
    conn.commit()
    conn.close()
    return content


def start_server(env):
    dll = ROOT / "CloudApi/bin/Debug/net10.0/CloudApi.dll"
    proc = subprocess.Popen(
        [DOTNET, str(dll), "--urls", BASE],
        cwd=ROOT / "CloudApi",
        env=env,
        stdout=subprocess.PIPE,
        stderr=subprocess.STDOUT,
        text=True,
    )
    for _ in range(60):
        if proc.poll() is not None:
            break
        try:
            status, _ = req("GET", "/health")
            if status == 200:
                return proc
        except Exception:
            pass
        time.sleep(0.5)
    proc.terminate()
    try:
        out = proc.communicate(timeout=5)[0] or ""
    except subprocess.TimeoutExpired:
        proc.kill()
        out = proc.communicate()[0] or ""
    raise RuntimeError(f"服务未能启动:\n{out[-3000:]}")


def main():
    print("构建 CloudApi …")
    build = subprocess.run(
        [DOTNET, "build", "CloudApi", "-v", "q", "--nologo"],
        cwd=ROOT, capture_output=True, text=True,
        env={**os.environ, "TMPDIR": str(pathlib.Path.home() / "bigtmp")},
    )
    check("后端构建", build.returncode == 0, build.stdout[-2000:] + build.stderr[-2000:])
    if build.returncode != 0:
        return 1

    dll = ROOT / "CloudApi/bin/Debug/net10.0/CloudApi.dll"
    pw_hash = subprocess.run(
        [DOTNET, str(dll), "admin-hash", ADMIN_PW],
        capture_output=True, text=True, cwd=ROOT / "CloudApi",
    ).stdout.strip()

    tmp = pathlib.Path(tempfile.mkdtemp(prefix="cloudapi-smoke-"))
    db_path = tmp / "data/cloudapi.db"
    db_path.parent.mkdir(parents=True)
    legacy_content = make_legacy_db(db_path, tmp / "releases")

    env = {
        **os.environ,
        "ASPNETCORE_URLS": BASE,
        "ASPNETCORE_ENVIRONMENT": "Production",
        "Admin__Username": "admin",
        "Admin__PasswordHash": pw_hash,
        "Admin__JwtKey": "smoke-test-jwt-key-at-least-32-chars!!",
        "Releases__DatabasePath": str(db_path),
        "Releases__Directory": str(tmp / "releases"),
        "Spark__BackupDirectory": str(tmp / "backups"),
        "Spark__FixtureDirectory": str(tmp / "fixture-libraries"),
        "TMPDIR": str(pathlib.Path.home() / "bigtmp"),
    }

    proc = start_server(env)
    try:
        run_checks(legacy_content, db_path)
    finally:
        proc.terminate()
        proc.wait(timeout=10)

    # 第二次启动：迁移必须幂等，不报错、数据不丢。
    proc = start_server(env)
    try:
        status, latest = req_json("GET", "/api/releases/latest?app=shiguang&platform=android")
        check("重启后迁移幂等（时光最新版仍可查）", status == 200 and latest["version"] == "1.0.0")
    finally:
        proc.terminate()
        proc.wait(timeout=10)

    print(f"\n{'全部通过' if not FAILURES else '失败项: ' + ', '.join(FAILURES)}")
    return 0 if not FAILURES else 1


def run_checks(legacy_content, db_path):
    # 迁移结果（直接查库）
    conn = sqlite3.connect(db_path)
    cols = {row[1] for row in conn.execute("PRAGMA table_info(Releases)")}
    check("迁移补列 Product/Changelog/Md5", {"Product", "Changelog", "Md5"} <= cols, str(cols))
    row = conn.execute(
        "SELECT Product, Changelog, Md5 FROM Releases WHERE App='EffectConsole'"
    ).fetchone()
    check("存量回填 product=spark", row and row[0] == "spark", str(row))
    check("存量 Changelog 回填 ReleaseNotes", row and row[1] == "存量版本说明", str(row))
    check(
        "存量 Md5 回填",
        row and row[2] == hashlib.md5(legacy_content).hexdigest(),
        str(row),
    )
    conn.close()

    # 鉴权
    status, _ = req_json("POST", "/api/admin/login", {"username": "admin", "password": "wrong"})
    check("错误密码登录 401", status == 401, str(status))
    status, _ = req("GET", "/api/admin/releases")
    check("无 token 调管理接口 401", status == 401, str(status))
    status, login = req_json(
        "POST", "/api/admin/login", {"username": "admin", "password": ADMIN_PW}
    )
    check("正确密码登录 200", status == 200 and bool(login.get("token")), str(status))
    token = login["token"]
    auth = {"Authorization": f"Bearer {token}"}

    # 上传时光 Android APK（产品 shiguang）
    apk = b"fake-apk-bytes-for-smoke-test"
    status, created = upload(
        token,
        {
            "product": "shiguang", "app": "Shiguang", "version": "1.0.0",
            "platform": "android", "channel": "stable",
            "releaseNotes": "首个公开版本", "changelog": "时光 1.0.0：加密日记首发。",
            "isMandatory": "false", "isPublished": "true",
        },
        "Shiguang-1.0.0.apk", apk,
    )
    check("上传时光 APK 201", status == 201, f"{status} {created}")
    check("上传返回 product/changelog", created and created.get("product") == "shiguang"
          and "加密日记首发" in created.get("changelog", ""), str(created))
    check("上传 SHA-256 正确", created and created.get("sha256") == hashlib.sha256(apk).hexdigest())
    shiguang_id = created["id"] if created else -1

    # 上传时光 Windows 包
    status, created_win = upload(
        token,
        {
            "product": "shiguang", "app": "Shiguang", "version": "1.0.0",
            "platform": "windows-x64", "channel": "stable",
            "releaseNotes": "Windows 版", "changelog": "",
            "isMandatory": "false", "isPublished": "true",
        },
        "Shiguang-1.0.0-win.zip", b"fake-windows-package",
    )
    check("上传时光 Windows 包 201", status == 201, f"{status} {created_win}")
    check("Changelog 留空自动用 ReleaseNotes",
          created_win and created_win.get("changelog") == "Windows 版", str(created_win))

    # 未发布草稿不应出现在公开接口
    status, draft = upload(
        token,
        {
            "product": "shiguang", "app": "Shiguang", "version": "1.1.0",
            "platform": "android", "channel": "stable",
            "releaseNotes": "草稿", "changelog": "草稿日志",
            "isMandatory": "false", "isPublished": "false",
        },
        "Shiguang-1.1.0.apk", b"draft-apk",
    )
    check("上传草稿 201", status == 201, f"{status} {draft}")
    draft_id = draft["id"] if draft else -1

    # 公开接口：按产品查最新
    status, latest = req_json("GET", "/api/releases/latest?app=shiguang&platform=android")
    check("latest?app=shiguang 返回 1.0.0（草稿 1.1.0 不可见）",
          status == 200 and latest["version"] == "1.0.0", f"{status} {latest}")
    status, latest_spark = req_json("GET", "/api/releases/latest?app=spark&platform=windows-x64")
    check("latest?app=spark 返回存量 EffectConsole（产品隔离）",
          status == 200 and latest_spark["app"] == "EffectConsole", f"{status} {latest_spark}")
    status, latest_legacy = req_json(
        "GET", "/api/releases/latest?app=EffectConsole&platform=windows-x64")
    check("旧语义 latest?app=EffectConsole 仍可用",
          status == 200 and latest_legacy["version"] == "1.0.0", f"{status} {latest_legacy}")
    status, _ = req_json("GET", "/api/releases/latest?app=shiguang&platform=macos")
    check("不支持平台 400", status == 400, str(status))

    # 公开列表（下载页历史 + 更新日志）
    status, lst = req_json("GET", "/api/releases?app=shiguang")
    versions = {(r["platform"], r["version"]) for r in lst} if isinstance(lst, list) else set()
    check("公开列表只含已发布时光版本",
          status == 200 and versions == {("android", "1.0.0"), ("windows-x64", "1.0.0")},
          f"{status} {versions}")
    status, lst_spark = req_json("GET", "/api/releases?app=spark")
    check("公开列表 spark 不含时光版本",
          status == 200 and all(r["product"] == "spark" for r in lst_spark), f"{status}")

    # 下载
    status, payload = req("GET", f"/api/releases/{shiguang_id}/download")
    check("下载已发布 APK 字节一致", status == 200 and payload == apk, str(status))
    status, _ = req("GET", f"/api/releases/{draft_id}/download")
    check("下载未发布版本 404", status == 404, str(status))

    # 管理端编辑 changelog
    status, updated = req_json(
        "PATCH", f"/api/admin/releases/{shiguang_id}",
        {"changelog": "时光 1.0.0：加密日记首发（修订）。"}, auth)
    check("PATCH 编辑 changelog", status == 200 and "修订" in updated.get("changelog", ""),
          f"{status} {updated}")
    status, _ = req_json("PATCH", f"/api/admin/releases/{shiguang_id}", {"changelog": "x"})
    check("无 token PATCH 401", status == 401, str(status))

    # 管理列表按产品过滤
    status, admin_list = req_json("GET", "/api/admin/releases?product=shiguang", headers=auth)
    check("管理列表 product 过滤",
          status == 200 and len(admin_list) == 3
          and all(r["product"] == "shiguang" for r in admin_list), f"{status}")

    # 非法产品拒绝
    status, bad = upload(
        token,
        {"product": "evil", "app": "X", "version": "1.0.0", "platform": "android",
         "channel": "stable", "releaseNotes": "", "changelog": "",
         "isMandatory": "false", "isPublished": "true"},
        "x.apk", b"x",
    )
    check("非法 product 上传 400", status == 400, f"{status} {bad}")

    # Spark versionCheck 回归（type=2 → EffectConsole）
    status, vc = req_json("GET", "/spark-control-boot/spark/api/versionCheck?type=2")
    result = (vc or {}).get("result") or {}
    check("Spark versionCheck 回归",
          status == 200 and result.get("apkVersion") == "1.0.0"
          and result.get("apkMd5") == hashlib.md5(legacy_content).hexdigest(),
          f"{status} {vc}")


if __name__ == "__main__":
    sys.exit(main())
