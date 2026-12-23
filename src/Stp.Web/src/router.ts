import { createRouter, createWebHistory, type RouteRecordRaw } from 'vue-router'
import AppShell from './components/AppShell.vue'
import { initTeamIdentity, teamIdentity } from './composables/useTeamIdentity'
import { useToast } from './composables/useToast'

declare module 'vue-router' {
  interface RouteMeta {
    /** Route chỉ dành cho quản trị viên (tài khoản nhóm role admin). */
    admin?: boolean
  }
}

const routes: RouteRecordRaw[] = [
  {
    path: '/',
    component: AppShell,
    children: [
      { path: 'bien-muc-nhanh', name: 'smart-entry', component: () => import('./entry/Workspace.vue'),
        meta: { title: 'Biên mục siêu tốc', subtitle: 'STP Smart Entry' } },
      {
        path: '',
        name: 'dashboard',
        component: () => import('./views/DashboardView.vue'),
        meta: { title: 'Tổng quan', subtitle: 'Tình hình kho hồ sơ và các job gần đây' },
      },
      {
        path: 'chuyen-doi',
        name: 'convert',
        component: () => import('./views/ConvertView.vue'),
        meta: {
          title: 'Chuyển đổi Excel',
          subtitle: 'Biến workbook gốc thành .xlsm có bộ công cụ in và macro',
        },
      },
      {
        path: 'gop-file',
        name: 'merge',
        component: () => import('./views/MergeView.vue'),
        meta: {
          title: 'Gộp nhiều file',
          subtitle: 'Hợp nhất các workbook cùng cấu trúc thành một file duy nhất',
        },
      },
      {
        path: 'trich-yeu',
        name: 'summary',
        component: () => import('./views/SummaryToolView.vue'),
        meta: {
          title: 'Bổ sung trích yếu',
          subtitle: 'Tích giấy tờ cần thêm vào ngoặc cuối rồi xuất lại đúng workbook gốc',
        },
      },
      {
        path: 'auto-tick',
        name: 'auto-tick',
        component: () => import('./views/AutoTickView.vue'),
        meta: {
          title: 'Tự động đánh dấu OneDrive',
          subtitle: 'Tự động đối soát trích yếu và đánh dấu tick trực tiếp trên OneDrive',
        },
      },
      {
        path: 'dong-bo',
        name: 'sync',
        component: () => import('./views/SyncView.vue'),
        meta: {
          title: 'Đồng bộ từ Excel',
          subtitle: 'Đưa dữ liệu sheet ML đã chỉnh sửa trở lại SQL Server',
        },
      },
      {
        path: 'kho',
        name: 'archive',
        component: () => import('./views/ArchiveView.vue'),
        meta: { title: 'Kho hồ sơ', subtitle: 'Tra cứu workbook và hồ sơ đã đồng bộ' },
      },
      {
        path: 'kho/:id',
        name: 'archive-detail',
        component: () => import('./views/ArchiveDetailView.vue'),
        meta: { title: 'Chi tiết kho', subtitle: 'Lọc hồ sơ theo năm, loại và nội dung' },
      },
      {
        path: 'ho-so/:id',
        name: 'dossier',
        component: () => import('./views/DossierView.vue'),
        meta: { title: 'Chi tiết hồ sơ', subtitle: 'Danh mục văn bản, toàn văn và ghi chú' },
      },
      {
        path: 'job/:id',
        name: 'job',
        component: () => import('./views/JobView.vue'),
        meta: { title: 'Tiến độ job', subtitle: 'Theo dõi xử lý, tải kết quả và xem nhật ký' },
      },
      {
        path: 'nang-cao',
        name: 'developer-embedded',
        component: () => import('./views/DeveloperView.vue'),
        props: { standalone: false },
        meta: {
          title: 'Không gian nâng cao',
          subtitle: 'Macro, job, đồng bộ và kiểm tra file dành cho kỹ thuật viên',
        },
      },
      {
        path: 'quan-ly',
        name: 'users',
        component: () => import('./views/UsersView.vue'),
        meta: {
          title: 'Quản lý tài khoản',
          subtitle: 'Tạo và quản lý tài khoản thành viên nhóm',
          admin: true,
        },
      },
      {
        path: 'ca-nhan',
        name: 'profile',
        component: () => import('./views/ProfileView.vue'),
        meta: {
          title: 'Trang cá nhân',
          subtitle: 'Thông tin tài khoản, thống kê hoạt động và thiết lập cá nhân',
        },
      },
      {
        path: 'nghi-trua',
        name: 'lunch-break',
        component: () => import('./views/LunchBreakView.vue'),
        meta: {
          title: 'Giờ nghỉ trưa (12:00 – 13:00)',
          subtitle: 'Khu vực nghỉ ngơi văn phòng, xả stress và bảo trì máy chủ',
        },
      },
      {
        path: 'giai-tri/:gameSlug?',
        name: 'games',
        component: () => import('./views/GamesView.vue'),
        meta: {
          title: '🌾 Giải trí Nông trại',
          subtitle: '4 mini-game pixel art thư giãn ấm áp giữa giờ làm việc',
        },
      },
    ],
  },
  {
    path: '/developer',
    name: 'developer',
    component: () => import('./views/DeveloperView.vue'),
    props: { standalone: true },
    meta: { title: 'STP Archive · Developer' },
  },
  {
    path: '/in/:id',
    name: 'print',
    component: () => import('./views/PrintView.vue'),
    meta: { title: 'Bản in hồ sơ' },
  },
  {
    path: '/in-hang-loat',
    name: 'print-batch',
    component: () => import('./views/PrintBatchView.vue'),
    meta: { title: 'In hàng loạt / Xuất PDF' },
  },
  {
    path: '/:pathMatch(.*)*',
    name: 'not-found',
    component: () => import('./views/NotFoundView.vue'),
    meta: { title: 'Không tìm thấy trang' },
  },
]

const router = createRouter({
  history: createWebHistory(),
  routes,
  scrollBehavior: () => ({ top: 0 }),
})

// Navigation guard: kiểm tra giờ nghỉ trưa (12h - 13h) và quyền admin
router.beforeEach(async (to) => {
  // 1. Kiểm tra khung giờ nghỉ trưa: 12:00:00 – 12:59:59 GMT+7
  try {
    const isBypass = sessionStorage.getItem('stp.lunch.bypass') === 'true'
    const isLunchHour = new Date().getHours() === 12
    // Trong giờ nghỉ trưa vẫn cho phép truy cập mục Giải trí (/giai-tri) để xả stress
    if (isLunchHour && !isBypass && to.path !== '/nghi-trua' && !to.path.startsWith('/giai-tri')) {
      const toast = useToast()
      toast.warning(
        'Giờ nghỉ trưa (12:00 – 13:00)',
        'Hệ thống đang tạm nghỉ ngơi & bảo trì. Tự động chuyển sang tab Nghỉ trưa!',
      )
      return { path: '/nghi-trua' }
    }
  } catch {}

  // 2. Route admin: kiểm tra quyền từ cookie phiên (không chặn route thường).
  if (!to.meta.admin) return true
  await initTeamIdentity()
  if (teamIdentity.value?.role !== 'admin') {
    return { name: 'dashboard' }
  }
  return true
})

export default router
