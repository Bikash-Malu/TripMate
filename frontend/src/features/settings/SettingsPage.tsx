import { Moon, Sun } from 'lucide-react'
import { Link } from 'react-router-dom'
import { PageHeader } from '@/components/common/PageHeader'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { useTheme } from '@/app/providers/ThemeProvider'

export function SettingsPage() {
  const { theme, toggle } = useTheme()
  return (
    <>
      <PageHeader title="Settings" description="Preferences for this device." />
      <div className="grid max-w-2xl gap-4">
        <Card>
          <CardHeader><CardTitle>Appearance</CardTitle></CardHeader>
          <CardContent className="flex items-center justify-between gap-4">
            <p className="text-sm text-muted-foreground">Currently using the {theme} theme.</p>
            <Button variant="outline" onClick={toggle}>
              {theme === 'dark' ? <Sun className="size-4" aria-hidden /> : <Moon className="size-4" aria-hidden />}
              Switch to {theme === 'dark' ? 'light' : 'dark'}
            </Button>
          </CardContent>
        </Card>
        <Card>
          <CardHeader><CardTitle>Account</CardTitle></CardHeader>
          <CardContent>
            <p className="text-sm text-muted-foreground">Name, contact details and preferred currency live in your <Link to="/profile" className="text-primary underline">profile</Link>.</p>
          </CardContent>
        </Card>
      </div>
    </>
  )
}
