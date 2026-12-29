/**
 * The demo credentials.
 *
 * Shown on the sign-in screens because this build ships with a seeded dataset and
 * anyone evaluating it needs a way in. It is behind `import.meta.env.DEV` so it
 * never reaches a production bundle — a login page that prints working credentials
 * is a login page with no security at all.
 */
export function MockDataNote({ kind }: { kind: 'clinician' | 'facility' }) {
  if (!import.meta.env?.DEV) return null

  return (
    <div className="demo-note">
      <strong>Demo data.</strong> Seeded accounts:{' '}
      {kind === 'clinician' ? (
        <>
          <code>clinician1@test.com</code> … <code>clinician120@test.com</code>
        </>
      ) : (
        <>
          <code>facility1@test.com</code> onwards
        </>
      )}{' '}
      — password <code>test</code>.
    </div>
  )
}
