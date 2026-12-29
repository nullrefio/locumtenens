/**
 * Distance on the client, for one purpose only: labeling a result with how far it
 * is from the place the visitor searched.
 *
 * The API does the filtering — `JobService` pushes the same great-circle
 * calculation into SQL, so what comes back is already inside the radius and the
 * total and the paging are correct. What it does not send back is the *origin* it
 * measured from: a city search is geocoded server-side and the resolved
 * coordinates stay there. So a distance can only be shown when the URL itself
 * carried `lat`/`lng`, which is what `hasMeasurableOrigin` tests. Guessing an
 * origin from the results would produce a number that looks authoritative and is
 * not.
 *
 * The constant is the same one the API uses (`GeoDistance.EarthRadiusMiles`), so
 * a posting on the edge of a 50-mile search never reads as 50.3 miles away.
 */

const EARTH_RADIUS_MILES = 3958.7613

export interface Point {
  latitude: number
  longitude: number
}

const toRadians = (degrees: number) => (degrees * Math.PI) / 180

/** Great-circle distance in statute miles. */
export function milesBetween(from: Point, to: Point): number {
  const latitudeDelta = toRadians(to.latitude - from.latitude)
  const longitudeDelta = toRadians(to.longitude - from.longitude)

  const a =
    Math.sin(latitudeDelta / 2) * Math.sin(latitudeDelta / 2) +
    Math.cos(toRadians(from.latitude)) *
      Math.cos(toRadians(to.latitude)) *
      Math.sin(longitudeDelta / 2) *
      Math.sin(longitudeDelta / 2)

  return EARTH_RADIUS_MILES * 2 * Math.atan2(Math.sqrt(a), Math.sqrt(1 - a))
}

/**
 * The distance to a posting, or null when either end has no coordinates.
 *
 * A posting whose ZIP and city both failed to geocode carries no coordinates and
 * is in no radius at all; it can still arrive here through an unrelated filter, and
 * "0 miles away" would be a lie about it.
 */
export function milesTo(
  origin: Point | null,
  target: { latitude?: number | null; longitude?: number | null },
): number | null {
  if (!origin || target.latitude == null || target.longitude == null) return null
  return milesBetween(origin, { latitude: target.latitude, longitude: target.longitude })
}

/**
 * How far, in words. Rounded to whole miles above 10 and to one decimal below,
 * because "0.8 miles" is a useful distinction and "43.2 miles" is not.
 */
export function formatMiles(miles: number): string {
  if (miles < 0.1) return 'Less than a mile away'
  const value = miles < 10 ? miles.toFixed(1) : Math.round(miles).toLocaleString('en-US')
  return `${value} ${miles < 1.05 && miles >= 0.95 ? 'mile' : 'miles'} away`
}
