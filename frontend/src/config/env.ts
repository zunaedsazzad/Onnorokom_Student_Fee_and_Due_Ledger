/** Runtime configuration read from Vite env vars (FR-CF-03). Fails fast when misconfigured. */
function required(name: keyof ImportMetaEnv): string {
  const value = import.meta.env[name]
  if (typeof value !== 'string' || value.trim() === '') {
    throw new Error(`Missing environment variable ${name}. Copy .env.example to .env and set it.`)
  }
  return value.replace(/\/+$/, '')
}

export const env = {
  apiBaseUrl: required('VITE_API_BASE_URL'),
} as const
