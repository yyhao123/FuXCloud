import type { DeviceDto, HealthStatus, RootInfo, SystemInfo } from './types'

// 本地开发时这个值是空字符串，走 Vite 代理；
// 生产构建时取 .env.production 里的值，直接调线上 API。
export const apiBaseUrl = import.meta.env.VITE_API_BASE_URL as string | undefined

async function getJson<T>(path: string): Promise<T> {
  const response = await fetch(`${apiBaseUrl ?? ''}${path}`)
  if (!response.ok) {
    throw new Error(`${path} 请求失败：${response.status}`)
  }
  return (await response.json()) as T
}

export const api = {
  getRoot: () => getJson<RootInfo>('/'),
  getHealth: () => getJson<HealthStatus>('/health'),
  getSystemInfo: () => getJson<SystemInfo>('/api/system/info'),
  getDevices: () => getJson<DeviceDto[]>('/api/devices'),
}
