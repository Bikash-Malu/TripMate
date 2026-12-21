import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { ToastProvider, useToast } from './toast'

function Trigger() {
  const toast = useToast()
  return (
    <>
      <button onClick={() => toast.success('Saved!')}>ok</button>
      <button onClick={() => toast.error('Broke')}>bad</button>
    </>
  )
}

describe('toast', () => {
  it('announces success politely and errors assertively, and can be dismissed', async () => {
    render(<ToastProvider><Trigger /></ToastProvider>)
    await userEvent.click(screen.getByText('ok'))
    expect(screen.getByRole('status')).toHaveTextContent('Saved!')
    await userEvent.click(screen.getByText('bad'))
    expect(screen.getByRole('alert')).toHaveTextContent('Broke')
    await userEvent.click(screen.getAllByRole('button', { name: 'Dismiss' })[0]!)
    expect(screen.queryByText('Saved!')).not.toBeInTheDocument()
  })
})
