import { createContext, useContext, useEffect, useMemo, useState } from 'react'
import type { ReactNode } from 'react'
import { fetchDisciplines, fetchFacets, fetchJobTypes, fetchRegions, fetchSpecialties, fetchStates } from './api'
import type { Discipline, Facets, JobTypeInfo, RegionInfo, Specialty, StateInfo } from './types'

/**
 * The taxonomy, fetched once per page load and shared by everything that needs it.
 *
 * Six requests on mount rather than six per component: the specialty list alone is
 * 257 rows and it is read by the header menu, every filter panel, the job form and
 * every SEO route's slug resolver. Fetching them concurrently and holding them here
 * is the difference between one round of requests and thirty.
 *
 * Live job counts (`facets`) arrive in the same pass. They are what make the
 * navigation honest: a specialty link that says "Family Practice 812" is a promise
 * the results page can keep, and one that says nothing is how the original site
 * ends up with menu entries leading to empty pages.
 */
interface LookupValue {
  disciplines: Discipline[]
  specialties: Specialty[]
  states: StateInfo[]
  regions: RegionInfo[]
  jobTypes: JobTypeInfo[]
  facets: Facets | null
  loading: boolean
  failed: boolean

  specialtyBySlug: (slug: string) => Specialty | undefined
  disciplineBySlug: (slug: string) => Discipline | undefined
  stateBySlug: (slug: string) => StateInfo | undefined
  jobCountForSpecialty: (id: string) => number
  jobCountForDiscipline: (id: string) => number
  jobCountForState: (id: string) => number
}

const LookupContext = createContext<LookupValue | null>(null)

/** `/allergy-jobs` resolves against the stored slug `allergy`. */
function stripJobs(slug: string): string {
  return slug.endsWith('-jobs') ? slug.slice(0, -5) : slug
}

export function LookupProvider({ children }: { children: ReactNode }) {
  const [disciplines, setDisciplines] = useState<Discipline[]>([])
  const [specialties, setSpecialties] = useState<Specialty[]>([])
  const [states, setStates] = useState<StateInfo[]>([])
  const [regions, setRegions] = useState<RegionInfo[]>([])
  const [jobTypes, setJobTypes] = useState<JobTypeInfo[]>([])
  const [facets, setFacets] = useState<Facets | null>(null)
  const [loading, setLoading] = useState(true)
  const [failed, setFailed] = useState(false)

  useEffect(() => {
    let cancelled = false

    Promise.all([
      fetchDisciplines(),
      fetchSpecialties(),
      fetchStates(),
      fetchRegions(),
      fetchJobTypes(),
      fetchFacets(),
    ])
      .then(([d, sp, st, rg, jt, fc]) => {
        if (cancelled) return
        setDisciplines(d.items)
        setSpecialties(sp.items)
        setStates(st.items)
        setRegions(rg.items)
        setJobTypes(jt.items)
        setFacets(fc)
        setLoading(false)
      })
      .catch(() => {
        if (cancelled) return
        // The site still renders without the taxonomy — filters degrade to text
        // search and the SEO routes 404 — so this is a banner, not a crash screen.
        setFailed(true)
        setLoading(false)
      })

    return () => {
      cancelled = true
    }
  }, [])

  const value = useMemo<LookupValue>(() => {
    const specialtyMap = new Map(specialties.map((x) => [x.slug, x]))
    const disciplineMap = new Map(disciplines.map((x) => [x.slug, x]))
    const disciplineCodeMap = new Map(disciplines.map((x) => [x.code.toLowerCase(), x]))
    const stateMap = new Map(states.map((x) => [x.slug, x]))
    const stateAbbrMap = new Map(states.map((x) => [x.abbr.toLowerCase(), x]))

    const specialtyCounts = new Map((facets?.specialties ?? []).map((x) => [x.id, x.count]))
    const disciplineCounts = new Map((facets?.disciplines ?? []).map((x) => [x.id, x.count]))
    const stateCounts = new Map((facets?.states ?? []).map((x) => [x.id, x.count]))

    return {
      disciplines,
      specialties,
      states,
      regions,
      jobTypes,
      facets,
      loading,
      failed,
      specialtyBySlug: (slug) => specialtyMap.get(stripJobs(slug)),
      // A job detail URL carries the raw credential (`/…/dnp/…`) while a landing
      // page carries the spelled-out slug (`/nurse-practitioner-jobs`); both have
      // to land on the same discipline.
      disciplineBySlug: (slug) => {
        const key = stripJobs(slug)
        return disciplineMap.get(key) ?? disciplineCodeMap.get(key.toLowerCase())
      },
      stateBySlug: (slug) => stateMap.get(slug) ?? stateAbbrMap.get(slug.toLowerCase()),
      jobCountForSpecialty: (id) => specialtyCounts.get(id) ?? 0,
      jobCountForDiscipline: (id) => disciplineCounts.get(id) ?? 0,
      jobCountForState: (id) => stateCounts.get(id) ?? 0,
    }
  }, [disciplines, specialties, states, regions, jobTypes, facets, loading, failed])

  return <LookupContext.Provider value={value}>{children}</LookupContext.Provider>
}

export function useLookups(): LookupValue {
  const ctx = useContext(LookupContext)
  if (!ctx) throw new Error('useLookups must be used within a LookupProvider')
  return ctx
}
