/** The receipt's own page: scanning its QR code (EX-05) shows the live record, including a later reversal. */
export const receiptUrl = (paymentId: string) => `${window.location.origin}/receipts/${paymentId}`
