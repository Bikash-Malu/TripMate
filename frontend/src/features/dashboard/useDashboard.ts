import { useQuery } from '@tanstack/react-query'
import { dashboardApi } from './dashboardApi'

export const dashboardKeys = {
  summary: ['dashboard', 'summary'] as const,
  statistics: ['dashboard', 'statistics'] as const,
  activity: ['dashboard', 'activity'] as const,
}

export function useDashboard() {
  const summary = useQuery({ queryKey: dashboardKeys.summary, queryFn: dashboardApi.summary })
  const statistics = useQuery({ queryKey: dashboardKeys.statistics, queryFn: dashboardApi.statistics })
  const activity = useQuery({ queryKey: dashboardKeys.activity, queryFn: dashboardApi.recentActivity })
  return {
    summary, statistics, activity,
    isLoading: summary.isLoading || statistics.isLoading || activity.isLoading,
    isError: summary.isError || statistics.isError || activity.isError,
    refetch: () => { void summary.refetch(); void statistics.refetch(); void activity.refetch() },
  }
}
