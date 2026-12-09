import { ApiError } from '@/shared/api/ApiError'
import { applyServerErrors } from './forms'

describe('applyServerErrors', () => {
  it('puts known field errors on their fields and the rest on root.server', () => {
    const setError = vi.fn()
    const error = new ApiError(400, 'VALIDATION_FAILED', 'Invalid', {
      amount: ['Must be whole taka.'],
      'courses[0].fee': ['Fee is required.'],
      body: ['Something else.'],
    })

    const applied = applyServerErrors(setError, error, ['amount', 'courses'])

    expect(applied).toBe(true)
    expect(setError).toHaveBeenCalledWith('amount', {
      type: 'server',
      message: 'Must be whole taka.',
    })
    expect(setError).toHaveBeenCalledWith('courses[0].fee', {
      type: 'server',
      message: 'Fee is required.',
    })
    expect(setError).toHaveBeenCalledWith('root.server', {
      type: 'server',
      message: 'Something else.',
    })
  })

  it('ignores errors without field details', () => {
    const setError = vi.fn()

    expect(applyServerErrors(setError, new ApiError(422, 'X', 'Nope'), ['amount'])).toBe(false)
    expect(applyServerErrors(setError, new Error('boom'), ['amount'])).toBe(false)
    expect(setError).not.toHaveBeenCalled()
  })
})
