import { api, type DailyBriefItem, type ExecutiveOverview } from './api';

const SIGNED_IN_KEY = 'pharos-signed-in';

let overview: Promise<ExecutiveOverview | null> | null = null;
let brief: Promise<DailyBriefItem | null> | null = null;

async function orNull<T>(request: Promise<T>): Promise<T | null> {
  try {
    return await request;
  } catch {
    return null;
  }
}

/** Remembers only that this device has a session, never any business data. */
export function rememberSession(signedIn: boolean) {
  if (signedIn) localStorage.setItem(SIGNED_IN_KEY, '1');
  else localStorage.removeItem(SIGNED_IN_KEY);
}

/** Asks for the home screen data together with the session check instead of waiting for it. */
export function prefetchHome() {
  if (localStorage.getItem(SIGNED_IN_KEY) !== '1') return;
  overview = orNull(api.getOverview());
  brief = orNull(api.getTodayMorningBrief());
}

/** Each prefetched answer is used once; later calls always ask the server. */
export async function firstOverview() {
  const pending = overview;
  overview = null;
  return (await pending) ?? api.getOverview();
}

export async function firstBrief() {
  const pending = brief;
  brief = null;
  return (await pending) ?? api.getTodayMorningBrief();
}
