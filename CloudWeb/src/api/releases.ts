import { apiBaseUrl } from './client'

// 和后端 ReleaseDto 的 JSON 字段保持一致（camelCase）。
export interface ReleaseDto {
  id: number
  product: string
  app: string
  version: string
  platform: string
  channel: string
  releaseNotes: string
  changelog: string
  isMandatory: boolean
  isPublished: boolean
  originalFileName: string
  fileSize: number
  sha256: string
  downloadKind: string
  storeUrl: string | null
  downloadUrl: string
  createdAt: string
  publishedAt: string | null
}

const TOKEN_KEY = 'cloudweb_admin_token'

export function getAdminToken(): string | null {
  return localStorage.getItem(TOKEN_KEY)
}

export function setAdminToken(token: string): void {
  localStorage.setItem(TOKEN_KEY, token)
}

export function clearAdminToken(): void {
  localStorage.removeItem(TOKEN_KEY)
}

export function fullDownloadUrl(release: ReleaseDto): string {
  return `${apiBaseUrl ?? ''}${release.downloadUrl}`
}

export function formatFileSize(bytes: number): string {
  if (bytes < 1024) {
    return `${bytes} B`
  }
  if (bytes < 1024 * 1024) {
    return `${(bytes / 1024).toFixed(1)} KB`
  }
  return `${(bytes / 1024 / 1024).toFixed(1)} MB`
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

function authHeaders(): Record<string, string> {
  const token = getAdminToken()
  return token ? { Authorization: `Bearer ${token}` } : {}
}

export const releasesApi = {
  // 公开：客户端检查更新和下载页用，不需要登录。
  getLatest: (app: string, platform: string, channel = 'stable') =>
    fetchJson<ReleaseDto>(
      `/api/releases/latest?app=${encodeURIComponent(app)}&platform=${encodeURIComponent(platform)}&channel=${encodeURIComponent(channel)}`,
    ),

  // 管理：登录，成功后把 token 存到 localStorage。
  adminLogin: async (username: string, password: string): Promise<void> => {
    const body = (await fetchJson<{ token: string; expiresAt: string; username: string }>('/api/admin/login', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ username, password }),
    })) as { token: string }
    setAdminToken(body.token)
  },

  adminList: (app?: string, platform?: string, product?: string) => {
    const query = new URLSearchParams()
    if (product) {
      query.set('product', product)
    }
    if (app) {
      query.set('app', app)
    }
    if (platform) {
      query.set('platform', platform)
    }
    const suffix = query.toString() ? `?${query.toString()}` : ''
    return fetchJson<ReleaseDto[]>(`/api/admin/releases${suffix}`, { headers: authHeaders() })
  },

  // 管理：上传。用 XMLHttpRequest 是因为 fetch 拿不到上传进度，
  // 大安装包上传时没有进度条会让人以为卡死了。
  adminUpload: (form: FormData, onProgress: (percent: number) => void): Promise<ReleaseDto> =>
    new Promise((resolve, reject) => {
      const xhr = new XMLHttpRequest()
      xhr.open('POST', `${apiBaseUrl ?? ''}/api/admin/releases`)
      const token = getAdminToken()
      if (token) {
        xhr.setRequestHeader('Authorization', `Bearer ${token}`)
      }
      xhr.upload.onprogress = (event) => {
        if (event.lengthComputable) {
          onProgress(Math.round((event.loaded / event.total) * 100))
        }
      }
      xhr.onload = () => {
        if (xhr.status >= 200 && xhr.status < 300) {
          try {
            resolve(JSON.parse(xhr.responseText) as ReleaseDto)
          } catch {
            reject(new Error('上传成功但返回结果解析失败。'))
          }
          return
        }
        try {
          const body = JSON.parse(xhr.responseText) as { error?: string; title?: string }
          reject(new Error(body.error ?? body.title ?? `上传失败：${xhr.status}`))
        } catch {
          reject(new Error(`上传失败：${xhr.status}`))
        }
      }
      xhr.onerror = () => reject(new Error('上传失败，请检查网络和后端是否在运行。'))
      xhr.send(form)
    }),

  adminSetPublished: (id: number, isPublished: boolean) =>
    fetchJson<ReleaseDto>(`/api/admin/releases/${id}/publish`, {
      method: 'POST',
      headers: { ...authHeaders(), 'Content-Type': 'application/json' },
      body: JSON.stringify({ isPublished }),
    }),

  // 管理：编辑已上传版本的文案（官网更新日志 / 弹窗文案 / 产品归属）。
  adminUpdate: (id: number, body: { product?: string; releaseNotes?: string; changelog?: string }) =>
    fetchJson<ReleaseDto>(`/api/admin/releases/${id}`, {
      method: 'PATCH',
      headers: { ...authHeaders(), 'Content-Type': 'application/json' },
      body: JSON.stringify(body),
    }),

  adminDelete: (id: number) =>
    fetchJson<void>(`/api/admin/releases/${id}`, { method: 'DELETE', headers: authHeaders() }),
}
