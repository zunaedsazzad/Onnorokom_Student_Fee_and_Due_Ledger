import { renderHook } from '@testing-library/react'
import { useIdempotencyKey } from './useIdempotencyKey'

describe('useIdempotencyKey', () => {
  it('reuses the key for the same payload, even with keys in a different order', () => {
    const { result } = renderHook(() => useIdempotencyKey())

    const first = result.current.keyFor({ amount: 5000, branchId: 'b1' })
    const retry = result.current.keyFor({ branchId: 'b1', amount: 5000 })

    expect(retry).toBe(first)
  })

  it('issues a new key when the payload changes', () => {
    const { result } = renderHook(() => useIdempotencyKey())

    const first = result.current.keyFor({ amount: 5000 })
    const changed = result.current.keyFor({ amount: 4000 })

    expect(changed).not.toBe(first)
  })

  it('issues a new key after reset (next operation)', () => {
    const { result } = renderHook(() => useIdempotencyKey())

    const first = result.current.keyFor({ amount: 5000 })
    result.current.reset()

    expect(result.current.keyFor({ amount: 5000 })).not.toBe(first)
  })
})
