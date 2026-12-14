// 后台菜单配置：以后加一个模块，只要在这里加一行、路由里加一行、
// 再加一个页面文件，布局本身不用改。
export interface AdminMenuChild {
  title: string
  path: string
}

export interface AdminMenuItem {
  title: string
  icon: string
  path?: string
  external?: string
  children?: AdminMenuChild[]
}

export const adminMenu: AdminMenuItem[] = [
  { title: '仪表盘', icon: 'House', path: '/admin/dashboard' },
  {
    title: '版本管理',
    icon: 'Upload',
    children: [
      { title: '版本列表', path: '/admin/releases' },
      { title: '上传新版本', path: '/admin/releases/upload' },
    ],
  },
  {
    title: '客户管理',
    icon: 'User',
    children: [{ title: '客户信息维护', path: '/admin/customers' }],
  },
  {
    title: '系统管理',
    icon: 'Setting',
    children: [{ title: '系统信息', path: '/admin/system' }],
  },
  {
    title: 'Spark 管理',
    icon: 'Link',
    children: [{ title: '技术支持管理', path: '/admin/support-links' }],
  },
  // 公开下载页不在后台内容区里显示，而是在新标签页打开。
  { title: '公开下载页', icon: 'Download', external: '/download' },
]
