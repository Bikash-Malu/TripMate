import { AlertTriangle } from 'lucide-react'
import { Button } from '@/components/ui/button'

interface Props { message?: string; onRetry?: () => void }

export function ErrorState({ message = 'Something went wrong.', onRetry }: Props) {
  return (
    <div role="alert" className="flex flex-col items-center gap-3 rounded-lg border border-destructive/30 p-10 text-center">
      <AlertTriangle className="size-8 text-destructive" aria-hidden />
      <p className="text-sm">{message}</p>
      {onRetry && <Button variant="outline" onClick={onRetry}>Try again</Button>}
    </div>
  )
}
