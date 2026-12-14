import { createRouter, createWebHistory } from 'vue-router'
import AdminLoginView from '../views/AdminLoginView.vue'
import AdminDashboardView from '../views/admin/AdminDashboardView.vue'
import CustomerListView from '../views/admin/CustomerListView.vue'
import AdminLayout from '../layouts/AdminLayout.vue'
import DashboardView from '../views/DashboardView.vue'
import DevicesView from '../views/DevicesView.vue'
import DownloadView from '../views/DownloadView.vue'
import ReleaseListView from '../views/admin/ReleaseListView.vue'
import ReleaseUploadView from '../views/admin/ReleaseUploadView.vue'
import SupportListView from '../views/admin/SupportListView.vue'
import SystemView from '../views/SystemView.vue'
import { getAdminToken } from '../api/releases'

const router = createRouter({
  history: createWebHistory(),
  routes: [
    { path: '/', name: 'dashboard', component: DashboardView },
    { path: '/devices', name: 'devices', component: DevicesView },
    { path: '/system', name: 'system', component: SystemView },
    { path: '/download', name: 'download', component: DownloadView },
    // 登录页在后台壳子外面，是单独的全屏页。
    { path: '/admin/login', name: 'admin-login', component: AdminLoginView },
    // 后台壳子：顶部蓝条 + 左边菜单 + 中间内容，进 /admin 默认跳到仪表盘，
    // 不再一进后台就直接是上传页。
    {
      path: '/admin',
      component: AdminLayout,
      redirect: '/admin/dashboard',
      children: [
        {
          path: 'dashboard',
          name: 'admin-dashboard',
          component: AdminDashboardView,
          meta: { breadcrumb: ['首页', '仪表盘'] },
        },
        {
          path: 'releases',
          name: 'admin-releases',
          component: ReleaseListView,
          meta: { breadcrumb: ['版本管理', '版本列表'] },
        },
        {
          path: 'releases/upload',
          name: 'admin-release-upload',
          component: ReleaseUploadView,
          meta: { breadcrumb: ['版本管理', '上传新版本'] },
        },
        {
          path: 'customers',
          name: 'admin-customers',
          component: CustomerListView,
          meta: { breadcrumb: ['客户管理', '客户信息维护'] },
        },
        {
          path: 'system',
          name: 'admin-system',
          component: SystemView,
          meta: { breadcrumb: ['系统管理', '系统信息'] },
        },
        {
          path: 'support-links',
          name: 'admin-support-links',
          component: SupportListView,
          meta: { breadcrumb: ['Spark 管理', '技术支持管理'] },
        },
      ],
    },
    // 未知路径回到首页，避免白屏。
    { path: '/:pathMatch(.*)*', redirect: '/' },
  ],
})

// 后台守卫：进 /admin（除了登录页）先看有没有 token，没有就跳登录。
// token 过没过期由接口的 401 判断，页面里收到 401 时同样会清 token 跳登录。
router.beforeEach((to) => {
  if (to.path.startsWith('/admin') && to.path !== '/admin/login' && !getAdminToken()) {
    return '/admin/login'
  }
  return true
})

export default router
