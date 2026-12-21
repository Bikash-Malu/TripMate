import { Bell, LogOut, Menu, Moon, Sun } from 'lucide-react'
import { Link, useNavigate } from 'react-router-dom'
import { useQueryClient } from '@tanstack/react-query'
import { useTheme } from '@/app/providers/ThemeProvider'
import { Button } from '@/components/ui/button'
import { useAuth } from '@/features/auth/AuthProvider'
import { Avatar } from '@/components/ui/avatar'
import { useUnreadCount } from '@/features/notifications/useNotifications'

export function Header({ onMenu }: { onMenu: () => void }) {
  const { theme, toggle } = useTheme()
  const { user, logout } = useAuth()
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const unread = useUnreadCount(!!user).data ?? 0

  const signOut = async () => {
    await logout()
    queryClient.clear() // drop cached data belonging to the previous user
    void navigate('/login', { replace: true })
  }

  return (
    <header className="flex h-14 items-center gap-1 border-b border-border bg-card px-2 sm:gap-2 sm:px-4">
      <Button variant="ghost" size="icon" className="lg:hidden" aria-label="Open menu" onClick={onMenu}>
        <Menu className="size-5" />
      </Button>
      <div className="flex-1" />
      <Button variant="ghost" size="icon" aria-label="Toggle theme" onClick={toggle}>
        {theme === 'dark' ? <Sun className="size-5" /> : <Moon className="size-5" />}
      </Button>
      <Link to="/notifications" aria-label={unread > 0 ? `Notifications, ${unread} unread` : 'Notifications'}
        className="relative inline-flex size-10 items-center justify-center rounded-lg hover:bg-muted">
        <Bell className="size-5" />
        {unread > 0 && (
          <span aria-hidden className="absolute right-1 top-1 grid min-w-4 place-items-center rounded-full bg-primary px-1 text-[10px] font-semibold leading-4 text-primary-foreground">
            {unread > 99 ? '99+' : unread}</span>
        )}
      </Link>
      {user && (
        <Link to="/profile" className="flex items-center gap-2 rounded-lg px-2 py-1 text-sm font-medium hover:bg-muted">
          <Avatar user={user} className="size-8 text-xs" />
          <span className="hidden sm:block">{user.firstName} {user.lastName}</span>
        </Link>
      )}
      <Button variant="ghost" size="sm" aria-label="Sign out" onClick={() => void signOut()}>
        <LogOut className="size-4" aria-hidden /> <span className="hidden sm:inline">Sign out</span>
      </Button>
    </header>
  )
}
