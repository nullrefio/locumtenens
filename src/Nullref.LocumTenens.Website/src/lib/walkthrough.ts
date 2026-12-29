/**
 * The platform walkthrough video.
 *
 * Deliberately an **absolute production URL**, not a relative path: the file is far too large to
 * ship with every deploy and is not part of the Vite build, so a relative `/demo/demo.mp4` would
 * 404 on a local dev server. With the full address, `npm run dev` plays the same copy the live
 * site does. It is uploaded by `deploy-private/copy-demo-video.bat` (source:
 * `demo/out/locumtenens-site-voiced.mp4`, re-encoded smaller on the way up).
 *
 * A plain `<video src>` needs no CORS headers, so the cross-origin load works from localhost.
 */
export const WALKTHROUGH_VIDEO_URL = 'https://locumtenens.cc/demo/demo.mp4'
