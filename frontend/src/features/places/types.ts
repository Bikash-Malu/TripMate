export interface PlaceSuggestion {
  name: string
  label: string
  country: string | null
  latitude: number
  longitude: number
}

export interface PlaceImage {
  url: string
  title: string
  pageUrl: string | null
}
