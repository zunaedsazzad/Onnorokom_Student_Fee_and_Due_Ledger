import { ApiError } from './ApiError'
import { request } from './httpClient'

function jsonResponse(status: number, body: unknown, contentType = 'application/json') {
  return new Response(JSON.stringify(body), { status, headers: { 'Content-Type': contentType } })
}

describe('request', () => {
  afterEach(() => vi.unstubAllGlobals())

  it('turns problem+json into an ApiError with the server message', async () => {
    vi.stubGlobal(
      'fetch',
      vi
        .fn()
        .mockResolvedValue(
          jsonResponse(
            422,
            {
              status: 422,
              code: 'AMOUNT_EXCEEDS_DUE',
              detail: 'Amount 8000 is more than the current due of 7300.',
            },
            'application/problem+json',
          ),
        ),
    )

    const error = await request('/students/1/payments', { method: 'POST', body: {} }).catch(
      (e: unknown) => e,
    )

    expect(error).toBeInstanceOf(ApiError)
    expect(error).toMatchObject({
      status: 422,
      code: 'AMOUNT_EXCEEDS_DUE',
      message: 'Amount 8000 is more than the current due of 7300.',
    })
  })

  it('maps a network failure to a readable message', async () => {
    vi.stubGlobal('fetch', vi.fn().mockRejectedValue(new TypeError('Failed to fetch')))

    await expect(request('/branches')).rejects.toMatchObject({ status: 0, code: 'NETWORK_ERROR' })
  })

  it('sends the idempotency key header', async () => {
    const fetchMock = vi.fn().mockResolvedValue(jsonResponse(201, { ok: true }))
    vi.stubGlobal('fetch', fetchMock)

    await request('/x', { method: 'POST', body: {}, idempotencyKey: 'abc' })

    const init = fetchMock.mock.calls[0]?.[1] as RequestInit
    expect((init.headers as Record<string, string>)['Idempotency-Key']).toBe('abc')
  })
})
