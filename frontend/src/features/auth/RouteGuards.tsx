import { Navigate, Outlet, useLocation } from 'react-router-dom'
import { Skeleton } from '@/components/ui/skeleton'
import { useAuth } from './AuthProvider'

function FullPageLoader() {
  return (
    <div className="grid min-h-screen place-items-center" role="status" aria-label="Loading">
      <Skeleton className="h-10 w-48" />
    </div>
  )
}

/** Blocks anonymous visitors; remembers where they were headed. Server-side authorization still applies. */
export function ProtectedRoute() {
  const { status } = useAuth()
  const location = useLocation()
  if (status === 'loading') return <FullPageLoader />
  if (status === 'anonymous') return <Navigate to="/login" replace state={{ from: location.pathname + location.search }} />
  return <Outlet />
}

/** Login/register pages bounce signed-in users into the app. */
export function PublicOnlyRoute() {
  const { status } = useAuth()
  const location = useLocation()
  if (status === 'loading') return <FullPageLoader />
  // Back to where they were headed before signing in (for example an emailed invitation link).
  if (status === 'authenticated') return <Navigate to={(location.state as { from?: string } | null)?.from ?? '/dashboard'} replace />
  return <Outlet />
}
