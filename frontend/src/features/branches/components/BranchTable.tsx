import { DataTable, type Column } from '@/shared/ui/DataTable'
import { DateTime } from '@/shared/ui/DateTime'
import { QueryState } from '@/shared/ui/QueryState'
import { useBranches } from '../api'
import type { Branch } from '../types'

const columns: Column<Branch>[] = [
  { key: 'code', header: 'Code', render: (b) => <span className="mono">{b.code}</span> },
  { key: 'name', header: 'Name', render: (b) => b.name },
  { key: 'createdAt', header: 'Added', render: (b) => <DateTime value={b.createdAt} /> },
]

/** All branches, ordered by code as the API returns them. */
export function BranchTable() {
  const query = useBranches()
  return (
    <QueryState query={query} loadingLabel="Loading branches…">
      {(branches) => (
        <DataTable
          columns={columns}
          rows={branches}
          getRowKey={(b) => b.id}
          caption={`${branches.length} branch${branches.length === 1 ? '' : 'es'}`}
          emptyMessage="No branches yet. Add the first one above."
        />
      )}
    </QueryState>
  )
}
