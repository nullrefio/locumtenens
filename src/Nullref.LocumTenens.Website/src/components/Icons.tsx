/**
 * A single inline icon set. No icon font, no runtime dependency, no network
 * request — one 1.6px-stroke family so a row of icons reads as one set rather
 * than as several pasted together.
 *
 * They are 16px by default and inherit `currentColor`, which is what lets the same
 * component sit in a muted meta row, a green highlight list and a white button
 * without a variant for each.
 */
export type IconName =
  | 'search'
  | 'play'
  | 'mapPin'
  | 'clock'
  | 'calendar'
  | 'briefcase'
  | 'building'
  | 'dollar'
  | 'bookmark'
  | 'bookmarkFilled'
  | 'check'
  | 'checkCircle'
  | 'chevronDown'
  | 'chevronRight'
  | 'chevronLeft'
  | 'arrowRight'
  | 'x'
  | 'menu'
  | 'sun'
  | 'moon'
  | 'user'
  | 'users'
  | 'mail'
  | 'phone'
  | 'bell'
  | 'star'
  | 'filter'
  | 'sliders'
  | 'plus'
  | 'edit'
  | 'trash'
  | 'archive'
  | 'send'
  | 'info'
  | 'alert'
  | 'stethoscope'
  | 'shield'
  | 'video'
  | 'externalLink'
  | 'grid'
  | 'list'
  | 'trendUp'
  | 'linkedin'
  | 'facebook'
  | 'instagram'
  | 'twitter'
  | 'refresh'

const PATHS: Record<IconName, JSX.Element> = {
  search: (
    <>
      <circle cx="11" cy="11" r="7" />
      <path d="m20 20-3.5-3.5" />
    </>
  ),
  mapPin: (
    <>
      <path d="M12 21s7-5.5 7-11a7 7 0 1 0-14 0c0 5.5 7 11 7 11Z" />
      <circle cx="12" cy="10" r="2.5" />
    </>
  ),
  clock: (
    <>
      <circle cx="12" cy="12" r="8.5" />
      <path d="M12 7.5V12l3 1.75" />
    </>
  ),
  calendar: (
    <>
      <rect x="3.5" y="5" width="17" height="15.5" rx="2" />
      <path d="M3.5 9.5h17M8 3.5V6.5M16 3.5V6.5" />
    </>
  ),
  briefcase: (
    <>
      <rect x="3" y="7.5" width="18" height="12.5" rx="2" />
      <path d="M8.5 7.5V5.75A1.75 1.75 0 0 1 10.25 4h3.5a1.75 1.75 0 0 1 1.75 1.75V7.5M3 13h18" />
    </>
  ),
  building: (
    <>
      <path d="M4 20.5V5.5A1.5 1.5 0 0 1 5.5 4h8A1.5 1.5 0 0 1 15 5.5v15M15 10h3.5A1.5 1.5 0 0 1 20 11.5v9M2.5 20.5h19" />
      <path d="M7.5 8h4M7.5 12h4M7.5 16h4" />
    </>
  ),
  dollar: (
    <>
      <path d="M12 3.5v17" />
      <path d="M16 7.5H10a2.75 2.75 0 0 0 0 5.5h4a2.75 2.75 0 0 1 0 5.5H7.5" />
    </>
  ),
  bookmark: <path d="M6.5 4h11a1 1 0 0 1 1 1v15.5l-6.5-4-6.5 4V5a1 1 0 0 1 1-1Z" />,
  bookmarkFilled: (
    <path
      d="M6.5 4h11a1 1 0 0 1 1 1v15.5l-6.5-4-6.5 4V5a1 1 0 0 1 1-1Z"
      fill="currentColor"
      stroke="currentColor"
    />
  ),
  check: <path d="m4.5 12.5 5 5 10-11" />,
  checkCircle: (
    <>
      <circle cx="12" cy="12" r="8.5" />
      <path d="m8.25 12.25 2.5 2.5 5-5.5" />
    </>
  ),
  chevronDown: <path d="m6 9.5 6 6 6-6" />,
  chevronRight: <path d="m9.5 6 6 6-6 6" />,
  chevronLeft: <path d="m14.5 6-6 6 6 6" />,
  arrowRight: <path d="M4.5 12h15m-6-6 6 6-6 6" />,
  x: <path d="m6 6 12 12M18 6 6 18" />,
  menu: <path d="M4 7h16M4 12h16M4 17h16" />,
  sun: (
    <>
      <circle cx="12" cy="12" r="4" />
      <path d="M12 2.5v2M12 19.5v2M2.5 12h2M19.5 12h2M5.2 5.2l1.4 1.4M17.4 17.4l1.4 1.4M18.8 5.2l-1.4 1.4M6.6 17.4l-1.4 1.4" />
    </>
  ),
  moon: <path d="M20 14.5A8.5 8.5 0 1 1 9.5 4a6.75 6.75 0 0 0 10.5 10.5Z" />,
  user: (
    <>
      <circle cx="12" cy="8" r="4" />
      <path d="M4.5 20.5a7.5 7.5 0 0 1 15 0" />
    </>
  ),
  users: (
    <>
      <circle cx="9" cy="8" r="3.5" />
      <path d="M2.5 20a6.5 6.5 0 0 1 13 0M16 4.75a3.5 3.5 0 0 1 0 6.5M17.5 20a6.5 6.5 0 0 0-2-4.7" />
    </>
  ),
  mail: (
    <>
      <rect x="2.75" y="5" width="18.5" height="14" rx="2" />
      <path d="m3.5 7 8.5 6 8.5-6" />
    </>
  ),
  phone: (
    <path d="M6.5 3.5h3l1.5 4-2 1.5a11.5 11.5 0 0 0 6 6l1.5-2 4 1.5v3a2 2 0 0 1-2.2 2A17.5 17.5 0 0 1 4.5 5.7a2 2 0 0 1 2-2.2Z" />
  ),
  bell: (
    <>
      <path d="M18 9a6 6 0 1 0-12 0c0 5-2 6.5-2 6.5h16S18 14 18 9Z" />
      <path d="M10.3 19a2 2 0 0 0 3.4 0" />
    </>
  ),
  star: <path d="m12 3.5 2.7 5.6 6.1.9-4.4 4.3 1 6.1-5.4-2.9-5.4 2.9 1-6.1L3.2 10l6.1-.9Z" />,
  filter: <path d="M3.5 5.5h17l-6.75 8v6l-3.5 2v-8Z" />,
  sliders: <path d="M4 7h9M17 7h3M4 17h3M11 17h9M15 4.5v5M8 14.5v5" />,
  plus: <path d="M12 5v14M5 12h14" />,
  edit: <path d="M4 20h4L19 9a2.4 2.4 0 0 0-3.4-3.4L4.5 16.7Z" />,
  trash: <path d="M4.5 6.5h15M9.5 6.5V4.75A1.25 1.25 0 0 1 10.75 3.5h2.5a1.25 1.25 0 0 1 1.25 1.25V6.5M6.5 6.5l1 13a1.5 1.5 0 0 0 1.5 1.4h6a1.5 1.5 0 0 0 1.5-1.4l1-13" />,
  archive: (
    <>
      <rect x="3" y="4" width="18" height="4.5" rx="1" />
      <path d="M4.5 8.5v10a1.5 1.5 0 0 0 1.5 1.5h12a1.5 1.5 0 0 0 1.5-1.5v-10M10 12.5h4" />
    </>
  ),
  send: <path d="M21 3.5 10.5 14M21 3.5l-6.75 17.5-3.75-7.5L3 9.75Z" />,
  info: (
    <>
      <circle cx="12" cy="12" r="8.5" />
      <path d="M12 11v5.5M12 7.75v.5" />
    </>
  ),
  alert: (
    <>
      <path d="M12 3.5 21.5 20h-19Z" />
      <path d="M12 9.5v4.5M12 17v.5" />
    </>
  ),
  stethoscope: (
    <>
      <path d="M6 3.5v5a4.5 4.5 0 0 0 9 0v-5" />
      <path d="M4 3.5h3M14 3.5h3M10.5 13v2.5a4.5 4.5 0 0 0 9 0V14" />
      <circle cx="19" cy="12.25" r="1.75" />
    </>
  ),
  shield: <path d="M12 3.5 20 6v6c0 5-3.5 7.75-8 9.5-4.5-1.75-8-4.5-8-9.5V6Z" />,
  video: (
    <>
      <rect x="2.75" y="6" width="13" height="12" rx="2" />
      <path d="m15.75 10.5 5.5-3v9l-5.5-3Z" />
    </>
  ),
  externalLink: <path d="M14 4.5h5.5V10M19.5 4.5 11 13M17 14v4.5a1.5 1.5 0 0 1-1.5 1.5H6a1.5 1.5 0 0 1-1.5-1.5V9A1.5 1.5 0 0 1 6 7.5h4.5" />,
  grid: (
    <>
      <rect x="3.5" y="3.5" width="7" height="7" rx="1.5" />
      <rect x="13.5" y="3.5" width="7" height="7" rx="1.5" />
      <rect x="3.5" y="13.5" width="7" height="7" rx="1.5" />
      <rect x="13.5" y="13.5" width="7" height="7" rx="1.5" />
    </>
  ),
  list: <path d="M8 6.5h12M8 12h12M8 17.5h12M4 6.5h.01M4 12h.01M4 17.5h.01" />,
  trendUp: <path d="M3.5 16.5 9.5 10l4 4 7-7.5M20.5 6.5h-5m5 0v5" />,
  linkedin: (
    <>
      <rect x="3.5" y="3.5" width="17" height="17" rx="2" />
      <path d="M8 10.5v6M8 7.5v.01M12 16.5v-3.75a2.25 2.25 0 0 1 4.5 0V16.5M12 10.5v6" />
    </>
  ),
  facebook: <path d="M14.5 8.5H17V5h-2.5A3.5 3.5 0 0 0 11 8.5V11H8.5v3.5H11V21h3.5v-6.5H17L17.5 11H14.5V9a.5.5 0 0 1 .5-.5Z" />,
  instagram: (
    <>
      <rect x="3.5" y="3.5" width="17" height="17" rx="4.5" />
      <circle cx="12" cy="12" r="4" />
      <path d="M16.75 7.25h.01" />
    </>
  ),
  twitter: <path d="M4 4.5h4l11.5 15h-4Zm0 15 6.5-7M13.5 11.5 20 4.5" />,
  play: <path d="M8 5.5v13l11-6.5Z" fill="currentColor" />,
  refresh: <path d="M19.5 12a7.5 7.5 0 0 1-13.1 5M4.5 12a7.5 7.5 0 0 1 13.1-5M17.6 3.5V7h-3.5M6.4 20.5V17h3.5" />,
}

interface IconProps {
  name: IconName
  size?: number
  className?: string
  strokeWidth?: number
}

export function Icon({ name, size = 16, className, strokeWidth = 1.6 }: IconProps) {
  return (
    <svg
      viewBox="0 0 24 24"
      width={size}
      height={size}
      className={className}
      fill="none"
      stroke="currentColor"
      strokeWidth={strokeWidth}
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
      focusable="false"
    >
      {PATHS[name]}
    </svg>
  )
}
