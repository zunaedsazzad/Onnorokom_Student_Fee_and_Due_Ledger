import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http as mock, HttpResponse } from 'msw'
import { CreateProgramForm } from './components/CreateProgramForm'
import { ProgramList } from './components/ProgramList'
import { renderWithProviders } from '@/test/render'
import { API, server } from '@/test/server'
import type { FeeChange, Program } from './types'

const hsc = (): Program => ({
  id: 'p-1',
  name: 'HSC 2027',
  createdAt: '2026-12-10T12:00:00+06:00',
  courses: [
    {
      id: 'c-1',
      programId: 'p-1',
      name: 'Physics',
      fee: 5000,
      position: 0,
      updatedAt: '2026-12-10T12:00:00+06:00',
    },
    {
      id: 'c-2',
      programId: 'p-1',
      name: 'Chemistry',
      fee: 4500,
      position: 1,
      updatedAt: '2026-12-10T12:00:00+06:00',
    },
  ],
})

const problem = (status: number, body: object) =>
  HttpResponse.json(
    { status, ...body },
    { status, headers: { 'Content-Type': 'application/problem+json' } },
  )

/** In-memory /programs and /courses API, like the real one. */
function useProgramApi(programs: Program[], history: Record<string, FeeChange[]> = {}) {
  const requests: { method: string; url: string; body: unknown }[] = []
  server.use(
    mock.get(`${API}/programs`, () => HttpResponse.json(programs)),
    mock.post(`${API}/programs`, async ({ request }) => {
      const body = (await request.json()) as {
        name: string
        courses: { name: string; fee: number }[]
      }
      requests.push({ method: 'POST', url: request.url, body })
      const id = `p-${programs.length + 1}`
      const created: Program = {
        id,
        name: body.name,
        createdAt: '2026-12-10T12:00:00+06:00',
        courses: body.courses.map((c, i) => ({
          ...c,
          id: `${id}-c-${i}`,
          programId: id,
          position: i,
          updatedAt: '2026-12-10T12:00:00+06:00',
        })),
      }
      programs.push(created)
      return HttpResponse.json(created, { status: 201 })
    }),
    mock.patch(`${API}/courses/:id`, async ({ request, params }) => {
      const { fee } = (await request.json()) as { fee: number }
      requests.push({ method: 'PATCH', url: request.url, body: { fee } })
      const course = programs.flatMap((p) => p.courses).find((c) => c.id === params.id)!
      ;(history[course.id] ??= []).unshift({
        id: `h-${Date.now()}`,
        oldFee: course.fee,
        newFee: fee,
        changedAt: '2026-12-10T14:00:00+06:00',
      })
      course.fee = fee
      return HttpResponse.json(course)
    }),
    mock.get(`${API}/courses/:id/fee-history`, ({ params }) =>
      HttpResponse.json(history[params.id as string] ?? []),
    ),
  )
  return requests
}

function renderSetup() {
  return renderWithProviders(
    <>
      <CreateProgramForm />
      <ProgramList />
    </>,
  )
}

describe('Setup › Programs', () => {
  it('creates a program with several courses in one request', async () => {
    const requests = useProgramApi([])
    const user = userEvent.setup()
    renderSetup()
    await screen.findByText(/No programs yet/)

    await user.type(screen.getByLabelText('Program name'), 'HSC 2027')
    await user.type(screen.getByLabelText('Course 1 name'), 'Physics')
    await user.type(screen.getByLabelText('Course 1 fee (৳)'), '5000')
    await user.click(screen.getByRole('button', { name: '+ Add course' }))
    await user.type(screen.getByLabelText('Course 2 name'), 'Chemistry')
    await user.type(screen.getByLabelText('Course 2 fee (৳)'), '0')
    await user.click(screen.getByRole('button', { name: 'Save program' }))

    expect(await screen.findByText('Program "HSC 2027" added with 2 courses')).toBeInTheDocument()
    expect(requests).toEqual([
      {
        method: 'POST',
        url: `${API}/programs`,
        body: {
          name: 'HSC 2027',
          courses: [
            { name: 'Physics', fee: 5000 },
            { name: 'Chemistry', fee: 0 },
          ],
        },
      },
    ])
    const card = await screen.findByRole('article', { name: 'HSC 2027' })
    expect(within(card).getByText('Chemistry')).toBeInTheDocument()
    expect(screen.getByLabelText('Program name')).toHaveValue('')
  })

  it('blocks duplicate course names and decimal fees before calling the server', async () => {
    const requests = useProgramApi([])
    const user = userEvent.setup()
    renderSetup()

    await user.type(screen.getByLabelText('Program name'), 'HSC 2027')
    await user.type(screen.getByLabelText('Course 1 name'), 'Physics')
    await user.type(screen.getByLabelText('Course 1 fee (৳)'), '1500.50')
    await user.click(screen.getByRole('button', { name: '+ Add course' }))
    await user.type(screen.getByLabelText('Course 2 name'), ' physics')
    await user.type(screen.getByLabelText('Course 2 fee (৳)'), '100')
    await user.click(screen.getByRole('button', { name: 'Save program' }))

    expect(await screen.findByText('Fee must be a whole number of taka.')).toBeInTheDocument()
    expect(screen.getByText('Course "physics" is already in this program.')).toBeInTheDocument()
    expect(requests).toHaveLength(0)
  })

  it('shows a server error for one course next to that course', async () => {
    useProgramApi([])
    server.use(
      mock.post(`${API}/programs`, () =>
        problem(400, {
          code: 'VALIDATION_FAILED',
          detail: 'One or more fields are invalid.',
          errors: { 'courses[0].fee': ['Fee must be between 0 and 10,000,000 taka.'] },
        }),
      ),
    )
    const user = userEvent.setup()
    renderSetup()

    await user.type(screen.getByLabelText('Program name'), 'HSC 2027')
    await user.type(screen.getByLabelText('Course 1 name'), 'Physics')
    await user.type(screen.getByLabelText('Course 1 fee (৳)'), '5000')
    await user.click(screen.getByRole('button', { name: 'Save program' }))

    const fee = screen.getByLabelText('Course 1 fee (৳)')
    await waitFor(() => expect(fee).toHaveAttribute('aria-invalid', 'true'))
    expect(fee).toHaveAccessibleDescription('Fee must be between 0 and 10,000,000 taka.')
  })

  it('shows a duplicate program name from the server next to the name', async () => {
    useProgramApi([])
    server.use(
      mock.post(`${API}/programs`, () =>
        problem(409, {
          code: 'PROGRAM_NAME_TAKEN',
          detail: 'A program named "HSC 2027" already exists.',
          errors: { name: ['A program named "HSC 2027" already exists.'] },
        }),
      ),
    )
    const user = userEvent.setup()
    renderSetup()

    await user.type(screen.getByLabelText('Program name'), 'HSC 2027')
    await user.type(screen.getByLabelText('Course 1 name'), 'Physics')
    await user.type(screen.getByLabelText('Course 1 fee (৳)'), '5000')
    await user.click(screen.getByRole('button', { name: 'Save program' }))

    await waitFor(() =>
      expect(screen.getByLabelText('Program name')).toHaveAccessibleDescription(
        'A program named "HSC 2027" already exists.',
      ),
    )
  })

  it('lists programs on the left and opens one card at a time', async () => {
    const ssc: Program = { ...hsc(), id: 'p-2', name: 'SSC 2027' }
    useProgramApi([hsc(), ssc])
    const user = userEvent.setup()
    renderSetup()

    const list = await screen.findByRole('navigation', { name: 'Programs' })
    // The first program opens by default; only one card is shown.
    expect(await screen.findByRole('article', { name: 'HSC 2027' })).toBeInTheDocument()
    expect(screen.queryByRole('article', { name: 'SSC 2027' })).not.toBeInTheDocument()
    expect(within(list).getByRole('button', { name: /HSC 2027/ })).toHaveAttribute(
      'aria-current',
      'true',
    )

    await user.click(within(list).getByRole('button', { name: /SSC 2027/ }))
    expect(screen.getByRole('article', { name: 'SSC 2027' })).toBeInTheDocument()
    expect(screen.queryByRole('article', { name: 'HSC 2027' })).not.toBeInTheDocument()
  })

  it('lists courses with current fees and the program total', async () => {
    useProgramApi([hsc()])
    renderSetup()

    const card = await screen.findByRole('article', { name: 'HSC 2027' })
    expect(within(card).getByText('৳ 5,000')).toBeInTheDocument()
    expect(within(card).getByText('৳ 9,500')).toBeInTheDocument()
  })

  it('changes a fee inline, refreshes the list and shows the history', async () => {
    const requests = useProgramApi([hsc()])
    const user = userEvent.setup()
    renderSetup()
    const card = await screen.findByRole('article', { name: 'HSC 2027' })

    await user.click(within(card).getByRole('button', { name: 'Change fee for Physics' }))
    const input = within(card).getByLabelText('New fee for Physics')
    await user.clear(input)
    await user.type(input, '5500')
    await user.click(within(card).getByRole('button', { name: 'Save' }))

    expect(
      await screen.findByText('Physics: fee changed from ৳ 5,000 to ৳ 5,500'),
    ).toBeInTheDocument()
    expect(requests).toContainEqual({
      method: 'PATCH',
      url: `${API}/courses/c-1`,
      body: { fee: 5500 },
    })
    expect(await within(card).findByText('৳ 5,500')).toBeInTheDocument()
    expect(within(card).queryByLabelText('New fee for Physics')).not.toBeInTheDocument()

    await user.click(within(card).getByRole('button', { name: 'History for Physics' }))
    const history = await within(card).findByRole('list', { name: 'Fee history' })
    expect(history).toHaveTextContent('৳ 5,000 → ৳ 5,500')
  })

  it('rejects a decimal new fee without calling the server', async () => {
    const requests = useProgramApi([hsc()])
    const user = userEvent.setup()
    renderSetup()
    const card = await screen.findByRole('article', { name: 'HSC 2027' })

    await user.click(within(card).getByRole('button', { name: 'Change fee for Physics' }))
    const input = within(card).getByLabelText('New fee for Physics')
    await user.clear(input)
    await user.type(input, '12.5')
    await user.click(within(card).getByRole('button', { name: 'Save' }))

    expect(await within(card).findByText('Fee must be a whole number of taka.')).toBeInTheDocument()
    expect(requests).toHaveLength(0)
  })
})
