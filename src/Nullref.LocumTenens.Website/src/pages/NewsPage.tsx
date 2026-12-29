import { useEffect, useState } from 'react'
import { Link, useParams } from 'react-router-dom'
import { Breadcrumb } from '../components/Breadcrumb'
import { Icon } from '../components/Icons'
import { EmptyState, Notice, SkeletonLines, TextInput } from '../components/ui'
import { NotFoundPage } from './NotFoundPage'
import { ApiError, fetchNewsArticle, searchNews } from '../lib/api'
import { formatLongDate } from '../lib/format'
import { applyMeta } from '../lib/seo'
import type { NewsArticle, NewsArticleListItem } from '../lib/types'

// No paging on this page by design -- it's a grid that grows with the
// article count, so ask the API for everything in one request.
const ALL_ARTICLES_PAGE_SIZE = 200

/**
 * The News list, newest first. The articles are fictional ones written for this mock site and
 * seeded by MockData.
 */
export function NewsPage() {
  const [search, setSearch] = useState('')
  const [result, setResult] = useState<{ items: NewsArticleListItem[]; totalItems: number } | null>(null)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    applyMeta({
      title: 'News | LocumTenens',
      description: 'Press releases and company announcements from LocumTenens.',
    })
  }, [])

  useEffect(() => {
    let cancelled = false
    setResult(null)
    setError(null)

    searchNews({ search: search || undefined, pageNumber: 1, pageSize: ALL_ARTICLES_PAGE_SIZE })
      .then((paged) => {
        if (cancelled) return
        setResult({ items: paged.items, totalItems: paged.totalItems })
      })
      .catch((err: Error) => !cancelled && setError(err instanceof ApiError ? err.message : 'Something went wrong.'))

    return () => {
      cancelled = true
    }
  }, [search])

  return (
    <main>
      <div className="page-banner">
        <div className="container">
          <Breadcrumb items={[{ label: 'Home', to: '/' }, { label: 'News' }]} />
          <h1>News</h1>
          <p className="lede">Press releases and company announcements from LocumTenens.</p>
        </div>
      </div>

      <section className="section">
        <div className="container">
          <div className="row" style={{ marginBottom: 20 }}>
            <TextInput
              placeholder="Search news…"
              value={search}
              onChange={(e) => setSearch(e.target.value)}
              aria-label="Search news"
            />
          </div>

          {error ? (
            <Notice tone="error">{error}</Notice>
          ) : result === null ? (
            <div className="card card-pad">
              <SkeletonLines count={5} />
            </div>
          ) : result.items.length === 0 ? (
            <div className="card">
              <EmptyState icon="list" title="No news articles found" />
            </div>
          ) : (
            <div className="grid grid-3 news-grid">
              {result.items.map((article) => (
                <Link key={article.newsArticleId} to={`/news/${article.slug}`} className="card card-pad news-card">
                  <span className="small muted" style={{ display: 'inline-flex', alignItems: 'center', gap: 6 }}>
                    <Icon name="calendar" size={13} />
                    {formatLongDate(article.postDate)}
                  </span>
                  <h2 style={{ fontSize: 18, margin: '6px 0' }}>{article.title}</h2>
                  {article.summary ? <p className="small muted">{article.summary}</p> : null}
                </Link>
              ))}
            </div>
          )}
        </div>
      </section>
    </main>
  )
}

/** One press release, in full. */
export function NewsArticlePage() {
  const { slug = '' } = useParams()
  const [article, setArticle] = useState<NewsArticle | null>(null)
  const [loading, setLoading] = useState(true)
  const [notFound, setNotFound] = useState(false)

  useEffect(() => {
    let cancelled = false
    setLoading(true)
    setNotFound(false)

    fetchNewsArticle(slug)
      .then((result) => {
        if (cancelled) return
        setArticle(result)
        setLoading(false)
        applyMeta({
          title: `${result.title} | LocumTenens`,
          description: result.summary ?? result.text[0] ?? 'News from LocumTenens.',
        })
      })
      .catch((err: unknown) => {
        if (cancelled) return
        if (err instanceof ApiError && err.status === 404) setNotFound(true)
        setLoading(false)
      })

    return () => {
      cancelled = true
    }
  }, [slug])

  if (notFound) return <NotFoundPage />

  return (
    <main>
      <div className="page-banner">
        <div className="container">
          <Breadcrumb items={[{ label: 'Home', to: '/' }, { label: 'News', to: '/news' }, { label: article?.title ?? 'Article' }]} />
          {loading || !article ? (
            <div style={{ maxWidth: 560 }}>
              <SkeletonLines count={2} />
            </div>
          ) : (
            <>
              <h1>{article.title}</h1>
              <p className="small muted" style={{ display: 'inline-flex', alignItems: 'center', gap: 6 }}>
                <Icon name="calendar" size={13} />
                {formatLongDate(article.postDate)}
              </p>
            </>
          )}
        </div>
      </div>

      <section className="section">
        <div className="container">
          {loading || !article ? (
            <div className="card card-pad">
              <SkeletonLines count={8} />
            </div>
          ) : (
            <div className="card card-pad stack" style={{ gap: 14 }}>
              {article.text.map((paragraph, index) => (
                <p key={index}>{paragraph}</p>
              ))}
              {article.sourceUrl ? (
                <a href={article.sourceUrl} target="_blank" rel="noreferrer" className="small" style={{ display: 'inline-flex', gap: 5 }}>
                  Original press release <Icon name="externalLink" size={13} />
                </a>
              ) : null}
            </div>
          )}
        </div>
      </section>
    </main>
  )
}
