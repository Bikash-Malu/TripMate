export const DOCUMENT_CATEGORIES = ['Ticket', 'Booking', 'Insurance', 'Visa', 'Identity', 'Other'] as const
export type DocumentCategory = (typeof DOCUMENT_CATEGORIES)[number]

export interface TripDocument {
  id: string
  fileName: string
  category: DocumentCategory
  contentType: string
  sizeBytes: number
  uploadedById: string
  uploadedByName: string
  uploadedAtUtc: string
  canDelete: boolean
}

export interface Documents {
  tripId: string
  documents: TripDocument[]
  isOpen: boolean
  maxBytes: number
  maxDocuments: number
  allowedExtensions: string[]
}
