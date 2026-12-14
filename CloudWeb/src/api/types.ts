// 后端 JSON 字段是 camelCase，这里保持一致。
export interface DeviceDto {
  id: number
  name: string
  type: string
  online: boolean
}

export interface HealthStatus {
  status: string
  timestamp: string
}

export interface SystemInfo {
  application: string
  framework: string
  os: string
  architecture: string
  uptimeSeconds: number
}

export interface RootInfo {
  name: string
  version: string
  message: string
}
