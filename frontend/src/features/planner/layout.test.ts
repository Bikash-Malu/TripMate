import { itinerary } from './fixtures'
import { moveToDay, moveWithinDay } from './layout'

describe('layout helpers', () => {
  const plan = itinerary()

  it('moves an item down within its day', () => {
    expect(moveWithinDay(plan, 'a', 1)).toEqual([
      { dayId: 'day-1', itemIds: ['b', 'a'] },
      { dayId: 'day-2', itemIds: ['c', 'd'] },
    ])
  })

  it('moves an item up within its day', () => {
    expect(moveWithinDay(plan, 'd', -1)?.[1]).toEqual({ dayId: 'day-2', itemIds: ['d', 'c'] })
  })

  it('refuses to move past the ends or move an unknown item', () => {
    expect(moveWithinDay(plan, 'a', -1)).toBeNull()
    expect(moveWithinDay(plan, 'd', 1)).toBeNull()
    expect(moveWithinDay(plan, 'zzz', 1)).toBeNull()
  })

  it('moves an item to the end of another day, keeping every item exactly once', () => {
    const layout = moveToDay(plan, 'a', 'day-2')!
    expect(layout).toEqual([
      { dayId: 'day-1', itemIds: ['b'] },
      { dayId: 'day-2', itemIds: ['c', 'd', 'a'] },
    ])
  })

  it('ignores moves to the same or an unknown day', () => {
    expect(moveToDay(plan, 'a', 'day-1')).toBeNull()
    expect(moveToDay(plan, 'a', 'nope')).toBeNull()
  })

  it('does not mutate the cached itinerary', () => {
    const before = JSON.stringify(plan)
    moveToDay(plan, 'a', 'day-2'); moveWithinDay(plan, 'a', 1)
    expect(JSON.stringify(plan)).toBe(before)
  })
})
