import { NavLink } from 'react-router-dom'
import { Plane } from 'lucide-react'
import { MAIN_NAV } from '@/constants/navigation'
import { cn } from '@/lib/utils'

export function Sidebar({ onNavigate }: { onNavigate?: () => void }) {
  return (
    <nav aria-label="Main" className="flex h-full flex-col gap-1 p-4">
      <div className="mb-6 flex items-center gap-2 px-2 text-lg font-semibold">
        <Plane className="size-5 text-primary" aria-hidden /> TripMate AI
      </div>
      {MAIN_NAV.map(({ to, label, icon: Icon }) => (
        <NavLink
          key={to}
          to={to}
          onClick={onNavigate}
          className={({ isActive }) =>
            cn(
              'flex items-center gap-3 rounded-lg px-3 py-2 text-sm font-medium text-muted-foreground hover:bg-muted',
              isActive && 'bg-muted text-foreground',
            )
          }
        >
          <Icon className="size-4" aria-hidden /> {label}
        </NavLink>
      ))}
    </nav>
  )
}
