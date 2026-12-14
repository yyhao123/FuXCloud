<template>
  <div class="page">
    <h1>设备列表</h1>

    <div class="toolbar">
      <el-input v-model="search" placeholder="搜索设备名称或类型" clearable style="width: 300px;" />
      <el-button type="primary" :loading="loading" @click="load">刷新</el-button>
    </div>

    <el-alert v-if="error" :title="error" type="error" show-icon style="margin-bottom: 16px;" />

    <el-table :data="filtered" border stripe style="width: 100%;">
      <el-table-column prop="id" label="ID" width="80" />
      <el-table-column prop="name" label="名称" />
      <el-table-column prop="type" label="类型" />
      <el-table-column label="在线状态" width="120">
        <template #default="scope">
          <el-tag :type="scope.row.online ? 'success' : 'info'">
            {{ scope.row.online ? '在线' : '离线' }}
          </el-tag>
        </template>
      </el-table-column>
    </el-table>

    <el-alert title="注意：这里的在线状态目前是后端模拟数据，不代表真实设备连接状态。" type="info" show-icon style="margin-top: 16px;" />
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { api } from '../api/client'
import type { DeviceDto } from '../api/types'

const loading = ref(false)
const error = ref('')
const search = ref('')
const devices = ref<DeviceDto[]>([])

const filtered = computed(() => {
  const keyword = search.value.trim().toLowerCase()
  if (!keyword) {
    return devices.value
  }
  return devices.value.filter(
    (d) => d.name.toLowerCase().includes(keyword) || d.type.toLowerCase().includes(keyword),
  )
})

async function load() {
  loading.value = true
  error.value = ''
  try {
    devices.value = await api.getDevices()
  } catch (e) {
    error.value = e instanceof Error ? e.message : '加载失败，请确认后端是否在运行'
  } finally {
    loading.value = false
  }
}

onMounted(load)
</script>
