# Rate Benchmarks: data sources

## Advertised pay (the site's own postings)
Typical pay is computed from this site's open postings, never from outside data. Each posting contributes the midpoint of its
pay band; the 25th percentile, median and 75th percentile are published only when at least 5 postings back the figure.
It is what was *advertised*, not what was *paid*, and it is gross (no tax estimate).

## GSA per diem (federal lodging and meals reference)
- Source: U.S. General Services Administration per diem files — https://www.gsa.gov/travel/plan-a-trip/per-diem-rates/per-diem-files
- Format: annual CSV by destination and season (lodging nightly, meals and incidentals daily). The embedded copy is
  `Nullref.LocumTenens.MockData/Resources/RateBenchmarks/gsa_per_diem_fy2027.csv`, reduced to
  `StateAbbr,Destination,County,SeasonBegin,SeasonEnd,LodgingNightly,MealsDaily`; a blank state is the Standard CONUS rate.
- Fiscal year starts 1 October. As-of date in the loader: 2026-09-01.
- Terms: U.S. federal government work; GSA publishes the rates for public use. Confirm the current terms on the GSA page above
  when refreshing.
- Coverage: continental US only. Alaska, Hawaii, Puerto Rico, Guam, USVI, American Samoa and the Northern Marianas are
  not in this table and show no reference.
- Use: a reference only. It is never added to pay or stipends.
- Refresh: once a year when GSA publishes (October). Replace the CSV and the as-of date, re-run the seeder's loader.
  There is no automatic refresh job. **Open item:** confirm the file's licence wording on first refresh.

## Seeded history
Demo environments get 13 weeks of invented history so the trend chart has something to draw. It is labelled as demo data in the
UI and must not be shown in production.
