import { Link } from 'react-router'
export function NotFoundPage() {
  return (
    <section>
      <h1>Page not found</h1>
      <Link to="/students">Go to the student list</Link>
    </section>
  )
}
