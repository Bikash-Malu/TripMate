import type { DayLayout, Itinerary } from './types'

const toLayout = (it: Itinerary): DayLayout[] => it.days.map((d) => ({ dayId: d.id, itemIds: d.items.map((i) => i.id) }))

/** Moves an item one position within its day. Returns null if it cannot move that way. */
export function moveWithinDay(it: Itinerary, itemId: string, direction: -1 | 1): DayLayout[] | null {
  const layout = toLayout(it)
  const day = layout.find((d) => d.itemIds.includes(itemId))
  if (!day) return null
  const from = day.itemIds.indexOf(itemId)
  const to = from + direction
  if (to < 0 || to >= day.itemIds.length) return null
  const [moved] = day.itemIds.splice(from, 1)
  day.itemIds.splice(to, 0, moved!)
  return layout
}

/** Moves an item to the end of another day. */
export function moveToDay(it: Itinerary, itemId: string, targetDayId: string): DayLayout[] | null {
  const layout = toLayout(it)
  const source = layout.find((d) => d.itemIds.includes(itemId))
  const target = layout.find((d) => d.dayId === targetDayId)
  if (!source || !target || source === target) return null
  source.itemIds = source.itemIds.filter((id) => id !== itemId)
  target.itemIds.push(itemId)
  return layout
}
