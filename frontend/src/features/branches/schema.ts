import { z } from 'zod'

/** Same rules as the server's CreateBranchRequestValidator (NFR-09); the server stays the authority. */
export const NAME_MAX = 100

export const normalizeBranchName = (name: string) => name.trim().replace(/\s+/g, ' ')

export const createBranchSchema = z.object({
  name: z
    .string()
    .transform(normalizeBranchName)
    .pipe(
      z
        .string()
        .min(1, 'Name is required.')
        .max(NAME_MAX, `Name can be at most ${NAME_MAX} characters.`),
    ),
  code: z
    .string()
    .trim()
    .regex(/^\d{3}$/, 'Code must be 3 digits from 001 to 999, e.g. 001.')
    .refine((code) => code !== '000', 'Code must be 3 digits from 001 to 999, e.g. 001.'),
})

export type CreateBranchForm = z.input<typeof createBranchSchema>
export type CreateBranchValues = z.output<typeof createBranchSchema>
