import QRCode from 'qrcode'
import { receiptUrl } from './receiptUrl'
import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http as mock, HttpResponse } from 'msw'
import { Route, Routes } from 'react-router'
import { ReceiptPage } from '@/pages/ReceiptPage'
import { renderWithProviders } from '@/test/render'
import { API, server } from '@/test/server'
import type { Receipt } from './types'

const receipt: Receipt = {
  paymentId: 'pay-42',
  receiptNo: '0020000042',
  amount: 125000,
  receivedAt: '2026-12-10T14:05:00+06:00',
  recordedAt: '2026-12-10T14:06:00+06:00',
  dueAfter: 7300,
  status: 'Active',
  studentId: 's-1',
  studentName: 'Rahim Uddin',
  registrationNo: '0012600001',
  programName: 'HSC 2027',
  branchId: 'b-2',
  branchName: 'Uttara',
  branchCode: '002',
}

function renderReceipt(response: () => Response) {
  server.use(mock.get(`${API}/payments/:id`, response))
  return renderWithProviders(
    <Routes>
      <Route path="/receipts/:paymentId" element={<ReceiptPage />} />
    </Routes>,
    { route: '/receipts/pay-42' },
  )
}

describe('Printable receipt', () => {
  it('shows student, program, amount, receipt number, branch and Dhaka time', async () => {
    renderReceipt(() => HttpResponse.json(receipt))

    const article = await screen.findByRole('article', { name: 'Money receipt' })
    expect(article).toHaveTextContent('Receipt no.0020000042')
    expect(article).toHaveTextContent('Received10 Dec 2026, 02:05 pm (Dhaka time)')
    expect(article).toHaveTextContent('StudentRahim Uddin')
    expect(article).toHaveTextContent('Registration no.0012600001')
    expect(article).toHaveTextContent('ProgramHSC 2027')
    expect(article).toHaveTextContent('BranchUttara (002)')
    expect(article).toHaveTextContent(
      'Amount receivedTaka one lakh twenty-five thousand only৳ 1,25,000',
    )
    expect(article).toHaveTextContent('Due after this payment৳ 7,300')
    expect(screen.getByRole('link', { name: '← Back to Rahim Uddin' })).toHaveAttribute(
      'href',
      '/students/s-1',
    )
  })

  it('prints the payment method, transaction id and the named cashier', async () => {
    renderReceipt(() =>
      HttpResponse.json({
        ...receipt,
        method: 'Nagad',
        transactionId: 'NG77X1',
        cashierName: 'Salma Akter',
      }),
    )

    expect(await screen.findByText('NG77X1')).toBeInTheDocument()
    expect(screen.getByText('Nagad')).toBeInTheDocument()
    expect(screen.getByText(/Received by:/)).toHaveTextContent('Received by: Salma Akter')
  })

  it('prints a QR code that opens this receipt', async () => {
    renderReceipt(() => HttpResponse.json(receipt))

    const qr = await screen.findByRole('img', { name: `QR code for receipt ${receipt.receiptNo}` })
    expect(qr.getAttribute('src')).toMatch(/^data:image\/svg\+xml/)
    // What the code holds: this receipt's own page, so a scan shows the live record.
    const encoded = QRCode.create(receiptUrl(receipt.paymentId), { errorCorrectionLevel: 'M' })
    expect(
      new TextDecoder().decode(
        Uint8Array.from(encoded.segments.flatMap((s) => [...(s.data as Uint8Array)])),
      ),
    ).toBe(`${window.location.origin}/receipts/${receipt.paymentId}`)
  })

  it('marks a reversed receipt, which can still be reprinted', async () => {
    renderReceipt(() => HttpResponse.json({ ...receipt, status: 'Reversed' }))

    expect(await screen.findByRole('note')).toHaveTextContent(
      'This payment was reversed. The receipt number stays retired.',
    )
  })

  it('opens the print dialog', async () => {
    const print = vi.spyOn(window, 'print').mockImplementation(() => {})
    const user = userEvent.setup()
    renderReceipt(() => HttpResponse.json(receipt))

    await user.click(await screen.findByRole('button', { name: 'Print receipt' }))

    expect(print).toHaveBeenCalledOnce()
    print.mockRestore()
  })

  it('says so when the payment does not exist', async () => {
    renderReceipt(() =>
      HttpResponse.json(
        { status: 404, code: 'PAYMENT_NOT_FOUND', detail: 'Payment pay-42 was not found.' },
        { status: 404, headers: { 'Content-Type': 'application/problem+json' } },
      ),
    )

    expect(await screen.findByRole('alert')).toHaveTextContent('Payment pay-42 was not found.')
  })
})
