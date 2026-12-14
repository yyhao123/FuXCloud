<template>
  <div class="page" style="max-width: 480px;">
    <h1>后台登录</h1>
    <p style="color: #606266;">只有管理员能上传版本，登录后才能进版本管理页。</p>

    <el-alert v-if="error" :title="error" type="error" show-icon style="margin-bottom: 16px;" />

    <el-form label-width="80px" @submit.prevent="login">
      <el-form-item label="用户名">
        <el-input v-model="username" autocomplete="username" />
      </el-form-item>
      <el-form-item label="密码">
        <el-input v-model="password" type="password" show-password autocomplete="current-password" @keyup.enter="login" />
      </el-form-item>
      <el-form-item>
        <el-button type="primary" :loading="loading" @click="login">登录</el-button>
      </el-form-item>
    </el-form>

    <el-alert
      title="本地开发默认账号是 admin / admin123，仅限开发环境。生产环境必须先在服务器上配好管理员密码哈希，否则登录接口会返回 503。"
      type="info"
      show-icon
    />
  </div>
</template>

<script setup lang="ts">
import { ref } from 'vue'
import { useRouter } from 'vue-router'
import { releasesApi } from '../api/releases'

const router = useRouter()
const username = ref('admin')
const password = ref('')
const loading = ref(false)
const error = ref('')

async function login() {
  if (!username.value || !password.value) {
    error.value = '请填写用户名和密码。'
    return
  }
  loading.value = true
  error.value = ''
  try {
    await releasesApi.adminLogin(username.value, password.value)
    // 登录后落到后台仪表盘，不是直接到上传页。
    await router.push('/admin/dashboard')
  } catch (e) {
    error.value = e instanceof Error ? e.message : '登录失败。'
  } finally {
    loading.value = false
  }
}
</script>
