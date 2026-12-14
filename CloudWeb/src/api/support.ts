import { apiBaseUrl } from './client'
import { getAdminToken } from './releases'

// 和后端 SupportLinkDto 的 JSON 字段保持一致（camelCase）。
// 注意：后端字段是 logUrl（历史拼写，实际是 Logo 图标地址），不是 logoUrl。
export interface SupportLinkDto {
  id: string
  platformName: string
  logUrl: string
  platformUrl: string
  sortIndex: number
  isPublished: boolean
}

export interface SupportLinkForm {
  platformName: string
  logUrl: string
  platformUrl: string
  sortIndex: number
  isPublished: boolean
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

export const supportApi = {
  list: () => fetchJson<SupportLinkDto[]>('/api/admin/support-links', { headers: authHeaders() }),

  create: (form: SupportLinkForm) =>
    fetchJson<SupportLinkDto>('/api/admin/support-links', {
      method: 'POST',
      headers: { ...authHeaders(), 'Content-Type': 'application/json' },
      body: JSON.stringify(form),
    }),

  update: (id: string, form: SupportLinkForm) =>
    fetchJson<SupportLinkDto>(`/api/admin/support-links/${id}`, {
      method: 'PUT',
      headers: { ...authHeaders(), 'Content-Type': 'application/json' },
      body: JSON.stringify(form),
    }),

  delete: (id: string) =>
    fetchJson<void>(`/api/admin/support-links/${id}`, { method: 'DELETE', headers: authHeaders() }),
}
