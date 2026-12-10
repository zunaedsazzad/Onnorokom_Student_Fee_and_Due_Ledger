import { z } from 'zod'

/** Mirrors the server validators (NFR-09); the server stays the authority. */
export const PROGRAM_NAME_MAX = 150
export const COURSE_NAME_MAX = 100
export const MAX_COURSES = 50
export const MAX_FEE = 10_000_000

export const normalizeName = (name: string) => name.trim().replace(/\s+/g, ' ')

/** A fee typed as text: whole taka, 0 to 1 crore. */
export const feeField = z
  .string()
  .trim()
  .min(1, 'Fee is required.')
  .regex(/^\d+$/, 'Fee must be a whole number of taka.')
  .transform(Number)
  .refine((fee) => fee <= MAX_FEE, 'Fee must be between 0 and 10,000,000 taka.')

const nameField = (label: string, max: number) =>
  z
    .string()
    .transform(normalizeName)
    .pipe(
      z
        .string()
        .min(1, `${label} is required.`)
        .max(max, `${label} can be at most ${max} characters.`),
    )

export const createProgramSchema = z.object({
  name: nameField('Name', PROGRAM_NAME_MAX),
  courses: z
    .array(z.object({ name: nameField('Course name', COURSE_NAME_MAX), fee: feeField }))
    .min(1, 'Add at least one course.')
    .max(MAX_COURSES, `A program can have at most ${MAX_COURSES} courses.`)
    .superRefine((courses, ctx) => {
      const seen = new Set<string>()
      courses.forEach((course, i) => {
        const key = course.name.toLowerCase()
        if (key && seen.has(key))
          ctx.addIssue({
            code: 'custom',
            path: [i, 'name'],
            message: `Course "${course.name}" is already in this program.`,
          })
        seen.add(key)
      })
    }),
})

export type CreateProgramForm = z.input<typeof createProgramSchema>

export const changeFeeSchema = z.object({ fee: feeField })
export type ChangeFeeForm = z.input<typeof changeFeeSchema>
