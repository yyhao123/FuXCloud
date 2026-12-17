<template>
  <div style="max-width: 1200px; margin: 0 auto;">
    <h1 style="margin-top: 0;">版本列表</h1>

    <el-alert v-if="error" :title="error" type="error" show-icon style="margin-bottom: 16px;" closable @close="error = ''" />

    <div class="toolbar">
      <el-button type="primary" @click="goUpload">上传新版本</el-button>
      <el-button :loading="loading" @click="loadList">刷新列表</el-button>
      <el-select v-model="productFilter" style="width: 200px; margin-left: 12px;" @change="loadList">
        <el-option label="全部产品" value="" />
        <el-option label="Spark" value="spark" />
        <el-option label="时光 Shiguang" value="shiguang" />
      </el-select>
    </div>

    <el-table :data="list" border stripe style="width: 100%;">
      <el-table-column label="产品" width="100">
        <template #default="scope">
          <el-tag :type="scope.row.product === 'shiguang' ? 'warning' : 'info'">
            {{ scope.row.product === 'shiguang' ? '时光' : 'Spark' }}
          </el-tag>
        </template>
      </el-table-column>
      <el-table-column prop="app" label="应用" width="140" />
      <el-table-column prop="version" label="版本" width="110" />
      <el-table-column prop="platform" label="平台" width="130" />
      <el-table-column prop="channel" label="渠道" width="90" />
      <el-table-column prop="originalFileName" label="文件名" />
      <el-table-column label="大小" width="110">
        <template #default="scope">{{ formatFileSize(scope.row.fileSize) }}</template>
      </el-table-column>
      <el-table-column label="状态" width="180">
        <template #default="scope">
          <el-tag :type="scope.row.isPublished ? 'success' : 'info'">
            {{ scope.row.isPublished ? '已发布' : '草稿' }}
          </el-tag>
          <el-tag v-if="scope.row.isMandatory" type="warning" style="margin-left: 4px;">强制</el-tag>
        </template>
      </el-table-column>
      <el-table-column label="操作" width="380">
        <template #default="scope">
          <el-button size="small" @click="togglePublished(scope.row)">
            {{ scope.row.isPublished ? '下线' : '发布' }}
          </el-button>
          <el-button size="small" @click="copyLink(scope.row)">复制下载链接</el-button>
          <el-button size="small" @click="editChangelog(scope.row)">编辑日志</el-button>
          <el-button size="small" type="danger" @click="remove(scope.row)">删除</el-button>
        </template>
      </el-table-column>
    </el-table>
  </div>
</template>

<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import { ElMessage, ElMessageBox } from 'element-plus'
import { clearAdminToken, formatFileSize, fullDownloadUrl, getAdminToken, releasesApi, type ReleaseDto } from '../../api/releases'

const router = useRouter()
const loading = ref(false)
const error = ref('')
const list = ref<ReleaseDto[]>([])
const productFilter = ref('')

function goLogin() {
  clearAdminToken()
  void router.push('/admin/login')
}

function goUpload() {
  void router.push('/admin/releases/upload')
}

async function loadList() {
  loading.value = true
  error.value = ''
  try {
    list.value = await releasesApi.adminList(undefined, undefined, productFilter.value || undefined)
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

async function togglePublished(release: ReleaseDto) {
  try {
    await releasesApi.adminSetPublished(release.id, !release.isPublished)
    await loadList()
  } catch (e) {
    error.value = e instanceof Error ? e.message : '操作失败。'
  }
}

async function copyLink(release: ReleaseDto) {
  const url = fullDownloadUrl(release)
  try {
    await navigator.clipboard.writeText(url)
    ElMessage.success('下载链接已复制。')
  } catch {
    ElMessage.info(`下载链接：${url}`)
  }
}

async function editChangelog(release: ReleaseDto) {
  let value: string
  try {
    const result = await ElMessageBox.prompt(
      '官网更新日志页展示的面向用户说明（时光版本必填，Spark 可留空）。',
      `编辑更新日志：${release.app} ${release.version}`,
      {
        confirmButtonText: '保存',
        cancelButtonText: '取消',
        inputType: 'textarea',
        inputValue: release.changelog ?? '',
      },
    )
    value = result.value
  } catch {
    return
  }
  try {
    await releasesApi.adminUpdate(release.id, { changelog: value })
    ElMessage.success('更新日志已保存。')
    await loadList()
  } catch (e) {
    error.value = e instanceof Error ? e.message : '保存失败。'
  }
}

async function remove(release: ReleaseDto) {
  try {
    await ElMessageBox.confirm(
      `确定删除 ${release.app} ${release.version} 吗？数据库记录和安装包文件都会一起删除，客户端就再也查不到这个版本了。`,
      '删除版本',
      { confirmButtonText: '删除', cancelButtonText: '取消', type: 'warning' },
    )
  } catch {
    return
  }
  try {
    await releasesApi.adminDelete(release.id)
    await loadList()
  } catch (e) {
    error.value = e instanceof Error ? e.message : '删除失败。'
  }
}

onMounted(() => {
  if (!getAdminToken()) {
    void router.push('/admin/login')
    return
  }
  void loadList()
})
</script>
