import { Fragment, useState } from 'react'
import { useSearchParams } from 'react-router'
import { Icon } from '@/shared/ui/Icon'
import { Button } from '@/shared/ui/Button'
import { EmptyState } from '@/shared/ui/feedback'
import { Money } from '@/shared/ui/Money'
import { QueryState } from '@/shared/ui/QueryState'
import { usePrograms } from '../api'
import type { Course, Program } from '../types'
import { ChangeFeeForm } from './ChangeFeeForm'
import { FeeHistory } from './FeeHistory'
import { useT } from '@/shared/i18n/lang'

/** The URL parameter that holds the program open in Setup, so a reload or a shared link keeps it. */
export const PROGRAM_PARAM = 'program'

/**
 * Programs (FR-PG-03) as a list on the left and the chosen program's card on the right, where its
 * fees are changed and their history read (FR-PG-04/05). Without a choice the first one opens.
 */
export function ProgramList() {
  const query = usePrograms()
  const [params, setParams] = useSearchParams()
  const t = useT()
  const choose = (id: string) =>
    setParams(
      (prev) => {
        const next = new URLSearchParams(prev)
        next.set(PROGRAM_PARAM, id)
        return next
      },
      { replace: true },
    )

  return (
    <QueryState query={query} loadingLabel="Loading programs…">
      {(programs) => {
        if (programs.length === 0)
          return (
            <section className="panel">
              <EmptyState icon="book">No programs yet. Add the first one above.</EmptyState>
            </section>
          )
        const selected = programs.find((p) => p.id === params.get(PROGRAM_PARAM)) ?? programs[0]!
        return (
          <section className="prog-browser" aria-labelledby="programs-list-title">
            <nav className="panel panel-flush prog-index" aria-labelledby="programs-list-title">
              <div className="panel-head">
                <h2 id="programs-list-title">{t('Programs')}</h2>
                <span className="meta">{programs.length}</span>
              </div>
              <ul>
                {programs.map((p) => {
                  const current = p.id === selected.id
                  return (
                    <li key={p.id}>
                      <button
                        type="button"
                        className={current ? 'prog-pick is-current' : 'prog-pick'}
                        aria-current={current ? 'true' : undefined}
                        onClick={() => choose(p.id)}
                      >
                        <span className="prog-pick-name">{p.name}</span>
                        <span className="prog-pick-meta">
                          {t(p.courses.length === 1 ? '{n} course' : '{n} courses', {
                            n: p.courses.length,
                          })}{' '}
                          · <Money amount={p.courses.reduce((sum, c) => sum + c.fee, 0)} />
                        </span>
                        <Icon name="chevronRight" size={16} strokeWidth={2.4} />
                      </button>
                    </li>
                  )
                })}
              </ul>
            </nav>
            {/* Keyed by program, so an open fee edit or history closes when another program opens. */}
            <ProgramCard key={selected.id} program={selected} />
          </section>
        )
      }}
    </QueryState>
  )
}

function ProgramCard({ program }: { program: Program }) {
  const total = program.courses.reduce((sum, c) => sum + c.fee, 0)
  const t = useT()
  return (
    <article className="panel panel-flush" aria-label={program.name}>
      <div className="panel-head">
        <h3>{program.name}</h3>
        <span className="meta">
          {t(program.courses.length === 1 ? '{n} course' : '{n} courses', {
            n: program.courses.length,
          })}
        </span>
      </div>
      <table className="tbl tbl-compact">
        <thead>
          <tr>
            <th scope="col" style={{ width: '34%' }}>
              {t('Course')}
            </th>
            <th scope="col" className="num" style={{ width: '30%' }}>
              {t('Current fee')}
            </th>
            <th scope="col" className="num" style={{ width: '36%' }}>
              <span className="sr-only">{t('Actions')}</span>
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
            <th scope="row">{t('Total')}</th>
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
  const t = useT()
  return (
    <Fragment>
      <tr className={editing ? 'is-editing' : undefined}>
        <td style={editing || showHistory ? { fontWeight: 600 } : undefined}>{course.name}</td>
        {editing ? (
          <td colSpan={2}>
            <ChangeFeeForm course={course} onDone={() => setEditing(false)} />
          </td>
        ) : (
          <>
            <td className="num">
              <Money amount={course.fee} />
            </td>
            <td className="num">
              <span className="row-actions">
                <Button
                  variant="link"
                  aria-label={t('Change fee for {course}', { course: course.name })}
                  onClick={() => setEditing(true)}
                >
                  {t('Change fee')}
                </Button>
                <Button
                  variant="link"
                  aria-expanded={showHistory}
                  aria-label={t(
                    showHistory ? 'Hide history for {course}' : 'History for {course}',
                    {
                      course: course.name,
                    },
                  )}
                  onClick={() => setShowHistory((v) => !v)}
                >
                  {t(showHistory ? 'Hide history' : 'History')}
                </Button>
              </span>
            </td>
          </>
        )}
      </tr>
      {showHistory && (
        <tr className="row-detail">
          <td colSpan={3}>
            <FeeHistory courseId={course.id} courseName={course.name} />
          </td>
        </tr>
      )}
    </Fragment>
  )
}
