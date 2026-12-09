/** RFC 7807 problem+json body as returned by the API. */
export interface ProblemDetails {
  type?: string
  title?: string
  status?: number
  detail?: string
  code?: string
  traceId?: string
  errors?: Record<string, string[]>
}

/**
 * Every failed request surfaces as an ApiError with a plain-language `message` that the UI can
 * show as-is (FR-UI-04). `status` is 0 for network failures (server down, CORS, offline).
 */
export class ApiError extends Error {
  readonly status: number
  readonly code: string
  readonly fieldErrors: Record<string, string[]>
  readonly traceId?: string

  constructor(
    status: number,
    code: string,
    message: string,
    fieldErrors: Record<string, string[]> = {},
    traceId?: string,
  ) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.code = code
    this.fieldErrors = fieldErrors
    this.traceId = traceId
  }

  static fromProblem(status: number, problem: ProblemDetails): ApiError {
    return new ApiError(
      status,
      problem.code ?? `HTTP_${status}`,
      problem.detail ?? problem.title ?? defaultMessage(status),
      problem.errors ?? {},
      problem.traceId,
    )
  }

  static network(): ApiError {
    return new ApiError(
      0,
      'NETWORK_ERROR',
      'Cannot reach the server. Check your connection and try again.',
    )
  }
}

export function defaultMessage(status: number): string {
  if (status >= 500) return 'The server had a problem. Please try again in a moment.'
  if (status === 404) return 'The requested item was not found.'
  if (status === 409) return 'This action conflicts with the current data. Refresh and try again.'
  return 'The request could not be completed.'
}

/** Best-effort conversion of anything thrown into a user-facing message. */
export function toUserMessage(error: unknown): string {
  if (error instanceof Error) return error.message
  return 'Something went wrong.'
}
