import { describe, expect, it } from 'vitest'
import { takaInWords, takaInWordsBn } from './takaWords'

describe('takaInWords', () => {
  it.each([
    [0, 'Taka zero only'],
    [7, 'Taka seven only'],
    [45, 'Taka forty-five only'],
    [500, 'Taka five hundred only'],
    [3000, 'Taka three thousand only'],
    [14730, 'Taka fourteen thousand seven hundred thirty only'],
    [125000, 'Taka one lakh twenty-five thousand only'],
    [10_000_000, 'Taka one crore only'],
    [
      23_45_67_891,
      'Taka twenty-three crore forty-five lakh sixty-seven thousand eight hundred ninety-one only',
    ],
  ])('%i → %s', (amount, words) => {
    expect(takaInWords(amount)).toBe(words)
  })
})

describe('takaInWordsBn', () => {
  it.each([
    [0, 'শূন্য টাকা মাত্র'],
    [7, 'সাত টাকা মাত্র'],
    [45, 'পঁয়তাল্লিশ টাকা মাত্র'],
    [500, 'পাঁচ শত টাকা মাত্র'],
    [3000, 'তিন হাজার টাকা মাত্র'],
    [14730, 'চৌদ্দ হাজার সাত শত ত্রিশ টাকা মাত্র'],
    [125000, 'এক লক্ষ পঁচিশ হাজার টাকা মাত্র'],
    [10_000_000, 'এক কোটি টাকা মাত্র'],
    [99_99_999, 'নিরানব্বই লক্ষ নিরানব্বই হাজার নয় শত নিরানব্বই টাকা মাত্র'],
  ])('%i → %s', (amount, words) => {
    expect(takaInWordsBn(amount)).toBe(words)
  })
})
