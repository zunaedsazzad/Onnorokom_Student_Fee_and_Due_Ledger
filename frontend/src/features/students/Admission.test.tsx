import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http as mock, HttpResponse } from 'msw'
import type { Program } from '@/features/programs/types'
import { AdmissionPage } from '@/pages/AdmissionPage'
import { renderWithProviders } from '@/test/render'
import { API, server } from '@/test/server'
import { normalizeMobile } from './schema'
import type { Admission, AdmitStudentInput } from './types'

const at = '2026-12-10T12:00:00+06:00'
const course = (id: string, name: string, fee: number, position: number) => ({
  id,
  programId: 'p-1',
  name,
  fee,
  position,
  updatedAt: at,
})
const hsc: Program = {
  id: 'p-1',
  name: 'HSC 2027',
  createdAt: at,
  courses: [
    course('c-1', 'Physics', 6000, 0),
    course('c-2', 'Chemistry', 5000, 1),
    course('c-3', 'Math', 7000, 2),
  ],
}

const problem = (status: number, body: object) =>
  HttpResponse.json(
    { status, ...body },
    { status, headers: { 'Content-Type': 'application/problem+json' } },
  )

function admitted(input: AdmitStudentInput, warnings: Admission['warnings'] = []): Admission {
  return {
    student: {
      id: 's-1',
      registrationNo: '0012600001',
      name: input.name,
      mobile: input.mobile,
      programId: input.programId,
      programName: 'HSC 2027',
      admissionBranchId: input.branchId,
      admissionBranchName: 'Mirpur',
      discountPercent: input.discountPercent,
      totalFee: 18000,
      totalDiscount: 2700,
      totalPayable: 15300,
      paidAmount: 0,
      due: 15300,
      admittedAt: at,
      courses: [
        { courseId: 'c-1', name: 'Physics', fee: 6000, discount: 900, payable: 5100 },
        { courseId: 'c-2', name: 'Chemistry', fee: 5000, discount: 750, payable: 4250 },
        { courseId: 'c-3', name: 'Math', fee: 7000, discount: 1050, payable: 5950 },
      ],
    },
    warnings,
  }
}

function useStudentApi(respond?: (input: AdmitStudentInput) => Response) {
  const requests: AdmitStudentInput[] = []
  server.use(
    mock.get(`${API}/programs`, () => HttpResponse.json([hsc])),
    mock.post(`${API}/students`, async ({ request }) => {
      const body = (await request.json()) as AdmitStudentInput
      requests.push(body)
      return respond?.(body) ?? HttpResponse.json(admitted(body), { status: 201 })
    }),
  )
  return requests
}

function renderPage() {
  localStorage.setItem('feeledger.selectedBranchId', 'b-1')
  return renderWithProviders(<AdmissionPage />, { route: '/admission' })
}

async function fillValid(user: ReturnType<typeof userEvent.setup>) {
  await user.type(await screen.findByLabelText('Student name'), '  Rahim   Uddin ')
  await user.type(screen.getByLabelText('Mobile'), '+880 1712-345678')
  await user.selectOptions(screen.getByLabelText('Program'), 'HSC 2027')
  await user.clear(screen.getByLabelText('Discount (%)'))
  await user.type(screen.getByLabelText('Discount (%)'), '15')
}

const preview = () => within(screen.getByRole('region', { name: 'Fee preview' }))

describe('Admission', () => {
  it('asks for a branch before showing the form', () => {
    useStudentApi()
    renderWithProviders(<AdmissionPage />)
    expect(screen.getByText('Select your branch first.')).toBeInTheDocument()
  })

  it('shows the desk branch, read-only, as the admission branch', async () => {
    useStudentApi()
    server.use(
      mock.get(`${API}/branches`, () =>
        HttpResponse.json([{ id: 'b-1', name: 'Mirpur', code: '001', createdAt: at }]),
      ),
    )
    renderPage()

    const branch = await screen.findByLabelText('Admission branch')
    await waitFor(() => expect(branch).toHaveValue('Mirpur (001)'))
    expect(branch).toHaveAttribute('readonly')
  })

  it('ticks every course of the chosen program and previews the fees live', async () => {
    useStudentApi()
    const user = userEvent.setup()
    renderPage()
    await fillValid(user)

    expect(screen.getByRole('checkbox', { name: /Physics/ })).toBeChecked()
    expect(preview().getByTestId('total-fee')).toHaveTextContent('৳ 18,000')
    expect(preview().getByTestId('total-discount')).toHaveTextContent('৳ 2,700')
    expect(preview().getByTestId('total-payable')).toHaveTextContent('৳ 15,300')

    await user.click(screen.getByRole('checkbox', { name: /Math/ }))
    expect(preview().getByTestId('total-fee')).toHaveTextContent('৳ 11,000')
    expect(preview().getByTestId('total-discount')).toHaveTextContent('৳ 1,650')
    expect(preview().queryByText('Math')).not.toBeInTheDocument()

    await user.clear(screen.getByLabelText('Discount (%)'))
    await user.type(screen.getByLabelText('Discount (%)'), '12.345')
    expect(screen.getByText('Enter a valid discount to see the fees.')).toBeInTheDocument()
  })

  it('previews BR-04 rounding exactly like the server: 583 at 15% is 87', async () => {
    server.use(
      mock.get(`${API}/programs`, () =>
        HttpResponse.json([
          {
            ...hsc,
            courses: [
              course('c-1', 'A', 194, 0),
              course('c-2', 'B', 194, 1),
              course('c-3', 'C', 195, 2),
            ],
          },
        ]),
      ),
    )
    const user = userEvent.setup()
    renderPage()
    await fillValid(user)

    expect(preview().getByTestId('total-discount')).toHaveTextContent('৳ 87')
    expect(preview().getByTestId('total-payable')).toHaveTextContent('৳ 496')
  })

  it('admits with the selected branch and shows the saved breakdown', async () => {
    const requests = useStudentApi()
    const user = userEvent.setup()
    renderPage()
    await fillValid(user)

    await user.click(screen.getByRole('button', { name: 'Admit student' }))

    const result = await screen.findByRole('region', { name: 'Admission saved' })
    expect(requests).toEqual([
      {
        name: 'Rahim Uddin',
        mobile: '01712345678',
        programId: 'p-1',
        courseIds: ['c-1', 'c-2', 'c-3'],
        discountPercent: 15,
        branchId: 'b-1',
      },
    ])
    expect(within(result).getByText('0012600001')).toBeInTheDocument()
    expect(within(result).getByTestId('total-payable')).toHaveTextContent('৳ 15,300')
    // Straight to the payment form, with the cursor in the amount (#pay).
    expect(within(result).getByRole('link', { name: 'Add payment' })).toHaveAttribute(
      'href',
      '/students/s-1#pay',
    )
    expect(screen.getByText('Rahim Uddin admitted as 0012600001')).toBeInTheDocument()

    await user.click(within(result).getByRole('button', { name: 'Admit another student' }))
    expect(await screen.findByLabelText('Student name')).toHaveValue('')
  })

  it('shows a duplicate-mobile warning without blocking the admission', async () => {
    useStudentApi((input) =>
      HttpResponse.json(
        admitted(input, [
          {
            code: 'DUPLICATE_MOBILE_IN_PROGRAM',
            message: 'Mobile 01712345678 is already used in this program by Karim (0012600001).',
          },
        ]),
        { status: 201 },
      ),
    )
    const user = userEvent.setup()
    renderPage()
    await fillValid(user)
    await user.click(screen.getByRole('button', { name: 'Admit student' }))

    const result = await screen.findByRole('region', { name: 'Admission saved' })
    expect(within(result).getByRole('alert')).toHaveTextContent('already used in this program')
  })

  it('validates before calling the server', async () => {
    const requests = useStudentApi()
    const user = userEvent.setup()
    renderPage()
    await user.type(await screen.findByLabelText('Mobile'), '0171234567')
    await user.selectOptions(screen.getByLabelText('Program'), 'HSC 2027')
    for (const name of [/Physics/, /Chemistry/, /Math/])
      await user.click(screen.getByRole('checkbox', { name }))
    await user.clear(screen.getByLabelText('Discount (%)'))
    await user.type(screen.getByLabelText('Discount (%)'), '100.5')

    await user.click(screen.getByRole('button', { name: 'Admit student' }))

    expect(await screen.findByText('Name is required.')).toBeInTheDocument()
    expect(screen.getByLabelText('Mobile')).toHaveAccessibleDescription(
      'Mobile must be a Bangladeshi mobile number like 01712345678.',
    )
    expect(screen.getByText('Choose at least one course.')).toBeInTheDocument()
    expect(screen.getByLabelText('Discount (%)')).toHaveAccessibleDescription(
      'Discount must be between 0 and 100 with at most 2 decimal places.',
    )
    expect(requests).toHaveLength(0)
  })

  it('shows server field errors next to their fields', async () => {
    useStudentApi(() =>
      problem(422, {
        code: 'COURSE_NOT_IN_PROGRAM',
        detail: '1 chosen course(s) are not part of HSC 2027.',
        errors: { 'courseIds[1]': ['This course is not part of HSC 2027.'] },
      }),
    )
    const user = userEvent.setup()
    renderPage()
    await fillValid(user)
    await user.click(screen.getByRole('button', { name: 'Admit student' }))

    const courses = screen.getByRole('group', { name: 'Courses' })
    await waitFor(() =>
      expect(courses).toHaveAccessibleDescription('This course is not part of HSC 2027.'),
    )
    expect(screen.queryByRole('region', { name: 'Admission saved' })).not.toBeInTheDocument()
  })
})

describe('normalizeMobile', () => {
  it.each([
    ['01712345678', '01712345678'],
    ['+8801712345678', '01712345678'],
    ['8801712345678', '01712345678'],
    [' 017-1234 5678 ', '01712345678'],
    ['01212345678', null],
    ['0171234567', null],
    ['017123456789', null],
    ['01712a45678', null],
    ['+', null],
  ])('%s → %s', (input, expected) => expect(normalizeMobile(input)).toBe(expected))
})
