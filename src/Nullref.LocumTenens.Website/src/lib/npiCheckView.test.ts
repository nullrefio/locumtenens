import { describe, expect, it } from 'vitest'
import { NPI_STATUS_LABEL, npiCheckMessage } from './npiCheckView'
import type { NpiCheck } from './types'

const check = (over: Partial<NpiCheck>): NpiCheck =>
  ({ status: 'NotChecked', registryReachable: true, ...over }) as NpiCheck

describe('npiCheckMessage', () => {
  it('asks for an NPI when there is none', () => {
    expect(npiCheckMessage(null, false)).toMatch(/Add your NPI/)
  })

  it('reports an outage as an outage, never as a mismatch', () => {
    const text = npiCheckMessage(check({ registryReachable: false, status: 'NotChecked' }), true)
    expect(text).toMatch(/could not be reached/)
    expect(text).not.toMatch(/Not matched/)
  })

  it('says matched, not matched and not checked', () => {
    expect(npiCheckMessage(check({ status: 'Matched' }), true)).toMatch(/^Matched/)
    expect(npiCheckMessage(check({ status: 'NotMatched' }), true)).toMatch(/^Not matched/)
    expect(npiCheckMessage(check({ status: 'NotChecked' }), true)).toMatch(/Not checked/)
  })

  it('tells only the clinician about an exclusion flag', () => {
    expect(npiCheckMessage(check({ status: 'Matched', isExcluded: true }), true)).toMatch(
      /exclusion list/,
    )
  })

  it('labels every status a facility can see without mentioning exclusion', () => {
    expect(Object.values(NPI_STATUS_LABEL).join(' ')).not.toMatch(/exclu/i)
  })
})
