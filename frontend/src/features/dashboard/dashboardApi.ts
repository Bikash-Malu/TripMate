import { apiClient, unwrap } from '@/services/apiClient'
import type { DashboardStatistics, DashboardSummary, RecentActivity } from './types'

export const dashboardApi = {
  summary: () => unwrap<DashboardSummary>(apiClient.get('/dashboard/summary')),
  statistics: () => unwrap<DashboardStatistics>(apiClient.get('/dashboard/statistics')),
  recentActivity: () => unwrap<RecentActivity[]>(apiClient.get('/dashboard/recent-activity')),
}
