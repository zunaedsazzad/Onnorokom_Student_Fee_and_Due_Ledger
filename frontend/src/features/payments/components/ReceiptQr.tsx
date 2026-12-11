import QRCode from 'qrcode'
import { useEffect, useState } from 'react'
import { useT } from '@/shared/i18n/lang'
import { receiptUrl } from '../receiptUrl'

/**
 * QR code linking to this receipt (EX-05), drawn as SVG so it prints sharp at any size. Level M
 * survives a crease or a smudge on a paper receipt. Nothing is shown until it is ready, and an
 * encoding failure just leaves it out: the receipt number is still printed beside it.
 */
export function ReceiptQr({ paymentId, receiptNo }: { paymentId: string; receiptNo: string }) {
  const [svg, setSvg] = useState<string | null>(null)
  const t = useT()

  useEffect(() => {
    let live = true
    QRCode.toString(receiptUrl(paymentId), {
      type: 'svg',
      errorCorrectionLevel: 'M',
      margin: 0,
      color: { dark: '#0e3b2a', light: '#ffffff' },
    })
      .then((markup) => live && setSvg(markup))
      .catch(() => live && setSvg(null))
    return () => {
      live = false
    }
  }, [paymentId])

  if (!svg) return null
  return (
    <img
      className="rc-qr"
      src={`data:image/svg+xml;charset=utf-8,${encodeURIComponent(svg)}`}
      alt={t('QR code for receipt {no}', { no: receiptNo })}
      width={76}
      height={76}
    />
  )
}
