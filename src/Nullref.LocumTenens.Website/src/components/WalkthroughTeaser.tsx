import { Link } from 'react-router-dom'
import { Icon } from './Icons'
import { walkthroughPath } from '../lib/seo'

/**
 * The home page's last section: a teaser for the walkthrough, not the walkthrough.
 *
 * No `<video>` element and no request for the file — one button into the page where the
 * player lives.
 */
export function WalkthroughTeaser() {
  return (
    <section className="section wt-teaser" aria-labelledby="wt-teaser-title">
      <div className="container">
        <span className="eyebrow">Platform walkthrough</span>
        <h2 id="wt-teaser-title">See the whole hiring loop in a few minutes.</h2>
        <p className="wt-teaser-lede">
          Follow one placement from both sides: a clinician searches, applies and answers an offer, while the facility
          posts the job, schedules the interview and moves the application to hired. Narrated, no sign-up, nothing to
          install.
        </p>
        <div className="row" style={{ marginTop: 20 }}>
          <Link to={walkthroughPath()} className="btn btn-go">
            <Icon name="play" size={15} /> Watch the walkthrough
          </Link>
        </div>
      </div>
    </section>
  )
}
