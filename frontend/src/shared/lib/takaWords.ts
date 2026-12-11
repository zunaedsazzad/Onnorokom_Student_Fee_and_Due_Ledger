const ONES = [
  '',
  'one',
  'two',
  'three',
  'four',
  'five',
  'six',
  'seven',
  'eight',
  'nine',
  'ten',
  'eleven',
  'twelve',
  'thirteen',
  'fourteen',
  'fifteen',
  'sixteen',
  'seventeen',
  'eighteen',
  'nineteen',
]
const TENS = ['', '', 'twenty', 'thirty', 'forty', 'fifty', 'sixty', 'seventy', 'eighty', 'ninety']

function belowHundred(n: number): string {
  if (n < 20) return ONES[n]!
  const ones = n % 10
  return ones ? `${TENS[Math.floor(n / 10)]}-${ONES[ones]}` : TENS[Math.floor(n / 10)]!
}

function belowThousand(n: number): string {
  const hundreds = Math.floor(n / 100)
  const rest = n % 100
  return [hundreds ? `${ONES[hundreds]} hundred` : '', rest ? belowHundred(rest) : '']
    .filter(Boolean)
    .join(' ')
}

/**
 * A whole-taka amount in words with Bangladeshi grouping, as written on receipts:
 * 3000 → "Taka three thousand only", 125000 → "Taka one lakh twenty-five thousand only".
 */
export function takaInWords(amount: number): string {
  const n = Math.trunc(Math.abs(amount))
  if (n === 0) return 'Taka zero only'
  const crore = Math.floor(n / 10_000_000)
  const lakh = Math.floor((n % 10_000_000) / 100_000)
  const thousand = Math.floor((n % 100_000) / 1000)
  const rest = n % 1000
  const parts = [
    // Receipts never reach 1,000 crore; past that the crore count is shown in figures.
    crore ? `${crore < 1000 ? belowThousand(crore) : crore.toLocaleString('en-IN')} crore` : '',
    lakh ? `${belowHundred(lakh)} lakh` : '',
    thousand ? `${belowHundred(thousand)} thousand` : '',
    rest ? belowThousand(rest) : '',
  ].filter(Boolean)
  return `Taka ${parts.join(' ')} only`
}

/** Bangla number words 0–99; they are irregular, so they are listed, not built. */
const BN_0_99 = (
  'শূন্য এক দুই তিন চার পাঁচ ছয় সাত আট নয় দশ এগারো বারো তেরো চৌদ্দ পনেরো ষোলো সতেরো আঠারো উনিশ ' +
  'বিশ একুশ বাইশ তেইশ চব্বিশ পঁচিশ ছাব্বিশ সাতাশ আটাশ উনত্রিশ ত্রিশ একত্রিশ বত্রিশ তেত্রিশ চৌত্রিশ ' +
  'পঁয়ত্রিশ ছত্রিশ সাঁইত্রিশ আটত্রিশ উনচল্লিশ চল্লিশ একচল্লিশ বিয়াল্লিশ তেতাল্লিশ চুয়াল্লিশ পঁয়তাল্লিশ ' +
  'ছেচল্লিশ সাতচল্লিশ আটচল্লিশ উনপঞ্চাশ পঞ্চাশ একান্ন বাহান্ন তিপ্পান্ন চুয়ান্ন পঞ্চান্ন ছাপ্পান্ন সাতান্ন ' +
  'আটান্ন উনষাট ষাট একষট্টি বাষট্টি তেষট্টি চৌষট্টি পঁয়ষট্টি ছেষট্টি সাতষট্টি আটষট্টি উনসত্তর সত্তর ' +
  'একাত্তর বাহাত্তর তিয়াত্তর চুয়াত্তর পঁচাত্তর ছিয়াত্তর সাতাত্তর আটাত্তর উনআশি আশি একাশি বিরাশি তিরাশি ' +
  'চুরাশি পঁচাশি ছিয়াশি সাতাশি আটাশি উননব্বই নব্বই একানব্বই বিরানব্বই তিরানব্বই চুরানব্বই পঁচানব্বই ' +
  'ছিয়ানব্বই সাতানব্বই আটানব্বই নিরানব্বই'
).split(' ')

function bnBelowThousand(n: number): string {
  const hundreds = Math.floor(n / 100)
  const rest = n % 100
  return [hundreds ? `${BN_0_99[hundreds]} শত` : '', rest ? BN_0_99[rest]! : '']
    .filter(Boolean)
    .join(' ')
}

/**
 * The same amount in Bangla words, as on a Bangla money receipt:
 * 3000 → "তিন হাজার টাকা মাত্র", 125000 → "এক লক্ষ পঁচিশ হাজার টাকা মাত্র".
 */
export function takaInWordsBn(amount: number): string {
  const n = Math.trunc(Math.abs(amount))
  if (n === 0) return 'শূন্য টাকা মাত্র'
  const crore = Math.floor(n / 10_000_000)
  const lakh = Math.floor((n % 10_000_000) / 100_000)
  const thousand = Math.floor((n % 100_000) / 1000)
  const rest = n % 1000
  const parts = [
    crore ? `${crore < 1000 ? bnBelowThousand(crore) : crore.toLocaleString('en-IN')} কোটি` : '',
    lakh ? `${BN_0_99[lakh]} লক্ষ` : '',
    thousand ? `${BN_0_99[thousand]} হাজার` : '',
    rest ? bnBelowThousand(rest) : '',
  ].filter(Boolean)
  return `${parts.join(' ')} টাকা মাত্র`
}
