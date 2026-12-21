import { Download, FileText, Trash2, Upload } from 'lucide-react'
import { useRef, useState, type FormEvent } from 'react'
import { Link, useParams } from 'react-router-dom'
import { ErrorState } from '@/components/common/ErrorState'
import { PageHeader } from '@/components/common/PageHeader'
import { Button, buttonVariants } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import { useToast } from '@/components/ui/toast'
import { formatDate, formatSize } from '@/lib/format'
import { toApiError } from '@/services/apiClient'
import { useTrip } from '@/features/trips/useTrips'
import { documentsApi } from './documentsApi'
import { DOCUMENT_CATEGORIES, type Documents } from './types'
import { useDocumentMutations, useDocuments } from './useDocuments'

/** Tickets, bookings and other files shared with everyone on a trip. */
export function DocumentsPage() {
  const { tripId = '' } = useParams()
  const trip = useTrip(tripId)
  const docs = useDocuments(tripId)
  const back = <Link to={`/trips/${tripId}`} className={buttonVariants({ variant: 'ghost', size: 'sm' })}>← Back to trip</Link>

  if (docs.isError) {
    const gone = ['not_found', 'forbidden'].includes(toApiError(docs.error).code)
    return (
      <div className="grid gap-4">
        <ErrorState message={gone ? "We couldn't find this trip, or you don't have access to it." : 'We could not load the documents.'}
          {...(gone ? {} : { onRetry: () => void docs.refetch() })} />
        <Link to="/trips" className={buttonVariants({ variant: 'outline' })}>Back to my trips</Link>
      </div>
    )
  }
  return (
    <>
      <PageHeader title="Documents" description={trip.data?.name ?? ' '} actions={back} />
      {!docs.data
        ? <div role="status" aria-label="Loading documents" className="grid gap-4"><Skeleton className="h-40" /><Skeleton className="h-48" /></div>
        : <DocumentsBody tripId={tripId} data={docs.data} />}
    </>
  )
}

function DocumentsBody({ tripId, data }: { tripId: string; data: Documents }) {
  const toast = useToast()
  const { upload, remove } = useDocumentMutations(tripId)
  const input = useRef<HTMLInputElement>(null)
  const [file, setFile] = useState<File | null>(null)
  const [category, setCategory] = useState<string>('Ticket')
  const [problem, setProblem] = useState<string | null>(null)
  const [downloading, setDownloading] = useState<string | null>(null)

  const choose = (f: File | null) => {
    setFile(f)
    if (!f) return setProblem(null)
    const ext = f.name.includes('.') ? f.name.slice(f.name.lastIndexOf('.')).toLowerCase() : ''
    if (!data.allowedExtensions.includes(ext)) setProblem(`This kind of file is not allowed. Allowed: ${data.allowedExtensions.join(', ')}.`)
    else if (f.size === 0) setProblem('The file is empty.')
    else if (f.size > data.maxBytes) setProblem(`The file is larger than ${formatSize(data.maxBytes)}.`)
    else setProblem(null)
  }

  const submit = (e: FormEvent) => {
    e.preventDefault()
    if (!file || problem) return
    upload.mutate({ file, category }, {
      onSuccess: () => { toast.success('Document added.'); setFile(null); if (input.current) input.current.value = '' },
      onError: (err) => toast.error(toApiError(err).message),
    })
  }

  const save = async (id: string, name: string) => {
    setDownloading(id)
    try {
      const url = URL.createObjectURL(await documentsApi.download(tripId, id))
      const a = document.createElement('a')
      a.href = url
      a.download = name
      a.click()
      URL.revokeObjectURL(url)
    } catch (err) { toast.error(toApiError(err).message) } finally { setDownloading(null) }
  }

  return (
    <div className="grid gap-4 lg:grid-cols-[minmax(0,1fr)_20rem]">
      <Card>
        <CardHeader><CardTitle>Shared documents</CardTitle></CardHeader>
        <CardContent className="text-sm">
          {data.documents.length === 0
            ? <p className="text-muted-foreground">No documents yet. Add tickets, bookings or insurance so everyone on the trip can find them.</p>
            : (
              <ul className="divide-y divide-border" aria-label="Documents">
                {data.documents.map((d) => (
                  <li key={d.id} className="flex items-center gap-3 py-3">
                    <FileText className="size-5 shrink-0 text-muted-foreground" aria-hidden />
                    <div className="min-w-0 flex-1">
                      <p className="truncate font-medium">{d.fileName}</p>
                      <p className="text-xs text-muted-foreground">{d.category} · {formatSize(d.sizeBytes)} · {d.uploadedByName} · {formatDate(d.uploadedAtUtc)}</p>
                    </div>
                    <Button size="sm" variant="ghost" aria-label={`Download ${d.fileName}`} disabled={downloading === d.id} onClick={() => void save(d.id, d.fileName)}>
                      <Download className="size-4" aria-hidden /></Button>
                    {d.canDelete && (
                      <Button size="sm" variant="ghost" aria-label={`Delete ${d.fileName}`} disabled={remove.isPending}
                        onClick={() => remove.mutate(d.id, { onSuccess: () => toast.success('Document removed.'), onError: (err) => toast.error(toApiError(err).message) })}>
                        <Trash2 className="size-4" aria-hidden /></Button>
                    )}
                  </li>
                ))}
              </ul>
            )}
        </CardContent>
      </Card>

      <Card>
        <CardHeader><CardTitle>Add a document</CardTitle></CardHeader>
        <CardContent className="text-sm">
          {!data.isOpen ? <p className="text-muted-foreground">This trip is closed, so documents can no longer be added or removed.</p> : (
            <form onSubmit={submit} className="grid gap-3" noValidate>
              <div className="grid gap-1.5">
                <label htmlFor="doc-file" className="font-medium">File</label>
                <input id="doc-file" ref={input} type="file" accept={data.allowedExtensions.join(',')} onChange={(e) => choose(e.target.files?.[0] ?? null)}
                  aria-describedby="doc-hint" className="text-sm file:mr-3 file:rounded-md file:border file:border-input file:bg-background file:px-3 file:py-1.5" />
                <p id="doc-hint" className="text-xs text-muted-foreground">Up to {formatSize(data.maxBytes)}. {data.allowedExtensions.join(', ')}.</p>
                {problem && <p role="alert" className="text-xs text-destructive">{problem}</p>}
              </div>
              <div className="grid gap-1.5">
                <label htmlFor="doc-category" className="font-medium">Type</label>
                <select id="doc-category" value={category} onChange={(e) => setCategory(e.target.value)} className="h-9 rounded-md border border-input bg-background px-2">
                  {DOCUMENT_CATEGORIES.map((c) => <option key={c}>{c}</option>)}
                </select>
              </div>
              <div>
                <Button type="submit" size="sm" disabled={!file || !!problem || upload.isPending}>
                  <Upload className="size-4" aria-hidden /> {upload.isPending ? 'Uploading…' : 'Upload'}</Button>
              </div>
              <p className="text-xs text-muted-foreground">Everyone on this trip can see and download what you add. {data.documents.length} of {data.maxDocuments} used.</p>
            </form>
          )}
        </CardContent>
      </Card>
    </div>
  )
}
