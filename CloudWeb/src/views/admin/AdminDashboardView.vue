<template>
  <div style="max-width: 1200px; margin: 0 auto;">
    <h1 style="margin-top: 0;">仪表盘</h1>
    <p style="color: #606266;">后台首页：先看一眼版本和后端状态，再决定去列表还是上传。</p>

    <el-alert v-if="error" :title="error" type="error" show-icon style="margin-bottom: 16px;" />

    <el-row :gutter="16">
      <el-col :xs="24" :sm="12" :md="6">
        <el-card>
          <template #header>最新发布版本</template>
          <div v-if="latestPublished">
            <strong>{{ latestPublished.app }} {{ latestPublished.version }}</strong>
            <div style="color: #909399; margin-top: 8px;">{{ latestPublished.platform }} · {{ latestPublished.channel }}</div>
          </div>
          <div v-else>暂无已发布版本</div>
        </el-card>
      </el-col>
      <el-col :xs="24" :sm="12" :md="6">
        <el-card>
          <template #header>版本数量</template>
          <div>已发布 {{ publishedCount }} 个 · 草稿 {{ draftCount }} 个</div>
          <div style="color: #909399; margin-top: 8px;">共 {{ list.length }} 个版本</div>
        </el-card>
      </el-col>
      <el-col :xs="24" :sm="12" :md="6">
        <el-card>
          <template #header>后端状态</template>
          <div v-if="health">
            <el-tag :type="health.status === 'ok' ? 'success' : 'danger'">{{ health.status }}</el-tag>
          </div>
          <div v-else>暂无数据</div>
        </el-card>
      </el-col>
      <el-col :xs="24" :sm="12" :md="6">
        <el-card>
          <template #header>系统</template>
          <div v-if="system">{{ system.framework }} · {{ system.os }} · {{ system.architecture }}</div>
          <div v-else>暂无数据</div>
          <div v-if="system" style="color: #909399; margin-top: 8px;">运行时长：{{ system.uptimeSeconds }} 秒</div>
        </el-card>
      </el-col>
    </el-row>

    <div class="toolbar" style="margin-top: 16px;">
      <el-button type="primary" @click="goUpload">上传新版本</el-button>
      <el-button @click="goList">版本列表</el-button>
      <el-button @click="openDownload">公开下载页</el-button>
      <el-button :loading="loading" @click="load">刷新</el-button>
    </div>

    <el-card style="margin-top: 16px;">
      <template #header>最近版本</template>
      <el-table :data="recent" border stripe style="width: 100%;">
        <el-table-column prop="version" label="版本" width="110" />
        <el-table-column prop="platform" label="平台" width="130" />
        <el-table-column prop="channel" label="渠道" width="90" />
        <el-table-column label="状态" width="110">
          <template #default="scope">
            <el-tag :type="scope.row.isPublished ? 'success' : 'info'">
              {{ scope.row.isPublished ? '已发布' : '草稿' }}
            </el-tag>
          </template>
        </el-table-column>
        <el-table-column label="大小" width="110">
          <template #default="scope">{{ formatFileSize(scope.row.fileSize) }}</template>
        </el-table-column>
        <el-table-column label="创建时间">
          <template #default="scope">{{ new Date(scope.row.createdAt).toLocaleString() }}</template>
        </el-table-column>
      </el-table>
    </el-card>
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import { api } from '../../api/client'
import type { HealthStatus, SystemInfo } from '../../api/types'
import { clearAdminToken, formatFileSize, releasesApi, type ReleaseDto } from '../../api/releases'

const router = useRouter()
const loading = ref(false)
const error = ref('')
const list = ref<ReleaseDto[]>([])
const health = ref<HealthStatus | null>(null)
const system = ref<SystemInfo | null>(null)

const publishedCount = computed(() => list.value.filter((r) => r.isPublished).length)
const draftCount = computed(() => list.value.filter((r) => !r.isPublished).length)
const recent = computed(() => list.value.slice(0, 5))
const latestPublished = computed(() => list.value.find((r) => r.isPublished) ?? null)

function goLogin() {
  clearAdminToken()
  void router.push('/admin/login')
}

async function load() {
  loading.value = true
  error.value = ''
  try {
    const [releases, h, s] = await Promise.all([
      releasesApi.adminList(),
      api.getHealth(),
      api.getSystemInfo(),
    ])
    list.value = releases
    health.value = h
    system.value = s
  } catch (e) {
    const message = e instanceof Error ? e.message : '加载失败。'
    if (message.includes('401')) {
      goLogin()
      return
    }
    error.value = message
  } finally {
    loading.value = false
  }
}

function goUpload() {
  void router.push('/admin/releases/upload')
}

function goList() {
  void router.push('/admin/releases')
}

function openDownload() {
  window.open('/download', '_blank')
}

onMounted(load)
</script>
