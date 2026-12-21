import { Link } from 'react-router-dom'
import { EmptyState } from '@/components/common/EmptyState'
import { SearchX } from 'lucide-react'

export function NotFoundPage() {
  return (
    <EmptyState
      icon={SearchX}
      title="Page not found"
      action={<Link className="text-sm font-medium text-primary underline" to="/dashboard">Back to dashboard</Link>}
    />
  )
}
