import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http } from 'msw'
import { detail, membersOf } from '@/features/trips/fixtures'
import { renderApp } from '@/tests/renderApp'
import { API, fail, ok, server, session } from '@/tests/server'
import type { Documents, TripDocument } from './types'

const doc = (over: Partial<TripDocument> = {}): TripDocument => ({
  id: 'd1', fileName: 'flight.pdf', category: 'Ticket', contentType: 'application/pdf', sizeBytes: 2048, uploadedById: 'u1',
  uploadedByName: 'Ann Lee', uploadedAtUtc: '2099-01-02T10:00:00Z', canDelete: true, ...over,
})
const docs = (over: Partial<Documents> = {}): Documents => ({
  tripId: 'trip-1', documents: [], isOpen: true, maxBytes: 10 * 1024 * 1024, maxDocuments: 50, allowedExtensions: ['.jpg', '.pdf', '.png', '.txt'], ...over,
})
const setup = (d: Documents) => server.use(
  http.post(`${API}/auth/refresh`, () => ok(session())),
  http.get(`${API}/trips/trip-1`, () => ok(detail())),
  http.get(`${API}/trips/trip-1/members`, () => ok(membersOf(detail()))),
  http.get(`${API}/trips/trip-1/documents`, () => ok(d)),
)

describe('documents page', () => {
  it('lists documents with type, size and who added them', async () => {
    setup(docs({ documents: [doc(), doc({ id: 'd2', fileName: 'hotel.png', category: 'Booking', sizeBytes: 3 * 1024 * 1024, canDelete: false })] }))
    renderApp('/trips/trip-1/documents')
    const list = await screen.findByRole('list', { name: 'Documents' })
    expect(within(list).getByText('flight.pdf')).toBeInTheDocument()
    expect(within(list).getByText(/Ticket · 2 KB · Ann Lee/)).toBeInTheDocument()
    expect(within(list).getByText(/Booking · 3\.0 MB/)).toBeInTheDocument()
    expect(within(list).getByRole('button', { name: 'Delete flight.pdf' })).toBeInTheDocument()
    expect(within(list).queryByRole('button', { name: 'Delete hotel.png' })).not.toBeInTheDocument()
  })

  it('explains when there are none', async () => {
    setup(docs())
    renderApp('/trips/trip-1/documents')
    expect(await screen.findByText(/No documents yet/)).toBeInTheDocument()
    expect(screen.getByText('0 of 50 used.', { exact: false })).toBeInTheDocument()
  })

  it('uploads the chosen file with its type', async () => {
    let received = ''
    setup(docs())
    server.use(http.post(`${API}/trips/trip-1/documents`, async ({ request }) => { received = await request.text(); return ok(docs({ documents: [doc()] })) }))
    renderApp('/trips/trip-1/documents')
    const user = userEvent.setup()
    await user.selectOptions(await screen.findByLabelText('Type'), 'Booking')
    await user.upload(screen.getByLabelText('File'), new File(['%PDF-1.4'], 'flight.pdf', { type: 'application/pdf' }))
    await user.click(screen.getByRole('button', { name: 'Upload' }))
    expect(await screen.findByText('Document added.')).toBeInTheDocument()
    expect(received).toMatch(/name="category"\r?\n\r?\nBooking/)
    expect(received).toContain('filename="flight.pdf"')
    expect(received).toContain('%PDF-1.4')
    expect(await screen.findByRole('list', { name: 'Documents' })).toBeInTheDocument()
  })

  it('refuses a disallowed or oversized file before sending anything', async () => {
    let calls = 0
    setup(docs({ maxBytes: 10 }))
    server.use(http.post(`${API}/trips/trip-1/documents`, () => { calls++; return ok(docs()) }))
    renderApp('/trips/trip-1/documents')
    const picker = await screen.findByLabelText('File')
    fireEvent.change(picker, { target: { files: [new File(['MZ'], 'run.exe')] } })
    expect(await screen.findByRole('alert')).toHaveTextContent('This kind of file is not allowed')
    expect(screen.getByRole('button', { name: 'Upload' })).toBeDisabled()
    fireEvent.change(picker, { target: { files: [new File(['x'.repeat(11)], 'big.txt')] } })
    expect(await screen.findByRole('alert')).toHaveTextContent('larger than 10 B')
    expect(screen.getByRole('button', { name: 'Upload' })).toBeDisabled()
    expect(calls).toBe(0)
  })

  it('shows the server’s reason when an upload is refused', async () => {
    setup(docs())
    server.use(http.post(`${API}/trips/trip-1/documents`, () => fail('business_rule_violation', "The file's contents do not match its type.", 422)))
    renderApp('/trips/trip-1/documents')
    await userEvent.setup().upload(await screen.findByLabelText('File'), new File(['hello'], 'fake.pdf'))
    await userEvent.setup().click(screen.getByRole('button', { name: 'Upload' }))
    expect(await screen.findByText(/do not match its type/)).toBeInTheDocument()
  })

  it('deletes a document', async () => {
    let list = [doc()]
    setup(docs())
    server.use(http.get(`${API}/trips/trip-1/documents`, () => ok(docs({ documents: list }))),
      http.delete(`${API}/trips/trip-1/documents/d1`, () => { list = []; return ok(docs()) }))
    renderApp('/trips/trip-1/documents')
    await userEvent.setup().click(await screen.findByRole('button', { name: 'Delete flight.pdf' }))
    expect(await screen.findByText('Document removed.')).toBeInTheDocument()
    expect(await screen.findByText(/No documents yet/)).toBeInTheDocument()
  })

  it('downloads through the API so the sign-in is sent', async () => {
    let auth: string | null = null
    const created: Blob[] = []
    URL.createObjectURL = (b: Blob | MediaSource) => { created.push(b as Blob); return 'blob:x' }
    URL.revokeObjectURL = () => {}
    setup(docs({ documents: [doc()] }))
    server.use(http.get(`${API}/trips/trip-1/documents/d1/download`, ({ request }) => { auth = request.headers.get('authorization'); return new Response('%PDF-1.4', { headers: { 'Content-Type': 'application/pdf' } }) }))
    renderApp('/trips/trip-1/documents')
    await userEvent.setup().click(await screen.findByRole('button', { name: 'Download flight.pdf' }))
    await waitFor(() => expect(created).toHaveLength(1))
    expect(auth).toBe('Bearer access-1')
  })

  it('is read-only on a closed trip', async () => {
    setup(docs({ isOpen: false, documents: [doc({ canDelete: false })] }))
    renderApp('/trips/trip-1/documents')
    expect(await screen.findByText(/trip is closed/)).toBeInTheDocument()
    expect(screen.queryByLabelText('File')).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Download flight.pdf' })).toBeInTheDocument()
  })

  it('says so when the trip is not found', async () => {
    server.use(http.post(`${API}/auth/refresh`, () => ok(session())), http.get(`${API}/trips/trip-1/documents`, () => fail('not_found', 'x', 404)),
      http.get(`${API}/trips/trip-1`, () => fail('not_found', 'x', 404)))
    renderApp('/trips/trip-1/documents')
    expect(await screen.findByText(/couldn't find this trip/)).toBeInTheDocument()
  })
})
