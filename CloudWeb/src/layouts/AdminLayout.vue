<template>
  <el-container style="min-height: 100vh;">
    <el-header
      style="background-color: #409eff; color: #fff; display: flex; align-items: center; justify-content: space-between; padding: 0 16px;"
    >
      <div style="display: flex; align-items: center; gap: 12px;">
        <el-button text style="color: #fff;" @click="isCollapse = !isCollapse">
          <el-icon size="20">
            <Fold v-if="!isCollapse" />
            <Expand v-else />
          </el-icon>
        </el-button>
        <strong style="font-size: 18px;">CloudWeb 后台管理</strong>
      </div>
      <div style="display: flex; align-items: center; gap: 12px;">
        <span>欢迎您，管理员</span>
        <el-button text style="color: #fff;" @click="logout">退出登录</el-button>
      </div>
    </el-header>

    <el-container>
      <el-aside :width="isCollapse ? '64px' : '200px'" style="border-right: 1px solid #e5e7eb; transition: width 0.2s;">
        <el-menu :default-active="activePath" :collapse="isCollapse" :collapse-transition="false" @select="onSelect">
          <template v-for="item in adminMenu" :key="item.title">
            <el-sub-menu v-if="item.children" :index="item.title">
              <template #title>
                <el-icon><component :is="iconComponent(item.icon)" /></el-icon>
                <span>{{ item.title }}</span>
              </template>
              <el-menu-item v-for="child in item.children" :key="child.path" :index="child.path">
                {{ child.title }}
              </el-menu-item>
            </el-sub-menu>
            <el-menu-item v-else-if="item.external" :index="`external:${item.external}`">
              <el-icon><component :is="iconComponent(item.icon)" /></el-icon>
              <template #title>{{ item.title }}</template>
            </el-menu-item>
            <el-menu-item v-else :index="item.path">
              <el-icon><component :is="iconComponent(item.icon)" /></el-icon>
              <template #title>{{ item.title }}</template>
            </el-menu-item>
          </template>
        </el-menu>
      </el-aside>

      <el-main style="background-color: #f5f7fa; padding: 20px;">
        <el-breadcrumb separator="/" style="margin-bottom: 16px;">
          <el-breadcrumb-item v-for="crumb in breadcrumb" :key="crumb">{{ crumb }}</el-breadcrumb-item>
        </el-breadcrumb>
        <router-view />
      </el-main>
    </el-container>
  </el-container>
</template>

<script setup lang="ts">
import { computed, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import type { Component } from 'vue'
import { Download, Expand, Fold, House, Link, Setting, Upload, User } from '@element-plus/icons-vue'
import { adminMenu } from './adminMenu'
import { clearAdminToken } from '../api/releases'

const route = useRoute()
const router = useRouter()
const isCollapse = ref(false)

const icons: Record<string, Component> = {
  House,
  Upload,
  Download,
  Setting,
  User,
  Link,
}

function iconComponent(name: string): Component {
  return icons[name] ?? House
}

const activePath = computed(() => route.path)

const breadcrumb = computed(() => {
  const meta = route.meta.breadcrumb as string[] | undefined
  if (meta && meta.length > 0) {
    return meta
  }
  return ['后台']
})

function onSelect(index: string) {
  if (index.startsWith('external:')) {
    window.open(index.slice('external:'.length), '_blank')
    return
  }
  void router.push(index)
}

function logout() {
  clearAdminToken()
  void router.push('/admin/login')
}
</script>
