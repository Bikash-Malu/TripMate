import { useState } from 'react'
import { cn } from '@/lib/utils'
import { usePlaceImage } from './usePlaces'

interface Props {
  /** What to look up, for example "Hawa Mahal Jaipur". */
  query: string
  className?: string
}

/** A small picture of a place with a credit. Renders nothing while loading, when none is found, or if the image fails to load. */
export function PlaceImage({ query, className }: Props) {
  const { data } = usePlaceImage(query)
  const [failed, setFailed] = useState(false)
  if (!data || failed) return null
  return (
    <a
      href={data.pageUrl ?? data.url} target="_blank" rel="noopener noreferrer"
      title={`${data.title} (photo from Wikipedia)`}
      className={cn('block shrink-0 overflow-hidden rounded-lg bg-muted', className)}
    >
      <img
        src={data.url} alt={data.title} loading="lazy" referrerPolicy="no-referrer"
        onError={() => setFailed(true)} className="size-full object-cover"
      />
    </a>
  )
}
