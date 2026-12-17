// 版本数据接口：调 CloudApi 公开接口（产品维度 app=shiguang）。
// 数据纪律（视觉稿 §5.2/§9）：版本号、大小、SHA-256 全部来自接口，
// 前端不写死、不占位造数；请求 3 秒超时按失败态呈现。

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
  downloadUrl: string
  createdAt: string
  publishedAt: string | null
}

const apiBase = (import.meta.env.VITE_API_BASE_URL as string | undefined) ?? ''

export function downloadHref(release: ReleaseDto): string {
  return `${apiBase}${release.downloadUrl}`
}

/** 已发布的时光版本列表（新→旧）。失败抛错，调用方呈现诚实失败态。 */
export async function fetchShiguangReleases(): Promise<ReleaseDto[]> {
  const controller = new AbortController()
  const timer = setTimeout(() => controller.abort(), 3000)
  try {
    const response = await fetch(`${apiBase}/api/releases?app=shiguang`, {
      signal: controller.signal,
    })
    if (!response.ok) {
      throw new Error(`接口返回 ${response.status}`)
    }
    const data = (await response.json()) as ReleaseDto[]
    return Array.isArray(data) ? data : []
  } finally {
    clearTimeout(timer)
  }
}

export function formatFileSize(bytes: number): string {
  if (!bytes || bytes <= 0) return ''
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`
  return `${(bytes / 1024 / 1024).toFixed(1)} MB`
}

export function formatDate(iso: string | null): string {
  if (!iso) return ''
  const d = new Date(iso)
  if (Number.isNaN(d.getTime())) return ''
  const pad = (n: number) => String(n).padStart(2, '0')
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`
}

export function platformLabel(platform: string): string {
  if (platform === 'android') return 'Android'
  if (platform === 'windows-x64') return 'Windows'
  return platform
}
