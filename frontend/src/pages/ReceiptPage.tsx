import { useParams } from 'react-router'
import { useReceipt } from '@/features/payments/api'
import { ReceiptView } from '@/features/payments/components/ReceiptView'
import { QueryState } from '@/shared/ui/QueryState'

export function ReceiptPage() {
  const { paymentId = '' } = useParams()
  const receipt = useReceipt(paymentId)
  return (
    <section>
      <QueryState query={receipt} loadingLabel="Loading receipt…">
        {(data) => <ReceiptView receipt={data} />}
      </QueryState>
    </section>
  )
}
