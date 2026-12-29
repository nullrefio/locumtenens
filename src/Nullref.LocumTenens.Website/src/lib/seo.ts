import type { Discipline, JobListItem, RateBenchmark, Specialty, StateInfo } from './types'

/**
 * Every URL the site produces is built here.
 *
 * The shapes match LocumTenens's own — `/allergy-jobs/dnp/arkansas/job-4K9QXTA2`
 * is exactly what the live site serves — because the point of the rebuild is to
 * keep the inbound links and the indexed URL structure intact while replacing what
 * sits behind them. Nothing else in the app should assemble a path by hand.
 *
 * What changes is the *routing*: on the live site a specialty page like
 * `/neurology-careers` is a content stub whose "Search jobs" button dumps you on a
 * generic search screen with your specialty forgotten. Here, every one of these
 * routes lands on real, filtered results — no click-through, no lost context.
 */

/** `/allergy-jobs` — every open job in one specialty. */
export function specialtyPath(specialty: Pick<Specialty, 'slug'>): string {
  return `/${specialty.slug}-jobs`
}

/** `/allergy-jobs/arkansas` — the specialty-in-a-state page, the highest-intent query there is. */
export function specialtyStatePath(specialty: Pick<Specialty, 'slug'>, state: Pick<StateInfo, 'slug'>): string {
  return `/${specialty.slug}-jobs/${state.slug}`
}

/** `/nurse-practitioner-jobs` — every open job for one credential. */
export function disciplinePath(discipline: Pick<Discipline, 'slug'>): string {
  return `/${discipline.slug}-jobs`
}

export function disciplineStatePath(discipline: Pick<Discipline, 'slug'>, state: Pick<StateInfo, 'slug'>): string {
  return `/${discipline.slug}-jobs/${state.slug}`
}

/** `/jobs?stateFilter=…` — the state hub routes through search rather than owning a slug of its own. */
export function statePath(state: Pick<StateInfo, 'slug'>): string {
  return `/locations/${state.slug}`
}

/**
 * `/allergy-jobs/dnp/arkansas/job-4K9QXTA2` — the canonical job URL, four segments,
 * matching the live site.
 */
export function jobPath(job: Pick<JobListItem, 'specialtySlug' | 'disciplineSlug' | 'stateSlug' | 'referenceId'>): string {
  return `/${job.specialtySlug}-jobs/${job.disciplineSlug}/${job.stateSlug}/job-${job.referenceId}`
}

export function facilityPath(slug: string): string {
  return `/facilities/${slug}`
}

/** `/walkthrough` — the narrated platform walkthrough video page. */
export function walkthroughPath(): string {
  return '/walkthrough'
}

/** `/lt/{slug}` — a clinician's public profile page, the LinkedIn-style read anyone can open. */
export function clinicianProfilePath(slug: string): string {
  return `/lt/${slug}`
}

/**
 * First path segments owned by an explicit route in `App.tsx`. The SEO catch-alls (`/:slug`,
 * `/:slug/:stateSlug`) sit below all of these, so a specialty or discipline slug equal to one of
 * them would be unreachable. Kept here so the list sits next to the builders, and so a test can
 * pin it. The backend side (`SeoSlug` / the taxonomy seeder) has no equivalent check today.
 */
export const RESERVED_SEGMENTS: readonly string[] = [
  'about',
  'about-us',
  'admin',
  'advanced-practitioners',
  'career-center',
  'clinician',
  'contact',
  'employers',
  'facilities',
  'facility',
  'jobs',
  'licensing',
  'locations',
  'locum-agency',
  'lt',
  'market',
  'news',
  'online-experience',
  'pay',
  'privacy',
  'professions',
  'residents',
  'sitemap',
  'specialties',
  'terms',
  'walkthrough',
]

export function isReservedSegment(segment: string): boolean {
  return RESERVED_SEGMENTS.includes(segment.toLowerCase())
}

/** `/licensing` — the License Planner tool. */
export function licensingPath(): string {
  return '/licensing'
}

/** `/licensing/nurse-practitioner` — one credential's compacts and member states. */
export function licensingDisciplinePath(discipline: Pick<Discipline, 'slug'>): string {
  return `/licensing/${discipline.slug}`
}

/** `/licensing/nurse-practitioner/texas` — how to get that license. */
export function licensingStatePath(discipline: Pick<Discipline, 'slug'>, state: Pick<StateInfo, 'slug'>): string {
  return `/licensing/${discipline.slug}/${state.slug}`
}

/** The add-license form on the credentials page, opened with a state and credential already chosen. */
export function addLicensePath(stateSlug: string, disciplineSlug?: string): string {
  const sp = new URLSearchParams({ addLicense: stateSlug })
  if (disciplineSlug) sp.set('discipline', disciplineSlug)
  return `/clinician/credentials?${sp.toString()}`
}

/**
 * `/market` — real public market data beside the demo listings. A view is a link:
 * `/market?profession=anesthesiology&year=2038`. Both are optional; the page defaults them.
 */
export function marketPath(view?: { profession?: string; year?: number; scatter?: string }): string {
  const sp = new URLSearchParams()
  if (view?.profession) sp.set('profession', view.profession)
  if (view?.year) sp.set('year', String(view.year))
  if (view?.scatter) sp.set('scatter', view.scatter)
  const qs = sp.toString()
  return qs ? `/market?${qs}` : '/market'
}

/** `/market/texas` — the county shortage map for one state. */
export function marketStatePath(state: Pick<StateInfo, 'slug'>): string {
  return `/market/${state.slug}`
}

/** `/jobs`-style search narrowed to a state's shortage-area postings: the state hub with the filter on. */
export function shortageJobsPath(state: Pick<StateInfo, 'slug'>): string {
  return `/locations/${state.slug}?shortage=1`
}

/** `/pay` — the Rate Benchmarks tool. */
export function payPath(): string {
  return '/pay'
}

/** `/pay/nurse-practitioner` or `/pay/allergy` — one credential's or one specialty's pay. */
export function payTopicPath(topic: Pick<Specialty, 'slug'> | Pick<Discipline, 'slug'>): string {
  return `/pay/${topic.slug}`
}

/** `/pay/allergy/arkansas` — a specialty (or credential) in a state, the query people actually make. */
export function payStatePath(
  topic: Pick<Specialty, 'slug'> | Pick<Discipline, 'slug'>,
  state: Pick<StateInfo, 'slug'>,
): string {
  return `/pay/${topic.slug}/${state.slug}`
}

/** `/pay/calculator` — the weekly pay calculator on a page of its own. */
export function payCalculatorPath(): string {
  return '/pay/calculator'
}

/** Strips the `job-` prefix the public URL carries. */
export function referenceIdFromSegment(segment: string): string {
  return segment.startsWith('job-') ? segment.slice(4) : segment
}

/* -------------------------------------------------------------- page metadata */

interface Meta {
  title: string
  description: string
}

export function specialtyMeta(specialty: Specialty, count: number, state?: StateInfo): Meta {
  const where = state ? ` in ${state.name}` : ''
  const n = count > 0 ? `${count.toLocaleString('en-US')} ` : ''
  return {
    title: `${specialty.name} Jobs${where} | LocumTenens`,
    description:
      `Browse ${n}open ${specialty.name.toLowerCase()} locum tenens and permanent jobs${where}. ` +
      `Pay, dates, schedule and facility shown on every posting — apply directly, no recruiter gate.`,
  }
}

export function disciplineMeta(discipline: Discipline, count: number, state?: StateInfo): Meta {
  const where = state ? ` in ${state.name}` : ''
  const n = count > 0 ? `${count.toLocaleString('en-US')} ` : ''
  return {
    title: `${discipline.longName} Jobs${where} | LocumTenens`,
    description:
      `${n}open ${discipline.longName.toLowerCase()} positions${where} across every specialty. ` +
      `Filter by pay, dates and assignment length, and apply in one step.`,
  }
}

export function jobMeta(job: JobListItem): Meta {
  return {
    title: `${job.title} | LocumTenens`,
    description:
      `${job.specialty} ${job.jobType.toLowerCase()} position at ${job.facility} in ${job.city}, ${job.stateAbbr}. ` +
      `Job ${job.referenceId}.`,
  }
}

export function licensingMeta(): Meta {
  return {
    title: 'License Planner: where can you practise? | LocumTenens',
    description:
      'Pick your credential and the states you are licensed in to see where you can already work, where an ' +
      'interstate compact gives you a route, and what it takes to add a state. Not legal advice.',
  }
}

export function licensingDisciplineMeta(discipline: Discipline): Meta {
  return {
    title: `${discipline.longName} licensing and compacts | LocumTenens`,
    description:
      `Which interstate licensure compacts cover ${discipline.longName.toLowerCase()}s, which states are members ` +
      `and whether they are issuing yet. Check the official source before relying on it.`,
  }
}

export function licensingStateMeta(discipline: Discipline, state: StateInfo, board?: string | null): Meta {
  return {
    title: `How to get a ${state.name} ${discipline.longName.toLowerCase()} license | LocumTenens`,
    description:
      `${discipline.longName} licensing in ${state.name}` +
      `${board ? ` through the ${board}` : ''}: what it takes, compact routes into the state, and open jobs. ` +
      `A proof of concept, not legal advice.`,
  }
}

export function payMeta(topic?: { name: string }, state?: StateInfo): Meta {
  if (!topic) {
    return {
      title: 'Locum Tenens and Travel Pay Data | LocumTenens',
      description:
        'Typical advertised pay by specialty and state, a weekly pay calculator and the federal per diem, ' +
        'worked out from the open postings on this board. Advertised pay, not pay received.',
    }
  }
  const where = state ? ` in ${state.name}` : ''
  return {
    title: `${topic.name} Pay${where} | LocumTenens`,
    description:
      `The typical range of advertised pay for ${topic.name.toLowerCase()} jobs${where}, from the open postings on ` +
      `this board, with how it has moved over recent weeks. Advertised pay, not pay received.`,
  }
}

export function marketMeta(): Meta {
  return {
    title: 'Healthcare Workforce Market Data | LocumTenens',
    description:
      'Public data on where clinicians are projected to be short, how much nursing homes and hospitals buy from ' +
      'agencies, what staff earn and what living costs, state by state, with every source and licence named. ' +
      'The job listings on this site are demo data; these figures are not.',
  }
}

export function marketStateMeta(stateName: string): Meta {
  return {
    title: `${stateName} Healthcare Shortage Areas by County | LocumTenens`,
    description:
      `Which ${stateName} counties HRSA designates as primary care, mental health and dental health professional ` +
      `shortage areas, with each county's score and the source and date of the data. The job listings on this ` +
      `site are demo data; the designations are not.`,
  }
}

export function payCalculatorMeta(): Meta {
  return {
    title: 'Locum and Travel Pay Calculator | LocumTenens',
    description:
      'Work out the weekly gross, stipend share, contract total and blended hourly rate of a locum or travel ' +
      'package. Gross amounts only, no tax estimate, nothing stored.',
  }
}

/**
 * JSON-LD for a pay page, built only from what the API returned. A schema.org `Occupation` with
 * `estimatedSalary` is the closest published shape for "typical pay"; every field that is
 * missing is left out rather than filled, and a market with no data yields null (no markup at
 * all beats markup that states a number nobody measured).
 */
export function payJsonLd(b: RateBenchmark, name: string, state?: { name: string } | null): Record<string, unknown> | null {
  if (!b.hasData || b.p25 == null || b.p75 == null) return null
  const unit = { Hour: 'HOUR', Day: 'DAY', Week: 'WEEK', Year: 'YEAR' }[b.compUnit]
  return {
    '@context': 'https://schema.org',
    '@type': 'Occupation',
    name,
    ...(state ? { occupationLocation: { '@type': 'State', name: state.name } } : {}),
    estimatedSalary: {
      '@type': 'MonetaryAmountDistribution',
      name: 'Advertised pay on LocumTenens',
      currency: 'USD',
      duration: unit,
      percentile25: b.p25,
      ...(b.median != null ? { median: b.median } : {}),
      percentile75: b.p75,
    },
  }
}

/** Puts a JSON-LD block in the document head; replaces the previous one. Null removes it. */
export function applyJsonLd(data: Record<string, unknown> | null): void {
  if (typeof document === 'undefined') return
  const id = 'page-jsonld'
  document.getElementById(id)?.remove()
  if (!data) return
  const tag = document.createElement('script')
  tag.id = id
  tag.type = 'application/ld+json'
  tag.textContent = JSON.stringify(data)
  document.head.appendChild(tag)
}

/**
 * Sets the document title and meta description.
 *
 * This is a single-page app, so nothing sets these for us on navigation. Server-side
 * rendering would be the right answer for a production SEO site and is the known gap
 * here — see the website AGENTS.md. The `smoke` script renders every route through
 * `renderToString` to prove the pages at least produce correct HTML.
 */
export function applyMeta(meta: Meta): void {
  if (typeof document === 'undefined') return
  document.title = meta.title
  let tag = document.querySelector('meta[name="description"]')
  if (!tag) {
    tag = document.createElement('meta')
    tag.setAttribute('name', 'description')
    document.head.appendChild(tag)
  }
  tag.setAttribute('content', meta.description)
}
