import { DataTable, type Column } from '@/shared/ui/DataTable'
import { DateTime } from '@/shared/ui/DateTime'
import { EmptyState } from '@/shared/ui/feedback'
import { QueryState } from '@/shared/ui/QueryState'
import { useBranches } from '../api'
import type { Branch } from '../types'
import { useT } from '@/shared/i18n/lang'

const columns: Column<Branch>[] = [
  {
    key: 'code',
    header: 'Code',
    width: '18%',
    render: (b) => (
      <span className="mono" style={{ fontWeight: 600 }}>
        {b.code}
      </span>
    ),
  },
  { key: 'name', header: 'Name', width: '42%', render: (b) => b.name },
  {
    key: 'createdAt',
    header: 'Added',
    width: '40%',
    cellClassName: 'muted',
    render: (b) => <DateTime value={b.createdAt} />,
  },
]

/** All branches, ordered by code as the API returns them. */
export function BranchTable() {
  const query = useBranches()
  const t = useT()
  return (
    <QueryState query={query} loadingLabel="Loading branches…">
      {(branches) =>
        branches.length === 0 ? (
          <EmptyState icon="pin">No branches yet. Add the first one above.</EmptyState>
        ) : (
          <DataTable
            columns={columns}
            rows={branches}
            getRowKey={(b) => b.id}
            caption={t(branches.length === 1 ? '{n} branch' : '{n} branches', {
              n: branches.length,
            })}
          />
        )
      }
    </QueryState>
  )
}
