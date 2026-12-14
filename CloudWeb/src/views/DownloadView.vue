<template>
  <div class="page" style="max-width: 720px;">
    <h1>下载最新版</h1>
    <p style="color: #606266;">这里是手动下载页，不用等客户端弹窗也能直接下载。</p>

    <div class="toolbar">
      <el-input v-model="appName" placeholder="应用名" style="width: 220px;" />
      <el-select v-model="platform" style="width: 180px;">
        <el-option label="windows-x64" value="windows-x64" />
        <el-option label="windows-arm64（以后支持）" value="windows-arm64" disabled />
        <el-option label="macos-arm64（以后支持）" value="macos-arm64" disabled />
      </el-select>
      <el-button type="primary" :loading="loading" @click="load">查询最新版</el-button>
    </div>

    <el-alert v-if="error" :title="error" type="error" show-icon style="margin-bottom: 16px;" />

    <el-card v-if="latest">
      <template #header>
        {{ latest.app }} {{ latest.version }}
        <el-tag v-if="latest.isMandatory" type="warning" style="margin-left: 8px;">强制更新</el-tag>
      </template>
      <p style="white-space: pre-wrap;">{{ latest.releaseNotes || '暂无更新说明。' }}</p>
      <p>文件名：{{ latest.originalFileName }}</p>
      <p>大小：{{ formatFileSize(latest.fileSize) }}</p>
      <p style="word-break: break-all;">SHA256：{{ latest.sha256 }}</p>
      <el-button type="primary" @click="download">下载安装包</el-button>
      <p style="color: #909399; margin-top: 12px;">下载完成后请先退出当前程序，再运行安装包。</p>
    </el-card>
  </div>
</template>

<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { formatFileSize, fullDownloadUrl, releasesApi, type ReleaseDto } from '../api/releases'

const appName = ref('AvaloniaApp')
const platform = ref('windows-x64')
const loading = ref(false)
const error = ref('')
const latest = ref<ReleaseDto | null>(null)

async function load() {
  loading.value = true
  error.value = ''
  latest.value = null
  try {
    latest.value = await releasesApi.getLatest(appName.value.trim(), platform.value)
  } catch (e) {
    error.value = e instanceof Error ? e.message : '查询失败。'
  } finally {
    loading.value = false
  }
}

function download() {
  if (!latest.value) {
    return
  }
  window.open(fullDownloadUrl(latest.value), '_blank')
}

onMounted(load)
</script>
