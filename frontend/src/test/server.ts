import { http, HttpResponse } from 'msw'
import { setupServer } from 'msw/node'

/** Base URL the app uses in tests (see vite.config.ts `test.env`). */
export const API = 'http://api.test'

/**
 * MSW server; add per-test handlers with `server.use(...)`. Unhandled requests fail the test.
 * One default: branches have no cashier list (EX-02) unless a test says otherwise, so screens
 * that ask for it behave exactly as before.
 */
export const server = setupServer(
  http.get(`${API}/branches/:branchId/cashiers`, () => HttpResponse.json([])),
)
