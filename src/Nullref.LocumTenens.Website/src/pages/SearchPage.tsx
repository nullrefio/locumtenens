import { useEffect } from 'react'
import { FilterPanel, ResultsView } from '../components/Results'
import { SaveSearchButton } from '../components/SaveSearchButton'
import { useJobSearch } from '../lib/jobSearch'
import { applyMeta } from '../lib/seo'

/** The unfiltered search. Every SEO landing page is this page with one filter locked. */
export function SearchPage() {
  const search = useJobSearch()

  useEffect(() => {
    applyMeta({
      title: 'Search Locum Tenens & Permanent Jobs | LocumTenens',
      description:
        'Filter every open position by specialty, credential, state, pay, assignment length and date posted. Apply directly to the facilities hiring.',
    })
  }, [])

  return (
    <main>
      <div className="page-banner">
        <div className="container">
          <h1>Search jobs</h1>
          <p className="lede">
            Filter by specialty, credential, location, pay and assignment length. Every posting shows what it pays and
            when it runs before you open it.
          </p>
        </div>
      </div>

      <div className="container results-layout">
        <FilterPanel search={search} />
        <div>
          <ResultsView search={search} saveSearch={<SaveSearchButton filters={search.filters} />} />
        </div>
      </div>
    </main>
  )
}
