import { useEffect, useRef, useState } from 'react';
import { combatConfig } from '../../../../config/combat';
import { secondsLeft } from '../model/phase';

const msPerSecond = 1000;

/**
 * Counts down to the end of a phase from the clock of the page. The server is the judge of when a phase ends: the count only
 * shows the time, never asks the server, and asks `onExpired` once when it runs out, for one read in case the event was lost.
 *
 * @param endsAt The moment the phase ends, as the server writes it.
 * @param running Whether to count: a battle that is over or only looked at has no clock.
 * @param onExpired Called once, a moment after the count ran out.
 */
export function useCountdown(endsAt: string, running: boolean, onExpired: () => void): number {
  const [now, setNow] = useState(() => Date.now());
  const expired = useRef(onExpired);

  useEffect(() => {
    expired.current = onExpired;
  }, [onExpired]);

  useEffect(() => {
    if (!running) {
      return undefined;
    }

    const ticker = setInterval(() => setNow(Date.now()), msPerSecond);
    const left = Math.max(0, Date.parse(endsAt) - Date.now());
    const grace = setTimeout(() => expired.current(), left + combatConfig.phaseEndGraceMs);

    return () => {
      clearInterval(ticker);
      clearTimeout(grace);
    };
  }, [endsAt, running]);

  return secondsLeft(endsAt, now);
}
