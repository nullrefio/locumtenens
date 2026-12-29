import { useEffect, useRef, useState } from 'react'
import { Breadcrumb } from '../components/Breadcrumb'
import { Icon } from '../components/Icons'
import { WALKTHROUGH_VIDEO_URL } from '../lib/walkthrough'
import { applyMeta } from '../lib/seo'

/**
 * The platform walkthrough: a short description and the narrated video.
 *
 * The player is a plain native `<video controls>` in a rounded 16:9 frame, with
 * `preload="none"` and a poster frame — the same setup npidata.cc uses. Nothing of the
 * file is requested until the visitor presses play (the poster is a small image in `public/`).
 *
 * On top of that sits a loader, shown only while the video is actually waiting for data after
 * play is pressed: it covers the dead time before the first frame, and again if playback stalls.
 * It ignores pointer events, so the native controls stay usable underneath.
 */

const HIGHLIGHTS = [
  'A clinician searches by specialty and radius, reads the pay and dates, and applies with a short message',
  'A CV upload is read into work history, education, licenses and references',
  'The facility posts from a template, reviews the application and moves it through the pipeline',
  'Interview times are proposed, picked and confirmed, then the offer is made and answered in the site',
  'Messaging, hiring analytics and shared team accounts with roles',
]

export function WalkthroughPage() {
  const videoRef = useRef<HTMLVideoElement>(null)
  const [loading, setLoading] = useState(false)
  const [failed, setFailed] = useState(false)

  useEffect(() => {
    applyMeta({
      title: 'Platform Walkthrough | LocumTenens',
      description:
        'A narrated walkthrough of LocumTenens from both sides: how a clinician finds and applies for a job, and how a facility posts it, interviews and hires.',
    })
  }, [])

  function retry() {
    const video = videoRef.current
    if (!video) return
    setFailed(false)
    setLoading(true)
    video.load()
    video.play().catch(() => undefined)
  }

  return (
    <main>
      <div className="page-banner">
        <div className="container">
          <Breadcrumb items={[{ label: 'Home', to: '/' }, { label: 'Walkthrough' }]} />
          <h1>Platform walkthrough</h1>
          <p className="lede">
            One placement, followed from both sides: what the clinician sees, and what the facility sees.
          </p>
        </div>
      </div>

      <section className="section">
        <div className="container stack" style={{ gap: 24 }}>
          <div className="demo-video">
            <video
              ref={videoRef}
              controls
              preload="none"
              playsInline
              poster="/demo-poster.jpg"
              src={WALKTHROUGH_VIDEO_URL}
              onPlay={() => setLoading((v) => v || (videoRef.current?.readyState ?? 0) < 3)}
              onWaiting={() => setLoading(true)}
              onCanPlay={() => setLoading(false)}
              onPlaying={() => setLoading(false)}
              onError={() => {
                setLoading(false)
                setFailed(true)
              }}
            >
              Your browser can&apos;t play this video.{' '}
              <a href={WALKTHROUGH_VIDEO_URL}>Download the demo video</a>.
            </video>

            {loading ? (
              <div className="wt-loader" role="status" aria-live="polite">
                <span className="wt-ring" aria-hidden="true" />
                <span className="wt-loader-title">Loading the walkthrough</span>
                <span className="wt-bar" aria-hidden="true" />
                <span className="wt-loader-sub">It will start on its own in a moment</span>
              </div>
            ) : null}

            {failed ? (
              <div className="wt-loader wt-error" role="alert">
                <Icon name="alert" size={34} />
                <span className="wt-loader-title">The video could not be loaded</span>
                <span className="wt-loader-sub">Check your connection and try again.</span>
                <div className="row" style={{ marginTop: 6 }}>
                  <button type="button" className="btn btn-go btn-sm" onClick={retry}>
                    <Icon name="refresh" size={14} /> Try again
                  </button>
                  <a
                    className="btn btn-outline btn-sm wt-ghost"
                    href={WALKTHROUGH_VIDEO_URL}
                    target="_blank"
                    rel="noreferrer"
                  >
                    Open the video directly <Icon name="externalLink" size={13} />
                  </a>
                </div>
              </div>
            ) : null}
          </div>

          <div className="card card-pad">
            <h2 style={{ fontSize: 16, marginBottom: 8 }}>What you will see</h2>
            <p className="muted" style={{ fontSize: 14, marginBottom: 12 }}>
              A narrated tour of the live platform, using demonstration data.
            </p>
            <ul className="req-list">
              {HIGHLIGHTS.map((line) => (
                <li key={line}>
                  <Icon name="checkCircle" size={15} />
                  {line}
                </li>
              ))}
            </ul>
          </div>
        </div>
      </section>
    </main>
  )
}
