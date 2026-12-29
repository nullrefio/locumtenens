import { afterEach, describe, expect, it, vi } from 'vitest'
import {
  RESERVED_SEGMENTS,
  addLicensePath,
  applyJsonLd,
  applyMeta,
  clinicianProfilePath,
  disciplineMeta,
  disciplinePath,
  disciplineStatePath,
  facilityPath,
  isReservedSegment,
  jobMeta,
  jobPath,
  licensingDisciplinePath,
  licensingMeta,
  licensingPath,
  licensingStateMeta,
  licensingStatePath,
  marketMeta,
  marketPath,
  marketStatePath,
  shortageJobsPath,
  payCalculatorMeta,
  payCalculatorPath,
  payJsonLd,
  payMeta,
  payPath,
  payStatePath,
  payTopicPath,
  referenceIdFromSegment,
  specialtyMeta,
  specialtyPath,
  specialtyStatePath,
  statePath,
} from './seo'
import type { Discipline, JobListItem, Specialty, StateInfo } from './types'

const allergy = { slug: 'allergy', name: 'Allergy' } as Specialty
const np = { slug: 'nurse-practitioner', longName: 'Nurse Practitioner' } as Discipline
const arkansas = { slug: 'arkansas', name: 'Arkansas' } as StateInfo

describe('public URLs', () => {
  it('builds the specialty and discipline landing paths', () => {
    expect(specialtyPath(allergy)).toBe('/allergy-jobs')
    expect(specialtyStatePath(allergy, arkansas)).toBe('/allergy-jobs/arkansas')
    expect(disciplinePath(np)).toBe('/nurse-practitioner-jobs')
    expect(disciplineStatePath(np, arkansas)).toBe('/nurse-practitioner-jobs/arkansas')
  })

  it('builds the state, facility and clinician profile paths', () => {
    expect(statePath(arkansas)).toBe('/locations/arkansas')
    expect(facilityPath('mercy-hospital')).toBe('/facilities/mercy-hospital')
    expect(clinicianProfilePath('jane-doe')).toBe('/lt/jane-doe')
  })

  it('builds the four-segment job URL the live site serves', () => {
    const job = {
      specialtySlug: 'allergy',
      disciplineSlug: 'dnp',
      stateSlug: 'arkansas',
      referenceId: '4K9QXTA2',
    }
    expect(jobPath(job)).toBe('/allergy-jobs/dnp/arkansas/job-4K9QXTA2')
  })

  it('uses the reference id, never a GUID-like id field', () => {
    const job = {
      specialtySlug: 'allergy',
      disciplineSlug: 'dnp',
      stateSlug: 'arkansas',
      referenceId: '4K9QXTA2',
      jobId: '6f1c1f5e-2b0e-4b53-9d2a-0b7c9a8e1d11',
    }
    expect(jobPath(job)).not.toContain(job.jobId)
  })
})

describe('referenceIdFromSegment', () => {
  it('strips the job- prefix', () => {
    expect(referenceIdFromSegment('job-4K9QXTA2')).toBe('4K9QXTA2')
  })

  it('leaves a bare reference id alone', () => {
    expect(referenceIdFromSegment('4K9QXTA2')).toBe('4K9QXTA2')
    expect(referenceIdFromSegment('xjob-4K9QXTA2')).toBe('xjob-4K9QXTA2')
  })

  it('round-trips with jobPath', () => {
    const job = {
      specialtySlug: 'cardiology',
      disciplineSlug: 'physician',
      stateSlug: 'new-york',
      referenceId: 'Z7Q2M1',
    }
    const last = jobPath(job).split('/').pop() ?? ''
    expect(referenceIdFromSegment(last)).toBe(job.referenceId)
  })
})

describe('page metadata', () => {
  it('specialtyMeta names the specialty, state and count', () => {
    const meta = specialtyMeta(allergy, 1234, arkansas)
    expect(meta.title).toBe('Allergy Jobs in Arkansas | LocumTenens')
    expect(meta.description).toMatch(
      /^Browse 1,234 open allergy locum tenens and permanent jobs in Arkansas\. /,
    )
  })

  it('specialtyMeta omits the count when there is none and the state when not given', () => {
    const meta = specialtyMeta(allergy, 0)
    expect(meta.title).toBe('Allergy Jobs | LocumTenens')
    expect(meta.description).toMatch(/^Browse open allergy locum tenens and permanent jobs\. /)
  })

  it('disciplineMeta uses the long name', () => {
    const meta = disciplineMeta(np, 42, arkansas)
    expect(meta.title).toBe('Nurse Practitioner Jobs in Arkansas | LocumTenens')
    expect(meta.description).toMatch(
      /^42 open nurse practitioner positions in Arkansas across every specialty\. /,
    )
    expect(disciplineMeta(np, 0).description).toMatch(/^open nurse practitioner positions across/)
  })

  it('jobMeta describes the posting and carries its reference id', () => {
    const job = {
      title: 'Locum Allergist',
      specialty: 'Allergy',
      jobType: 'Locum Tenens',
      facility: 'Mercy Hospital',
      city: 'Little Rock',
      stateAbbr: 'AR',
      referenceId: '4K9QXTA2',
    } as JobListItem
    expect(jobMeta(job)).toEqual({
      title: 'Locum Allergist | LocumTenens',
      description:
        'Allergy locum tenens position at Mercy Hospital in Little Rock, AR. Job 4K9QXTA2.',
    })
  })
})

describe('applyMeta', () => {
  afterEach(() => {
    vi.unstubAllGlobals()
  })

  it('does nothing without a document (server render)', () => {
    expect(() => applyMeta({ title: 't', description: 'd' })).not.toThrow()
  })

  it('sets the title and creates the description tag when it is missing', () => {
    const attrs: Record<string, string> = {}
    const tag = { setAttribute: (k: string, v: string) => (attrs[k] = v) }
    const appended: unknown[] = []
    const doc = {
      title: '',
      querySelector: () => null,
      createElement: () => tag,
      head: { appendChild: (el: unknown) => appended.push(el) },
    }
    vi.stubGlobal('document', doc)

    applyMeta({ title: 'Allergy Jobs | LocumTenens', description: 'Browse jobs.' })

    expect(doc.title).toBe('Allergy Jobs | LocumTenens')
    expect(appended).toEqual([tag])
    expect(attrs).toEqual({ name: 'description', content: 'Browse jobs.' })
  })

  it('updates an existing description tag rather than adding another', () => {
    const attrs: Record<string, string> = { name: 'description', content: 'old' }
    const tag = { setAttribute: (k: string, v: string) => (attrs[k] = v) }
    const createElement = vi.fn()
    const doc = { title: '', querySelector: () => tag, createElement, head: {} }
    vi.stubGlobal('document', doc)

    applyMeta({ title: 'New', description: 'new' })

    expect(createElement).not.toHaveBeenCalled()
    expect(attrs.content).toBe('new')
  })
})

describe('license planner URLs', () => {
  it('builds the three licensing paths', () => {
    expect(licensingPath()).toBe('/licensing')
    expect(licensingDisciplinePath(np)).toBe('/licensing/nurse-practitioner')
    expect(licensingStatePath(np, arkansas)).toBe('/licensing/nurse-practitioner/arkansas')
  })

  it('builds the add-license link the credentials page reads', () => {
    expect(addLicensePath('arkansas', 'nurse-practitioner')).toBe(
      '/clinician/credentials?addLicense=arkansas&discipline=nurse-practitioner',
    )
    expect(addLicensePath('arkansas')).toBe('/clinician/credentials?addLicense=arkansas')
  })

  it('reserves the licensing segment so no specialty slug can shadow it', () => {
    expect(RESERVED_SEGMENTS).toContain('licensing')
    expect(isReservedSegment('Licensing')).toBe(true)
    expect(isReservedSegment('allergy')).toBe(false)
  })

  it('builds page meta, naming the board only when there is one', () => {
    const state = { slug: 'texas', name: 'Texas' } as StateInfo
    expect(licensingMeta().title).toMatch(/License Planner/)
    expect(licensingStateMeta(np, state, 'Texas Board of Nursing').description).toMatch(/through the Texas Board of Nursing/)
    expect(licensingStateMeta(np, state).description).not.toMatch(/through the/)
  })
})

describe('pay URLs and metadata', () => {
  it('builds the tool, topic, state and calculator paths', () => {
    expect(payPath()).toBe('/pay')
    expect(payTopicPath(allergy)).toBe('/pay/allergy')
    expect(payTopicPath(np)).toBe('/pay/nurse-practitioner')
    expect(payStatePath(allergy, arkansas)).toBe('/pay/allergy/arkansas')
    expect(payCalculatorPath()).toBe('/pay/calculator')
  })

  it('keeps the first segment reserved so no specialty slug can shadow /pay', () => {
    expect(isReservedSegment('pay')).toBe(true)
  })

  it('titles a topic page, with and without a state', () => {
    expect(payMeta().title).toContain('Pay Data')
    expect(payMeta({ name: 'Allergy' }).title).toBe('Allergy Pay | LocumTenens')
    expect(payMeta({ name: 'Allergy' }, arkansas).title).toBe('Allergy Pay in Arkansas | LocumTenens')
    expect(payMeta({ name: 'Allergy' }, arkansas).description).toContain('Advertised pay, not pay received')
    expect(payCalculatorMeta().description).toContain('no tax estimate')
  })
})

describe('pay JSON-LD', () => {
  const base = { hasData: true, compUnit: 'Hour', p25: 85, median: 98, p75: 110, minimumPostings: 5 } as never

  it('is built only from API figures', () => {
    const ld = payJsonLd(base, 'Allergy', arkansas)!
    expect(ld['@type']).toBe('Occupation')
    expect(ld.occupationLocation).toEqual({ '@type': 'State', name: 'Arkansas' })
    expect(ld.estimatedSalary).toMatchObject({ currency: 'USD', duration: 'HOUR', percentile25: 85, median: 98, percentile75: 110 })
  })

  it('omits what is missing instead of filling it', () => {
    const ld = payJsonLd({ ...(base as object), median: null } as never, 'Allergy')!
    expect(ld).not.toHaveProperty('occupationLocation')
    expect(ld.estimatedSalary).not.toHaveProperty('median')
  })

  it('emits nothing at all for a market without data', () => {
    expect(payJsonLd({ ...(base as object), hasData: false, p25: null, p75: null } as never, 'Allergy')).toBeNull()
  })

  it('does nothing outside a browser', () => {
    expect(() => applyJsonLd({ a: 1 })).not.toThrow()
  })
})

describe('market URLs and metadata', () => {
  it('builds the hub path, with the view in the query string', () => {
    expect(marketPath()).toBe('/market')
    expect(marketPath({})).toBe('/market')
    expect(marketPath({ profession: 'anesthesiology' })).toBe('/market?profession=anesthesiology')
    expect(marketPath({ profession: 'nurse-practitioners', year: 2030, scatter: 'psychiatry' })).toBe(
      '/market?profession=nurse-practitioners&year=2030&scatter=psychiatry',
    )
  })

  it('keeps the first segment reserved so no specialty slug can shadow /market', () => {
    expect(isReservedSegment('market')).toBe(true)
  })

  it('says in the description that the listings are demo data and these figures are not', () => {
    expect(marketMeta().title).toContain('Market Data')
    expect(marketMeta().description).toContain('demo data')
  })
})

describe('market state paths', () => {
  it('builds the county map and the shortage-area search for a state', () => {
    expect(marketStatePath({ slug: 'texas' })).toBe('/market/texas')
    expect(shortageJobsPath({ slug: 'texas' })).toBe('/locations/texas?shortage=1')
  })
})
