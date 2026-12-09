import { env } from '@/config/env'
import { ApiError, defaultMessage, type ProblemDetails } from './ApiError'

type Query = Record<string, string | number | boolean | undefined | null>

export interface RequestOptions {
  method?: 'GET' | 'POST' | 'PATCH'
  body?: unknown
  query?: Query
  /** Sent as the Idempotency-Key header; generate one per form submission (FR-UI-02). */
  idempotencyKey?: string
  signal?: AbortSignal
}

function buildUrl(path: string, query?: Query): string {
  const url = new URL(`${env.apiBaseUrl}${path}`)
  for (const [key, value] of Object.entries(query ?? {})) {
    if (value !== undefined && value !== null && value !== '')
      url.searchParams.set(key, String(value))
  }
  return url.toString()
}

/** Thin fetch wrapper: JSON in/out, problem+json → ApiError, network failure → ApiError(0). */
export async function request<T>(path: string, options: RequestOptions = {}): Promise<T> {
  const headers: Record<string, string> = { Accept: 'application/json, application/problem+json' }
  if (options.body !== undefined) headers['Content-Type'] = 'application/json'
  if (options.idempotencyKey) headers['Idempotency-Key'] = options.idempotencyKey

  let response: Response
  try {
    response = await fetch(buildUrl(path, options.query), {
      method: options.method ?? 'GET',
      headers,
      body: options.body === undefined ? undefined : JSON.stringify(options.body),
      signal: options.signal,
    })
  } catch (error) {
    if (error instanceof DOMException && error.name === 'AbortError') throw error
    throw ApiError.network()
  }

  if (!response.ok) {
    const problem = await readJson<ProblemDetails>(response)
    throw problem
      ? ApiError.fromProblem(response.status, problem)
      : new ApiError(response.status, `HTTP_${response.status}`, defaultMessage(response.status))
  }

  if (response.status === 204) return undefined as T
  return (await readJson<T>(response)) as T
}

async function readJson<T>(response: Response): Promise<T | null> {
  const type = response.headers.get('Content-Type') ?? ''
  if (!type.includes('json')) return null
  try {
    return (await response.json()) as T
  } catch {
    return null
  }
}

export const http = {
  get: <T>(path: string, query?: Query, signal?: AbortSignal) =>
    request<T>(path, { query, signal }),
  post: <T>(path: string, body: unknown, idempotencyKey?: string) =>
    request<T>(path, { method: 'POST', body, idempotencyKey }),
  patch: <T>(path: string, body: unknown) => request<T>(path, { method: 'PATCH', body }),
}
