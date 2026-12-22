/** A Google Maps search link for a place. It needs no API key; Google resolves the text itself. */
export function googleMapsUrl(...parts: (string | null | undefined)[]): string {
  const query = parts.map((p) => p?.trim()).filter(Boolean).join(' ')
  return `https://www.google.com/maps/search/?api=1&query=${encodeURIComponent(query)}`
}
