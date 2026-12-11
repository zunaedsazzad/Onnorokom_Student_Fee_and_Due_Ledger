import { useSearchParams } from 'react-router'
import { DataTable, type Column } from '@/shared/ui/DataTable'
import { DateTime } from '@/shared/ui/DateTime'
import { EmptyState } from '@/shared/ui/feedback'
import { Icon } from '@/shared/ui/Icon'
import { Pagination } from '@/shared/ui/Pagination'
import { QueryState } from '@/shared/ui/QueryState'
import { T } from '@/shared/i18n/T'
import { getLang, translate, useT } from '@/shared/i18n/lang'
import { AUDIT_TYPES, useAuditLog, type AuditEntry } from './api'

const isChange = (v: unknown): v is { old: unknown; new: unknown } =>
  typeof v === 'object' && v !== null && 'old' in v && 'new' in v

const show = (v: unknown) => (v === null || v === undefined ? '—' : String(v))

/** field: value, or field: old → new, one per line. */
function Changes({ changes }: { changes: Record<string, unknown> }) {
  return (
    <dl className="audit-changes">
      {Object.entries(changes).map(([field, value]) => (
        <div key={field}>
          <dt>{field}</dt>
          <dd>
            {isChange(value) ? (
              <>
                <s>{show(value.old)}</s> → <b>{show(value.new)}</b>
              </>
            ) : (
              show(value)
            )}
          </dd>
        </div>
      ))}
    </dl>
  )
}

const columns: Column<AuditEntry>[] = [
  { key: 'at', header: 'When', width: '17%', render: (a) => <DateTime value={a.at} /> },
  {
    key: 'what',
    header: 'Record',
    width: '19%',
    render: (a) => (
      <>
        <span className={a.action === 'Created' ? 'badge badge-paid' : 'badge badge-hist'}>
          {translate(a.action, getLang())}
        </span>{' '}
        <b>{a.entityType}</b>
        <div className="cell-sub mono" title={a.entityId}>
          {a.entityId.slice(-12)}
        </div>
      </>
    ),
  },
  {
    key: 'actor',
    header: 'By',
    width: '14%',
    render: (a) =>
      a.actor ?? (
        <span className="muted">
          <T>Office</T>
        </span>
      ),
  },
  {
    key: 'changes',
    header: 'Values',
    width: '50%',
    render: (a) => <Changes changes={a.changes} />,
  },
]

/** The audit log (EX-10): every insert and update, newest first, filterable by kind of row. */
export function AuditLogView() {
  const [params, setParams] = useSearchParams()
  const t = useT()
  const entityType = params.get('type') ?? undefined
  const entityId = params.get('id') ?? undefined
  const page = Math.max(1, Number(params.get('page')) || 1)
  const log = useAuditLog({ entityType, entityId, page })

  const update = (patch: Record<string, string | undefined>) =>
    setParams((prev) => {
      const next = new URLSearchParams(prev)
      for (const [k, v] of Object.entries(patch)) {
        if (v) next.set(k, v)
        else next.delete(k)
      }
      return next
    })

  return (
    <>
      <div className="toolbar">
        <div className="field">
          <label className="label" htmlFor="audit-type">
            {t('Kind of record')}
          </label>
          <span className="select-wrap">
            <select
              id="audit-type"
              className="select"
              value={entityType ?? ''}
              onChange={(e) => update({ type: e.target.value || undefined, page: undefined })}
            >
              <option value="">{t('All records')}</option>
              {AUDIT_TYPES.map((type) => (
                <option key={type} value={type}>
                  {type}
                </option>
              ))}
            </select>
            <Icon name="chevronDown" size={16} strokeWidth={2.2} />
          </span>
        </div>
        {entityId && (
          <button
            type="button"
            className="btn btn-secondary"
            onClick={() => update({ id: undefined, page: undefined })}
          >
            {t('Show all rows')}
          </button>
        )}
      </div>
      <QueryState query={log} loadingLabel="Loading audit log…">
        {(data) =>
          data.items.length === 0 ? (
            <section className="panel">
              <EmptyState icon="clock">Nothing recorded yet.</EmptyState>
            </section>
          ) : (
            <section className="panel panel-flush">
              <DataTable
                caption={t('{n} entries', { n: data.totalItems })}
                columns={columns}
                rows={data.items}
                getRowKey={(a) => a.id}
                minWidth={820}
              />
              <Pagination
                page={data.page}
                totalPages={data.totalPages}
                onPageChange={(p) => update({ page: String(p) })}
              />
            </section>
          )
        }
      </QueryState>
    </>
  )
}
