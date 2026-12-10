import { z } from 'zod'
import { normalizeName } from '@/features/programs/schema'
import { toBasisPoints } from '@/shared/lib/fees'

/** Mirrors the server validators (NFR-09); the server stays the authority. */
export const STUDENT_NAME_MAX = 100

/**
 * Bangladeshi mobile → `01XXXXXXXXX`, or null. Same rules as the server's MobileNumber: spaces and
 * dashes allowed, a leading + allowed, the 880 country code dropped.
 */
export function normalizeMobile(input: string): string | null {
  const trimmed = input.trim()
  if (!/^\+?[\d -]+$/.test(trimmed)) return null
  let digits = trimmed.replace(/\D/g, '')
  if (digits.length === 13 && digits.startsWith('880')) digits = digits.slice(2)
  return /^01[3-9]\d{8}$/.test(digits) ? digits : null
}

export const admissionSchema = z.object({
  name: z
    .string()
    .transform(normalizeName)
    .pipe(
      z
        .string()
        .min(1, 'Name is required.')
        .max(STUDENT_NAME_MAX, `Name can be at most ${STUDENT_NAME_MAX} characters.`),
    ),
  mobile: z
    .string()
    .trim()
    .min(1, 'Mobile is required.')
    .transform((value, ctx) => {
      const mobile = normalizeMobile(value)
      if (mobile === null) {
        ctx.addIssue({
          code: 'custom',
          message: 'Mobile must be a Bangladeshi mobile number like 01712345678.',
        })
        return z.NEVER
      }
      return mobile
    }),
  programId: z.string().min(1, 'Choose a program.'),
  courseIds: z.array(z.string()).min(1, 'Choose at least one course.'),
  discountPercent: z
    .string()
    .trim()
    .min(1, 'Discount is required (use 0 for none).')
    .refine(
      (value) => toBasisPoints(value) !== null,
      'Discount must be between 0 and 100 with at most 2 decimal places.',
    )
    .transform(Number),
})

export type AdmissionForm = z.input<typeof admissionSchema>
export type AdmissionValues = z.output<typeof admissionSchema>
