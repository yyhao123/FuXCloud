#!/usr/bin/env bash
# 发布 CloudApi 的 Linux 自包含单文件版本。
#
# 用法：
#   ./deploy/publish-linux.sh            # 默认 linux-x64
#   ./deploy/publish-linux.sh linux-x64
#   ./deploy/publish-linux.sh linux-arm64
#
# 发布产物输出到 artifacts/publish/<RID>/，不要求服务器安装 .NET Runtime。
# 不启用 Native AOT，不启用 Trim，避免潜在兼容性问题。
# 发布失败时脚本返回非零退出码（set -e）。
set -euo pipefail

# 注意：下面统一用 ${RID} 而不是 $RID。
# 当变量后面紧跟中文标点时，macOS 自带的旧版 bash 会把后面的字节
# 当成变量名的一部分，在 set -u 下报 "unbound variable"。
# 用花括号明确界定变量名可以避免这个问题。
RID="${1:-linux-x64}"

if [[ "${RID}" != "linux-x64" && "${RID}" != "linux-arm64" ]]; then
  echo "用法：$0 [linux-x64|linux-arm64]" >&2
  echo "不支持的 RID：${RID}" >&2
  exit 1
fi

if ! command -v dotnet >/dev/null 2>&1; then
  echo "错误：未找到 dotnet，请先安装 .NET 10 SDK。" >&2
  exit 1
fi

# 无论从哪里调用脚本，都以项目根目录为准。
cd "$(dirname "$0")/.."

echo "正在发布 CloudApi，RID=${RID}，配置=Release，自包含单文件..."
dotnet publish -c Release \
  -r "${RID}" \
  --self-contained true \
  -p:PublishSingleFile=true \
  -o "artifacts/publish/${RID}"

echo "发布完成：artifacts/publish/${RID}/"
