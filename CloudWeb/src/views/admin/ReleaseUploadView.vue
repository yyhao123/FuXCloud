<template>
  <div style="max-width: 800px; margin: 0 auto;">
    <h1 style="margin-top: 0;">上传新版本</h1>

    <el-alert v-if="error" :title="error" type="error" show-icon style="margin-bottom: 16px;" closable @close="error = ''" />

    <el-card>
      <el-form label-width="110px">
        <el-form-item label="产品">
          <el-select v-model="product" style="width: 100%;" @change="onProductChange">
            <el-option label="Spark（舞台特效控制台等）" value="spark" />
            <el-option label="时光 Shiguang（宣传网站下载）" value="shiguang" />
          </el-select>
        </el-form-item>
        <el-form-item label="应用名">
          <el-input v-model="appName" placeholder="例如：AvaloniaApp，必须和客户端检查时用的一致" />
        </el-form-item>
        <el-form-item label="版本号">
          <el-input v-model="version" placeholder="例如：1.2.0" />
        </el-form-item>
        <el-form-item label="平台">
          <el-select v-model="platform" style="width: 100%;">
            <el-option label="windows-x64" value="windows-x64" />
            <el-option label="android（时光 APK）" value="android" />
            <el-option label="windows-arm64（以后支持）" value="windows-arm64" disabled />
            <el-option label="macos-x64（以后支持）" value="macos-x64" disabled />
            <el-option label="macos-arm64（以后支持）" value="macos-arm64" disabled />
            <el-option label="linux-x64（以后支持）" value="linux-x64" disabled />
            <el-option label="linux-arm64（以后支持）" value="linux-arm64" disabled />
          </el-select>
        </el-form-item>
        <el-form-item label="渠道">
          <el-select v-model="channel" style="width: 100%;">
            <el-option label="stable（正式版）" value="stable" />
            <el-option label="beta（测试版）" value="beta" />
          </el-select>
        </el-form-item>
        <el-form-item label="更新说明">
          <el-input v-model="releaseNotes" type="textarea" :rows="3" placeholder="这次更新了什么，客户端弹窗里会显示" />
        </el-form-item>
        <el-form-item label="更新日志">
          <el-input v-model="changelog" type="textarea" :rows="4" placeholder="官网更新日志页展示的面向用户说明；留空则用上面的更新说明" />
        </el-form-item>
        <el-form-item label="安装包">
          <input type="file" accept=".exe,.msi,.zip,.apk" @change="onFileChange" />
          <div style="color: #909399;">支持 .exe、.msi、.zip、.apk，单个文件上限 500 MB。</div>
        </el-form-item>
        <el-form-item>
          <el-checkbox v-model="isMandatory">强制更新（手动流程里只是弹窗更醒目，不会强制拦截使用）</el-checkbox>
        </el-form-item>
        <el-form-item>
          <el-checkbox v-model="isPublished">立即发布（不勾选就是草稿，客户端查不到，需要时再点发布）</el-checkbox>
        </el-form-item>
        <el-form-item>
          <el-button type="primary" :loading="uploading" :disabled="!selectedFile" @click="upload">
            {{ uploading ? `上传中 ${uploadProgress}%` : '上传' }}
          </el-button>
          <el-button @click="goList">返回列表</el-button>
          <el-progress v-if="uploading" :percentage="uploadProgress" style="width: 100%; margin-top: 8px;" />
        </el-form-item>
      </el-form>
    </el-card>
  </div>
</template>

<script setup lang="ts">
import { ref } from 'vue'
import { useRouter } from 'vue-router'
import { ElMessage } from 'element-plus'
import { clearAdminToken, formatFileSize, releasesApi } from '../../api/releases'

const router = useRouter()
const product = ref('spark')
const appName = ref('AvaloniaApp')
const version = ref('')
const platform = ref('windows-x64')
const channel = ref('stable')
const releaseNotes = ref('')
const changelog = ref('')
const isMandatory = ref(false)
const isPublished = ref(true)
const selectedFile = ref<File | null>(null)
const uploading = ref(false)
const uploadProgress = ref(0)
const error = ref('')

function goLogin() {
  clearAdminToken()
  void router.push('/admin/login')
}

// 切产品时给常用默认值，仍可手改：时光默认应用名 Shiguang + Android。
function onProductChange(value: string) {
  if (value === 'shiguang') {
    appName.value = 'Shiguang'
    platform.value = 'android'
  } else {
    appName.value = 'AvaloniaApp'
    platform.value = 'windows-x64'
  }
}

function goList() {
  void router.push('/admin/releases')
}

function onFileChange(event: Event) {
  const input = event.target as HTMLInputElement
  selectedFile.value = input.files && input.files.length > 0 ? input.files[0] : null
}

async function upload() {
  if (!selectedFile.value) {
    error.value = '请先选择安装包文件。'
    return
  }
  if (!appName.value.trim() || !version.value.trim()) {
    error.value = '请填写应用名和版本号。'
    return
  }
  uploading.value = true
  uploadProgress.value = 0
  error.value = ''
  try {
    const form = new FormData()
    form.append('product', product.value)
    form.append('app', appName.value.trim())
    form.append('version', version.value.trim())
    form.append('platform', platform.value)
    form.append('channel', channel.value)
    form.append('releaseNotes', releaseNotes.value)
    form.append('changelog', changelog.value)
    form.append('isMandatory', String(isMandatory.value))
    form.append('isPublished', String(isPublished.value))
    form.append('file', selectedFile.value)
    const created = await releasesApi.adminUpload(form, (percent) => {
      uploadProgress.value = percent
    })
    ElMessage.success(`上传成功：${created.app} ${created.version}，大小 ${formatFileSize(created.fileSize)}。`)
    void router.push('/admin/releases')
  } catch (e) {
    const message = e instanceof Error ? e.message : '上传失败。'
    if (message.includes('401')) {
      goLogin()
      return
    }
    error.value = message
  } finally {
    uploading.value = false
  }
}
</script>
