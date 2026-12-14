<template>
  <div class="page">
    <h1>首页</h1>
    <p style="color: #606266;">这是 CloudApi 的前端首页，数据实时来自后端接口。</p>

    <div class="toolbar">
      <el-button type="primary" :loading="loading" @click="load">刷新</el-button>
      <router-link to="/devices">去设备列表 →</router-link>
      <router-link to="/system">去系统信息 →</router-link>
    </div>

    <el-alert v-if="error" :title="error" type="error" show-icon style="margin-bottom: 16px;" />

    <el-row :gutter="16">
      <el-col :span="8">
        <el-card>
          <template #header>健康检查</template>
          <div v-if="health">
            状态：
            <el-tag :type="health.status === 'ok' ? 'success' : 'danger'">{{ health.status }}</el-tag>
            <div style="color: #909399; margin-top: 8px;">{{ health.timestamp }}</div>
          </div>
          <div v-else>暂无数据</div>
        </el-card>
      </el-col>
      <el-col :span="8">
        <el-card>
          <template #header>系统</template>
          <div v-if="system">
            {{ system.framework }} · {{ system.os }} · {{ system.architecture }}
            <div style="color: #909399; margin-top: 8px;">运行时长：{{ system.uptimeSeconds }} 秒</div>
          </div>
          <div v-else>暂无数据</div>
        </el-card>
      </el-col>
      <el-col :span="8">
        <el-card>
          <template #header>设备</template>
          <div v-if="devices">
            共 {{ devices.length }} 台，在线 {{ onlineCount }} 台
          </div>
          <div v-else>暂无数据</div>
        </el-card>
      </el-col>
    </el-row>

    <el-card style="margin-top: 16px;">
      <template #header>原始接口（调试用）</template>
      <ul>
        <li><a :href="`${apiBaseUrl ?? ''}/health`" target="_blank" rel="noreferrer">/health</a></li>
        <li><a :href="`${apiBaseUrl ?? ''}/api/system/info`" target="_blank" rel="noreferrer">/api/system/info</a></li>
        <li><a :href="`${apiBaseUrl ?? ''}/api/devices`" target="_blank" rel="noreferrer">/api/devices</a></li>
      </ul>
      <div style="color: #909399;">本地开发时上面是相对地址，走 Vite 代理；线上构建时是 VITE_API_BASE_URL。</div>
    </el-card>
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { api, apiBaseUrl } from '../api/client'
import type { DeviceDto, HealthStatus, SystemInfo } from '../api/types'

const loading = ref(false)
const error = ref('')
const health = ref<HealthStatus | null>(null)
const system = ref<SystemInfo | null>(null)
const devices = ref<DeviceDto[] | null>(null)

const onlineCount = computed(() => devices.value?.filter((d) => d.online).length ?? 0)

async function load() {
  loading.value = true
  error.value = ''
  try {
    const [h, s, d] = await Promise.all([api.getHealth(), api.getSystemInfo(), api.getDevices()])
    health.value = h
    system.value = s
    devices.value = d
  } catch (e) {
    error.value = e instanceof Error ? e.message : '加载失败，请确认后端是否在运行'
  } finally {
    loading.value = false
  }
}

onMounted(load)
</script>
