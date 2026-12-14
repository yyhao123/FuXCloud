<template>
  <div style="max-width: 1400px; margin: 0 auto;">
    <h1 style="margin-top: 0;">客户信息维护</h1>
    <p style="color: #606266;">这里管的是 Avalonia 客户端的注册账号，不是网站登录账号。网站登录页只给管理员用。</p>

    <el-alert v-if="error" :title="error" type="error" show-icon style="margin-bottom: 16px;" closable @close="error = ''" />
    <el-alert v-if="success" :title="success" type="success" show-icon style="margin-bottom: 16px;" closable @close="success = ''" />

    <el-card style="margin-bottom: 16px;">
      <el-form inline>
        <el-form-item label="用户名">
          <el-input v-model="filters.username" placeholder="用户名" clearable />
        </el-form-item>
        <el-form-item label="公司名称">
          <el-input v-model="filters.company" placeholder="公司名称" clearable />
        </el-form-item>
        <el-form-item label="国家">
          <el-input v-model="filters.country" placeholder="国家" clearable />
        </el-form-item>
        <el-form-item>
          <el-button type="primary" :loading="loading" @click="search">查询</el-button>
          <el-button @click="resetFilters">重置</el-button>
        </el-form-item>
      </el-form>
    </el-card>

    <div class="toolbar">
      <el-button type="primary" @click="openCreate">+ 新增</el-button>
      <el-button :loading="exporting" @click="exportCsv">导出</el-button>
    </div>

    <el-table :data="list" border stripe style="width: 100%;">
      <el-table-column type="selection" width="55" />
      <el-table-column label="#" width="60">
        <template #default="scope">{{ (page - 1) * pageSize + scope.$index + 1 }}</template>
      </el-table-column>
      <el-table-column prop="username" label="用户名" min-width="180" />
      <el-table-column prop="country" label="国家" width="100" />
      <el-table-column prop="companyName" label="公司名称" min-width="160" />
      <el-table-column prop="jobTitle" label="职务" width="110" />
      <el-table-column prop="phone" label="电话" width="140" />
      <el-table-column prop="authStartDate" label="授权开始日期" width="130" />
      <el-table-column prop="authEndDate" label="授权结束日期" width="130" />
      <el-table-column label="状态" width="90">
        <template #default="scope">
          <el-tag :type="scope.row.status === 'Normal' ? 'success' : 'info'">
            {{ scope.row.status === 'Normal' ? '正常' : '禁用' }}
          </el-tag>
        </template>
      </el-table-column>
      <el-table-column label="最后登录时间" width="180">
        <template #default="scope">{{ scope.row.lastLoginAt ? new Date(scope.row.lastLoginAt).toLocaleString() : '从未登录' }}</template>
      </el-table-column>
      <el-table-column label="创建时间" width="180">
        <template #default="scope">{{ new Date(scope.row.createdAt).toLocaleString() }}</template>
      </el-table-column>
      <el-table-column label="操作" width="240" fixed="right">
        <template #default="scope">
          <el-button type="primary" link @click="openEdit(scope.row)">编辑</el-button>
          <el-button type="primary" link @click="openReset(scope.row)">重置密码</el-button>
          <el-button type="primary" link @click="toggleStatus(scope.row)">
            {{ scope.row.status === 'Normal' ? '禁用' : '启用' }}
          </el-button>
        </template>
      </el-table-column>
    </el-table>

    <div style="display: flex; justify-content: flex-end; margin-top: 16px;">
      <el-pagination
        v-model:current-page="page"
        v-model:page-size="pageSize"
        :total="total"
        :page-sizes="[10, 20, 50]"
        layout="total, prev, pager, next, sizes"
        @current-change="load"
        @size-change="onSizeChange"
      />
    </div>

    <el-dialog v-model="showForm" :title="editing ? '编辑客户' : '新增客户'" width="560px">
      <el-form label-width="110px">
        <el-form-item label="用户名">
          <el-input v-model="form.username" placeholder="邮箱格式" :disabled="!!editing" />
        </el-form-item>
        <el-form-item v-if="!editing" label="初始密码">
          <el-input v-model="form.password" type="password" show-password placeholder="至少 8 位" />
        </el-form-item>
        <el-form-item label="公司名称">
          <el-input v-model="form.companyName" />
        </el-form-item>
        <el-form-item label="国家">
          <el-input v-model="form.country" placeholder="例如：中国" />
        </el-form-item>
        <el-form-item label="职务">
          <el-input v-model="form.jobTitle" />
        </el-form-item>
        <el-form-item label="电话">
          <el-input v-model="form.phone" />
        </el-form-item>
        <el-form-item label="授权开始日期">
          <el-date-picker v-model="form.authStartDate" type="date" value-format="YYYY-MM-DD" style="width: 100%;" />
        </el-form-item>
        <el-form-item label="授权结束日期">
          <el-date-picker v-model="form.authEndDate" type="date" value-format="YYYY-MM-DD" style="width: 100%;" />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="showForm = false">取消</el-button>
        <el-button type="primary" :loading="saving" @click="saveForm">保存</el-button>
      </template>
    </el-dialog>

    <el-dialog v-model="showReset" title="重置密码" width="480px">
      <el-form label-width="110px">
        <el-form-item label="新密码">
          <el-input v-model="resetPassword" type="password" show-password placeholder="至少 8 位" />
        </el-form-item>
        <el-form-item label="确认密码">
          <el-input v-model="resetConfirm" type="password" show-password placeholder="再输一次" />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="showReset = false">取消</el-button>
        <el-button type="primary" :loading="saving" @click="doReset">保存</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<script setup lang="ts">
import { onMounted, reactive, ref } from 'vue'
import { useRouter } from 'vue-router'
import { ElMessage, ElMessageBox } from 'element-plus'
import { clearAdminToken, getAdminToken } from '../../api/releases'
import { customersApi, type CustomerDto, type CustomerForm } from '../../api/customers'

const router = useRouter()
const filters = reactive({ username: '', company: '', country: '', status: '' })
const list = ref<CustomerDto[]>([])
const total = ref(0)
const page = ref(1)
const pageSize = ref(10)
const loading = ref(false)
const exporting = ref(false)
const saving = ref(false)
const error = ref('')
const success = ref('')
const showForm = ref(false)
const showReset = ref(false)
const editing = ref<CustomerDto | null>(null)
const resetting = ref<CustomerDto | null>(null)
const resetPassword = ref('')
const resetConfirm = ref('')

const emptyForm = (): CustomerForm => ({
  username: '',
  password: '',
  companyName: '',
  country: '',
  jobTitle: '',
  phone: '',
  authStartDate: '',
  authEndDate: '',
  groupName: '',
})
const form = reactive<CustomerForm>(emptyForm())

function goLogin() {
  clearAdminToken()
  void router.push('/admin/login')
}

function handleError(e: unknown) {
  const message = e instanceof Error ? e.message : '操作失败。'
  if (message.includes('401') || message.includes('403')) {
    goLogin()
    return
  }
  error.value = message
}

async function load() {
  loading.value = true
  error.value = ''
  try {
    const result = await customersApi.list(filters, page.value, pageSize.value)
    list.value = result.items
    total.value = result.total
    page.value = result.page
    pageSize.value = result.pageSize
  } catch (e) {
    handleError(e)
  } finally {
    loading.value = false
  }
}

function search() {
  page.value = 1
  void load()
}

function resetFilters() {
  filters.username = ''
  filters.company = ''
  filters.country = ''
  filters.status = ''
  page.value = 1
  void load()
}

function onSizeChange() {
  page.value = 1
  void load()
}

function openCreate() {
  editing.value = null
  Object.assign(form, emptyForm())
  showForm.value = true
}

function openEdit(row: CustomerDto) {
  editing.value = row
  Object.assign(form, {
    username: row.username,
    password: '',
    companyName: row.companyName,
    country: row.country,
    jobTitle: row.jobTitle,
    phone: row.phone,
    authStartDate: row.authStartDate ?? '',
    authEndDate: row.authEndDate ?? '',
    groupName: row.groupName,
  })
  showForm.value = true
}

async function saveForm() {
  if (!form.username.trim()) {
    error.value = '请填写用户名。'
    return
  }
  if (!editing.value && form.password.length < 8) {
    error.value = '初始密码至少 8 位。'
    return
  }
  saving.value = true
  error.value = ''
  try {
    if (editing.value) {
      await customersApi.update(editing.value.id, form)
      success.value = '保存成功。'
    } else {
      await customersApi.create(form)
      success.value = '新增成功。'
    }
    showForm.value = false
    await load()
  } catch (e) {
    handleError(e)
  } finally {
    saving.value = false
  }
}

function openReset(row: CustomerDto) {
  resetting.value = row
  resetPassword.value = ''
  resetConfirm.value = ''
  showReset.value = true
}

async function doReset() {
  if (!resetting.value) {
    return
  }
  if (resetPassword.value.length < 8) {
    error.value = '新密码至少 8 位。'
    return
  }
  if (resetPassword.value !== resetConfirm.value) {
    error.value = '两次输入的新密码不一致。'
    return
  }
  saving.value = true
  error.value = ''
  try {
    await customersApi.resetPassword(resetting.value.id, resetPassword.value)
    ElMessage.success('密码已重置。')
    showReset.value = false
  } catch (e) {
    handleError(e)
  } finally {
    saving.value = false
  }
}

async function toggleStatus(row: CustomerDto) {
  const target = row.status === 'Normal' ? 'Disabled' : 'Normal'
  const action = target === 'Disabled' ? '禁用' : '启用'
  try {
    await ElMessageBox.confirm(`确定${action} ${row.username} 吗？禁用后这个客户在客户端就登录不上了。`, `${action}客户`, {
      confirmButtonText: action,
      cancelButtonText: '取消',
      type: 'warning',
    })
  } catch {
    return
  }
  try {
    await customersApi.setStatus(row.id, target)
    await load()
  } catch (e) {
    handleError(e)
  }
}

async function exportCsv() {
  exporting.value = true
  error.value = ''
  try {
    await customersApi.exportCsv(filters)
  } catch (e) {
    handleError(e)
  } finally {
    exporting.value = false
  }
}

onMounted(() => {
  if (!getAdminToken()) {
    void router.push('/admin/login')
    return
  }
  void load()
})
</script>
