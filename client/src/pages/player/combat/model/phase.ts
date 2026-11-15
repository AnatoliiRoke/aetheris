const secondsPerMinute = 60;
const msPerSecond = 1000;

/**
 * The whole seconds that are left until a moment, never below zero.
 *
 * @param endsAt The moment, as the server writes it.
 * @param nowMs The time now, in milliseconds.
 */
export function secondsLeft(endsAt: string, nowMs: number): number {
  const end = Date.parse(endsAt);

  return Number.isNaN(end) ? 0 : Math.max(0, Math.ceil((end - nowMs) / msPerSecond));
}

/**
 * Writes seconds as `mm:ss`.
 *
 * @param seconds The seconds.
 */
export function formatClock(seconds: number): string {
  const minutes = Math.floor(seconds / secondsPerMinute);
  const rest = seconds % secondsPerMinute;

  return `${String(minutes).padStart(2, '0')}:${String(rest).padStart(2, '0')}`;
}
