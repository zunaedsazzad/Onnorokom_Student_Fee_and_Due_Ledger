import { Fragment, useState } from 'react'
import { Button } from '@/shared/ui/Button'
import { EmptyState } from '@/shared/ui/feedback'
import { Money } from '@/shared/ui/Money'
import { QueryState } from '@/shared/ui/QueryState'
import { usePrograms } from '../api'
import type { Course, Program } from '../types'
import { ChangeFeeForm } from './ChangeFeeForm'
import { FeeHistory } from './FeeHistory'

/** Programs with their courses and current fees (FR-PG-03), with fee change and history. */
export function ProgramList() {
  const query = usePrograms()
  return (
    <QueryState query={query} loadingLabel="Loading programs…">
      {(programs) =>
        programs.length === 0 ? (
          <EmptyState>No programs yet. Add the first one above.</EmptyState>
        ) : (
          <div className="program-list">
            {programs.map((p) => (
              <ProgramCard key={p.id} program={p} />
            ))}
          </div>
        )
      }
    </QueryState>
  )
}

function ProgramCard({ program }: { program: Program }) {
  const total = program.courses.reduce((sum, c) => sum + c.fee, 0)
  return (
    <article className="program-card" aria-label={program.name}>
      <h3>{program.name}</h3>
      <table className="table">
        <thead>
          <tr>
            <th scope="col">Course</th>
            <th scope="col" className="num">
              Current fee
            </th>
            <th scope="col">
              <span className="visually-hidden">Actions</span>
            </th>
          </tr>
        </thead>
        <tbody>
          {program.courses.map((c) => (
            <CourseRow key={c.id} course={c} />
          ))}
        </tbody>
        <tfoot>
          <tr>
            <th scope="row">Total</th>
            <td className="num">
              <Money amount={total} />
            </td>
            <td />
          </tr>
        </tfoot>
      </table>
    </article>
  )
}

function CourseRow({ course }: { course: Course }) {
  const [editing, setEditing] = useState(false)
  const [showHistory, setShowHistory] = useState(false)
  return (
    <Fragment>
      <tr>
        <td>{course.name}</td>
        <td className="num">
          {editing ? (
            <ChangeFeeForm course={course} onDone={() => setEditing(false)} />
          ) : (
            <Money amount={course.fee} />
          )}
        </td>
        <td className="row-actions">
          {!editing && (
            <Button
              variant="link"
              aria-label={`Change fee for ${course.name}`}
              onClick={() => setEditing(true)}
            >
              Change fee
            </Button>
          )}
          <Button
            variant="link"
            aria-expanded={showHistory}
            aria-label={`${showHistory ? 'Hide history' : 'History'} for ${course.name}`}
            onClick={() => setShowHistory((v) => !v)}
          >
            {showHistory ? 'Hide history' : 'History'}
          </Button>
        </td>
      </tr>
      {showHistory && (
        <tr className="row-detail">
          <td colSpan={3}>
            <FeeHistory courseId={course.id} />
          </td>
        </tr>
      )}
    </Fragment>
  )
}
