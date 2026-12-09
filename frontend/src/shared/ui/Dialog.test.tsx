import { fireEvent, render, screen } from '@testing-library/react'
import { Dialog } from './Dialog'

describe('Dialog', () => {
  it('renders its content only while open', () => {
    const { rerender } = render(
      <Dialog open={false} title="Reverse receipt 0010000042?" onClose={() => {}}>
        body
      </Dialog>,
    )
    expect(screen.queryByText('Reverse receipt 0010000042?')).not.toBeInTheDocument()

    rerender(
      <Dialog open title="Reverse receipt 0010000042?" onClose={() => {}}>
        body
      </Dialog>,
    )
    expect(screen.getByRole('heading', { name: 'Reverse receipt 0010000042?' })).toBeInTheDocument()
  })

  it('asks the parent to close on Escape instead of closing itself', () => {
    const onClose = vi.fn()
    render(
      <Dialog open title="Confirm" onClose={onClose}>
        body
      </Dialog>,
    )

    fireEvent(
      screen.getByText('body').closest('dialog')!,
      new Event('cancel', { cancelable: true }),
    )

    expect(onClose).toHaveBeenCalledOnce()
  })
})
