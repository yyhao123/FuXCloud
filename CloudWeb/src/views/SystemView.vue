<template>
  <div class="page">
    <h1>系统信息</h1>

    <div class="toolbar">
      <el-button type="primary" :loading="loading" @click="load">刷新</el-button>
    </div>

    <el-alert v-if="error" :title="error" type="error" show-icon style="margin-bottom: 16px;" />

    <el-descriptions v-if="system" :column="1" border>
      <el-descriptions-item label="应用">{{ system.application }}</el-descriptions-item>
      <el-descriptions-item label="框架">{{ system.framework }}</el-descriptions-item>
      <el-descriptions-item label="操作系统">{{ system.os }}</el-descriptions-item>
      <el-descriptions-item label="架构">{{ system.architecture }}</el-descriptions-item>
      <el-descriptions-item label="运行时长">{{ system.uptimeSeconds }} 秒</el-descriptions-item>
    </el-descriptions>

    <el-card style="margin-top: 16px;">
      <template #header>原始 JSON</template>
      <pre class="json">{{ system ? JSON.stringify(system, null, 2) : '暂无数据' }}</pre>
    </el-card>
  </div>
</template>

<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { api } from '../api/client'
import type { SystemInfo } from '../api/types'

const loading = ref(false)
const error = ref('')
const system = ref<SystemInfo | null>(null)

async function load() {
  loading.value = true
  error.value = ''
  try {
    system.value = await api.getSystemInfo()
  } catch (e) {
    error.value = e instanceof Error ? e.message : '加载失败，请确认后端是否在运行'
  } finally {
    loading.value = false
  }
}

onMounted(load)
</script>
