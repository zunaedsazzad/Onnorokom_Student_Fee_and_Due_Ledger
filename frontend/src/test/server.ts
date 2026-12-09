import { setupServer } from 'msw/node'

/** Base URL the app uses in tests (see vite.config.ts `test.env`). */
export const API = 'http://api.test'

/** MSW server; add per-test handlers with `server.use(...)`. Unhandled requests fail the test. */
export const server = setupServer()
