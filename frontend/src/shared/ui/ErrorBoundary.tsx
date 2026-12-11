import { Component, type ErrorInfo, type ReactNode } from 'react'
import { T } from '@/shared/i18n/T'

interface Props {
  children: ReactNode
  /** Changing this value (e.g. the route path) clears a previous error. */
  resetKey?: unknown
}

interface State {
  error: Error | null
  resetKey: unknown
}

/** Catches render failures so the cashier never sees a blank page (FR-UI-04). */
export class ErrorBoundary extends Component<Props, State> {
  state: State = { error: null, resetKey: this.props.resetKey }

  static getDerivedStateFromError(error: Error): Partial<State> {
    return { error }
  }

  static getDerivedStateFromProps(props: Props, state: State): Partial<State> | null {
    return props.resetKey === state.resetKey ? null : { error: null, resetKey: props.resetKey }
  }

  componentDidCatch(error: Error, info: ErrorInfo): void {
    console.error('Render failure', error, info.componentStack)
  }

  render(): ReactNode {
    if (!this.state.error) return this.props.children
    return (
      <div
        role="alert"
        className="panel callout-error"
        style={{ display: 'flex', flexDirection: 'column', gap: 10 }}
      >
        <h2 style={{ color: 'var(--danger-ink)' }}>
          <T>This screen hit an unexpected problem.</T>
        </h2>
        <p className="mono" style={{ fontSize: 13, color: 'var(--danger-ink)' }}>
          {this.state.error.message}
        </p>
        <div>
          <button
            type="button"
            className="btn btn-secondary"
            onClick={() => this.setState({ error: null })}
          >
            <T>Try again</T>
          </button>
        </div>
      </div>
    )
  }
}
