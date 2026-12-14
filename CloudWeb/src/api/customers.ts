import { apiBaseUrl } from './client'
import { getAdminToken } from './releases'

// 和后端 CustomerDto 的 JSON 字段保持一致（camelCase），不含密码哈希。
export interface CustomerDto {
  id: number
  username: string
  companyName: string
  country: string
  jobTitle: string
  phone: string
  authStartDate: string | null
  authEndDate: string | null
  status: string
  source: string
  groupName: string
  lastLoginAt: string | null
  createdAt: string
  updatedAt: string
}

export interface CustomerPagedResult {
  items: CustomerDto[]
  total: number
  page: number
  pageSize: number
}

export interface CustomerFilters {
  username: string
  company: string
  country: string
  status: string
}

export interface CustomerForm {
  username: string
  password: string
  companyName: string
  country: string
  jobTitle: string
  phone: string
  authStartDate: string
  authEndDate: string
  groupName: string
}

function authHeaders(): Record<string, string> {
  const token = getAdminToken()
  return token ? { Authorization: `Bearer ${token}` } : {}
}

async function readError(response: Response): Promise<string> {
  try {
    const body = (await response.json()) as { error?: string; title?: string }
    return body.error ?? body.title ?? `请求失败：${response.status}`
  } catch {
    return `请求失败：${response.status}`
  }
}

async function fetchJson<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await fetch(`${apiBaseUrl ?? ''}${path}`, init)
  if (!response.ok) {
    throw new Error(await readError(response))
  }
  if (response.status === 204) {
    return undefined as T
  }
  return (await response.json()) as T
}

export const customersApi = {
  list: (filters: CustomerFilters, page: number, pageSize: number) => {
    const query = new URLSearchParams()
    if (filters.username) {
      query.set('username', filters.username)
    }
    if (filters.company) {
      query.set('company', filters.company)
    }
    if (filters.country) {
      query.set('country', filters.country)
    }
    if (filters.status) {
      query.set('status', filters.status)
    }
    query.set('page', String(page))
    query.set('pageSize', String(pageSize))
    return fetchJson<CustomerPagedResult>(`/api/admin/customers/?${query.toString()}`, { headers: authHeaders() })
  },

  create: (form: CustomerForm) =>
    fetchJson<CustomerDto>('/api/admin/customers/', {
      method: 'POST',
      headers: { ...authHeaders(), 'Content-Type': 'application/json' },
      body: JSON.stringify({
        username: form.username,
        password: form.password,
        companyName: form.companyName,
        country: form.country,
        jobTitle: form.jobTitle,
        phone: form.phone,
        authStartDate: form.authStartDate || null,
        authEndDate: form.authEndDate || null,
        groupName: form.groupName,
      }),
    }),

  update: (id: number, form: Omit<CustomerForm, 'username' | 'password'>) =>
    fetchJson<CustomerDto>(`/api/admin/customers/${id}`, {
      method: 'PUT',
      headers: { ...authHeaders(), 'Content-Type': 'application/json' },
      body: JSON.stringify({
        companyName: form.companyName,
        country: form.country,
        jobTitle: form.jobTitle,
        phone: form.phone,
        authStartDate: form.authStartDate || null,
        authEndDate: form.authEndDate || null,
        groupName: form.groupName,
      }),
    }),

  resetPassword: (id: number, newPassword: string) =>
    fetchJson<void>(`/api/admin/customers/${id}/reset-password`, {
      method: 'POST',
      headers: { ...authHeaders(), 'Content-Type': 'application/json' },
      body: JSON.stringify({ newPassword }),
    }),

  setStatus: (id: number, status: string) =>
    fetchJson<CustomerDto>(`/api/admin/customers/${id}/status`, {
      method: 'POST',
      headers: { ...authHeaders(), 'Content-Type': 'application/json' },
      body: JSON.stringify({ status }),
    }),

  // 导出：用 fetch 拿 blob，再触发浏览器下载，文件名用后端给的那个。
  exportCsv: async (filters: CustomerFilters): Promise<void> => {
    const query = new URLSearchParams()
    if (filters.username) {
      query.set('username', filters.username)
    }
    if (filters.company) {
      query.set('company', filters.company)
    }
    if (filters.country) {
      query.set('country', filters.country)
    }
    if (filters.status) {
      query.set('status', filters.status)
    }
    const suffix = query.toString() ? `?${query.toString()}` : ''
    const response = await fetch(`${apiBaseUrl ?? ''}/api/admin/customers/export${suffix}`, { headers: authHeaders() })
    if (!response.ok) {
      throw new Error(await readError(response))
    }
    const blob = await response.blob()
    const disposition = response.headers.get('Content-Disposition') ?? ''
    const match = /filename[^;=\n]*=((['"]).*?\2|[^;\n]*)/.exec(disposition)
    const fileName = match ? match[1].replace(/['"]/g, '') : 'customers.csv'
    const url = URL.createObjectURL(blob)
    const link = document.createElement('a')
    link.href = url
    link.download = fileName
    link.click()
    URL.revokeObjectURL(url)
  },
}
