import { useT, type Vars } from './lang'

/** `<T>Due</T>` for text inside JSX that lives outside a component body (column renderers). */
export function T({ children, vars }: { children: string; vars?: Vars }) {
  return <>{useT()(children, vars)}</>
}
