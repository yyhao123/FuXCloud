#!/usr/bin/env bash
# CloudApi 定时备份：SQLite 一致性快照 + 文件目录打包，保留最近 N 份。
#
# 用法（服务器上，root 或 cloudapi 用户）：
#   ./backup-cloudapi.sh [数据根目录] [备份目录] [保留份数]
# 默认：/opt/cloudapi  /opt/cloudapi-backups  14
#
# 配合 cloudapi-backup.service/.timer 每日执行（见同目录）。
# 恢复：停 cloudapi → 解包覆盖 data/ 与四个文件目录 → 起服务 → curl /health。
set -euo pipefail

DATA_ROOT="${1:-/opt/cloudapi}"
BACKUP_DIR="${2:-/opt/cloudapi-backups}"
KEEP="${3:-14}"
STAMP="$(date +%Y%m%d-%H%M%S)"
WORK="$(mktemp -d)"
trap 'rm -rf "${WORK}"' EXIT

mkdir -p "${BACKUP_DIR}"

# SQLite 用 .backup 做一致性快照（服务运行中也可执行，不锁库太久）；
# 没有 sqlite3 CLI 时退化为直接拷贝（停服窗口更稳，日志里会说明）。
if command -v sqlite3 >/dev/null 2>&1; then
  sqlite3 "${DATA_ROOT}/data/cloudapi.db" ".backup '${WORK}/cloudapi.db'"
else
  echo "警告：未找到 sqlite3，退化为文件拷贝（建议 apt install sqlite3）" >&2
  cp "${DATA_ROOT}/data/cloudapi.db" "${WORK}/cloudapi.db"
fi

# 文件目录：releases/backups/fixture-libraries/data（data 只取快照，不重复打包原库）
tar -czf "${BACKUP_DIR}/cloudapi-${STAMP}.tar.gz" \
  -C "${WORK}" cloudapi.db \
  -C "${DATA_ROOT}" releases backups fixture-libraries 2>/dev/null || \
tar -czf "${BACKUP_DIR}/cloudapi-${STAMP}.tar.gz" \
  -C "${WORK}" cloudapi.db \
  -C "${DATA_ROOT}" releases

# 只保留最近 KEEP 份
ls -1t "${BACKUP_DIR}"/cloudapi-*.tar.gz 2>/dev/null | tail -n "+$((KEEP + 1))" | \
  while read -r old; do rm -f "${old}"; done

echo "备份完成：${BACKUP_DIR}/cloudapi-${STAMP}.tar.gz"
