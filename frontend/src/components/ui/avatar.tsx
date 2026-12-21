import { useQuery } from '@tanstack/react-query'
import { authApi } from '@/features/auth/authApi'
import type { User } from '@/features/auth/types'
import { cn } from '@/lib/utils'

/** The signed-in user's photo as an object URL, or undefined while loading / when there is none. */
export function useAvatarUrl(user: Pick<User, 'id' | 'photoUpdatedAtUtc'> | null) {
  const photoVersion = user?.photoUpdatedAtUtc ?? null
  const query = useQuery({
    queryKey: ['avatar', user?.id, photoVersion],
    queryFn: async () => URL.createObjectURL(await authApi.photo()),
    enabled: !!photoVersion,
    staleTime: Infinity,
    retry: false,
  })
  return photoVersion ? query.data : undefined
}

const initials = (u: Pick<User, 'firstName' | 'lastName'>) => `${u.firstName[0] ?? ''}${u.lastName[0] ?? ''}`.toUpperCase() || '?'

/** A round profile picture; falls back to the person's initials. Size comes from `className` (size-* and text-*). */
export function Avatar({ user, className }: { user: User; className?: string }) {
  const url = useAvatarUrl(user)
  return (
    <span
      className={cn('inline-grid size-10 shrink-0 place-items-center overflow-hidden rounded-full bg-primary/15 text-sm font-semibold text-primary', className)}
      role="img" aria-label={`${user.firstName} ${user.lastName}`}
    >
      {url ? <img src={url} alt="" className="size-full object-cover" /> : initials(user)}
    </span>
  )
}
