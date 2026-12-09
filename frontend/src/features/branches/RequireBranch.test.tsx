import { render, screen } from '@testing-library/react'
import { BranchProvider } from './BranchContext'
import { RequireBranch } from './RequireBranch'

describe('RequireBranch', () => {
  beforeEach(() => localStorage.clear())

  it('asks for a branch when none is selected', () => {
    render(
      <BranchProvider>
        <RequireBranch>{() => <button>টাকা নাও</button>}</RequireBranch>
      </BranchProvider>,
    )
    expect(screen.getByText('Select your branch first.')).toBeInTheDocument()
    expect(screen.queryByRole('button')).not.toBeInTheDocument()
  })

  it('renders children with the remembered branch', () => {
    localStorage.setItem('feeledger.selectedBranchId', 'b-1')
    render(
      <BranchProvider>
        <RequireBranch>{(id) => <span>branch {id}</span>}</RequireBranch>
      </BranchProvider>,
    )
    expect(screen.getByText('branch b-1')).toBeInTheDocument()
  })
})
