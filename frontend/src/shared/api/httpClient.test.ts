import { http as mock, HttpResponse } from 'msw'
import { API, server } from '@/test/server'
import { ApiError } from './ApiError'
import { http, request } from './httpClient'

describe('request', () => {
  it('turns problem+json into an ApiError with the server message and field errors', async () => {
    server.use(
      mock.post(`${API}/students/1/payments`, () =>
        HttpResponse.json(
          {
            status: 422,
            code: 'AMOUNT_EXCEEDS_DUE',
            detail: 'Amount 8000 is more than the current due of 7300.',
            errors: { amount: ['Too much'] },
            traceId: 'corr-1',
          },
          { status: 422, headers: { 'Content-Type': 'application/problem+json' } },
        ),
      ),
    )

    const error = await http.post('/students/1/payments', { amount: 8000 }).catch((e: unknown) => e)

    expect(error).toBeInstanceOf(ApiError)
    expect(error).toMatchObject({
      status: 422,
      code: 'AMOUNT_EXCEEDS_DUE',
      message: 'Amount 8000 is more than the current due of 7300.',
      fieldErrors: { amount: ['Too much'] },
      traceId: 'corr-1',
    })
  })

  it('falls back to a readable message when the error body is not JSON', async () => {
    server.use(
      mock.get(`${API}/branches`, () => new HttpResponse('<html>oops</html>', { status: 502 })),
    )

    await expect(request('/branches')).rejects.toMatchObject({
      status: 502,
      message: 'The server had a problem. Please try again in a moment.',
    })
  })

  it('maps a network failure to a readable message', async () => {
    server.use(mock.get(`${API}/branches`, () => HttpResponse.error()))

    await expect(request('/branches')).rejects.toMatchObject({ status: 0, code: 'NETWORK_ERROR' })
  })

  it('sends the idempotency key header and JSON body', async () => {
    let seen: { key: string | null; body: unknown } | undefined
    server.use(
      mock.post(`${API}/x`, async ({ request: req }) => {
        seen = { key: req.headers.get('Idempotency-Key'), body: await req.json() }
        return HttpResponse.json({ ok: true }, { status: 201 })
      }),
    )

    await http.post('/x', { amount: 5 }, 'key-123')

    expect(seen).toEqual({ key: 'key-123', body: { amount: 5 } })
  })

  it('drops empty query parameters', async () => {
    let url = ''
    server.use(
      mock.get(`${API}/students`, ({ request: req }) => {
        url = req.url
        return HttpResponse.json([])
      }),
    )

    await http.get('/students', { q: '', page: 2, programId: undefined })

    expect(url).toBe(`${API}/students?page=2`)
  })
})
