import { useEffect, useState } from 'react';
import { combatConfig } from '../../../config/combat';
import type { FpsMeter, FpsSummary } from './scene/FpsMeter';

/**
 * The frame rate of the scene for the developer (`?perf=1`): the mean and the least rate, and the time of drawing a frame.
 * It reads the meter on a timer of its own, which touches nothing but this text.
 *
 * @param meter The meter the scene writes into.
 */
export function FpsOverlay({ meter }: { meter: FpsMeter | undefined }) {
  const [summary, setSummary] = useState<FpsSummary | null>(null);

  useEffect(() => {
    if (meter === undefined) {
      return undefined;
    }

    const timer = setInterval(() => setSummary(meter.summary()), combatConfig.perfRefreshMs);

    return () => clearInterval(timer);
  }, [meter]);

  if (summary === null) {
    return null;
  }

  return (
    <p aria-live="off" className="cb-fps">
      {`${summary.average.toFixed(1)} fps · min ${summary.minimum.toFixed(1)} · ${summary.frameMs.toFixed(2)} ms · ${summary.frames} frames`}
    </p>
  );
}
