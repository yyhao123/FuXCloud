<template>
  <!-- 后台路由（/admin/*）走自己的壳子 AdminLayout，不套公开页的顶栏，
       否则会出现两个顶栏。公开页继续用下面这个浅色顶栏。 -->
  <router-view v-if="isAdmin" />
  <el-container v-else style="min-height: 100vh">
    <el-header style="display: flex; align-items: center; justify-content: space-between; border-bottom: 1px solid #e5e7eb;">
      <div>
        <strong>CloudWeb</strong>
        <span style="color: #909399; margin-left: 8px;">CloudApi 前端</span>
      </div>
      <el-space>
        <router-link to="/">首页</router-link>
        <router-link to="/devices">设备</router-link>
        <router-link to="/system">系统信息</router-link>
        <router-link to="/download">下载</router-link>
        <router-link to="/admin">后台管理</router-link>
      </el-space>
    </el-header>
    <el-main>
      <router-view />
    </el-main>
    <el-footer style="text-align: center; color: #909399;">
      数据来自 CloudApi · 本地开发走 Vite 代理，线上走 VITE_API_BASE_URL
    </el-footer>
  </el-container>
</template>

<script setup lang="ts">
import { computed } from 'vue'
import { useRoute } from 'vue-router'

const route = useRoute()
const isAdmin = computed(() => route.path.startsWith('/admin'))
</script>
