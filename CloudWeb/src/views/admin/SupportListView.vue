<template>
  <div style="max-width: 1400px; margin: 0 auto;">
    <h1 style="margin-top: 0;">技术支持管理</h1>
    <p style="color: #606266;">这里加的是客户端技术支持列表里显示的平台入口（官网、抖音、B站等），客户端按排序从小到大显示。图标地址填的是 Logo 图标的绝对地址，后端字段叫 logUrl，不要写成 logoUrl。</p>

    <el-alert v-if="error" :title="error" type="error" show-icon style="margin-bottom: 16px;" closable @close="error = ''" />
    <el-alert v-if="success" :title="success" type="success" show-icon style="margin-bottom: 16px;" closable @close="success = ''" />

    <div class="toolbar">
      <el-button type="primary" @click="openCreate">+ 新增</el-button>
      <el-button :loading="loading" @click="load">刷新</el-button>
    </div>

    <el-table :data="list" border stripe style="width: 100%;">
      <el-table-column label="#" width="60">
        <template #default="scope">{{ scope.$index + 1 }}</template>
      </el-table-column>
      <el-table-column prop="platformName" label="平台名称" width="160" />
      <el-table-column label="图标" width="90">
        <template #default="scope">
          <img :src="scope.row.logUrl" alt="" style="width: 40px; height: 40px; object-fit: contain;" />
        </template>
      </el-table-column>
      <el-table-column prop="logUrl" label="图标地址" min-width="220" />
      <el-table-column prop="platformUrl" label="平台地址" min-width="220">
        <template #default="scope">
          <a :href="scope.row.platformUrl" target="_blank" rel="noopener">{{ scope.row.platformUrl }}</a>
        </template>
      </el-table-column>
      <el-table-column prop="sortIndex" label="排序" width="90" />
      <el-table-column label="状态" width="90">
        <template #default="scope">
          <el-tag :type="scope.row.isPublished ? 'success' : 'info'">
            {{ scope.row.isPublished ? '已发布' : '未发布' }}
          </el-tag>
        </template>
      </el-table-column>
      <el-table-column label="操作" width="180" fixed="right">
        <template #default="scope">
          <el-button type="primary" link @click="openEdit(scope.row)">编辑</el-button>
          <el-button type="danger" link @click="remove(scope.row)">删除</el-button>
        </template>
      </el-table-column>
    </el-table>

    <el-dialog v-model="showForm" :title="editing ? '编辑技术支持' : '新增技术支持'" width="560px">
      <el-form label-width="110px">
        <el-form-item label="平台名称">
          <el-input v-model="form.platformName" placeholder="例如：官方网站" />
        </el-form-item>
        <el-form-item label="图标地址">
          <el-input v-model="form.logUrl" placeholder="https:// 开头的图标图片地址" />
        </el-form-item>
        <el-form-item label="平台地址">
          <el-input v-model="form.platformUrl" placeholder="点击后打开的地址" />
        </el-form-item>
        <el-form-item label="排序">
          <el-input-number v-model="form.sortIndex" :min="0" style="width: 100%;" />
        </el-form-item>
        <el-form-item label="是否发布">
          <el-switch v-model="form.isPublished" />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="showForm = false">取消</el-button>
        <el-button type="primary" :loading="saving" @click="saveForm">保存</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { ElMessageBox } from 'element-plus'
import { supportApi, type SupportLinkDto, type SupportLinkForm } from '../../api/support'

const list = ref<SupportLinkDto[]>([])
const loading = ref(false)
const saving = ref(false)
const error = ref('')
const success = ref('')
const showForm = ref(false)
const editing = ref<SupportLinkDto | null>(null)
const form = ref<SupportLinkForm>({
  platformName: '',
  logUrl: '',
  platformUrl: '',
  sortIndex: 0,
  isPublished: true,
})

async function load() {
  loading.value = true
  error.value = ''
  try {
    list.value = await supportApi.list()
  } catch (e) {
    error.value = e instanceof Error ? e.message : '加载失败。'
  } finally {
    loading.value = false
  }
}

function openCreate() {
  editing.value = null
  form.value = { platformName: '', logUrl: '', platformUrl: '', sortIndex: 0, isPublished: true }
  showForm.value = true
}

function openEdit(row: SupportLinkDto) {
  editing.value = row
  form.value = {
    platformName: row.platformName,
    logUrl: row.logUrl,
    platformUrl: row.platformUrl,
    sortIndex: row.sortIndex,
    isPublished: row.isPublished,
  }
  showForm.value = true
}

async function saveForm() {
  if (!form.value.platformName.trim() || !form.value.logUrl.trim() || !form.value.platformUrl.trim()) {
    error.value = '平台名称、图标地址、平台地址都不能为空。'
    return
  }
  saving.value = true
  error.value = ''
  try {
    if (editing.value) {
      await supportApi.update(editing.value.id, form.value)
      success.value = '已保存。'
    } else {
      await supportApi.create(form.value)
      success.value = '已新增。'
    }
    showForm.value = false
    await load()
  } catch (e) {
    error.value = e instanceof Error ? e.message : '保存失败。'
  } finally {
    saving.value = false
  }
}

async function remove(row: SupportLinkDto) {
  try {
    await ElMessageBox.confirm(`确定删除「${row.platformName}」吗？客户端列表里将不再显示它。`, '删除确认', {
      confirmButtonText: '删除',
      cancelButtonText: '取消',
      type: 'warning',
    })
  } catch {
    return
  }
  try {
    await supportApi.delete(row.id)
    success.value = '已删除。'
    await load()
  } catch (e) {
    error.value = e instanceof Error ? e.message : '删除失败。'
  }
}

onMounted(load)
</script>

<style scoped>
.toolbar {
  display: flex;
  gap: 8px;
  margin-bottom: 16px;
}
</style>
