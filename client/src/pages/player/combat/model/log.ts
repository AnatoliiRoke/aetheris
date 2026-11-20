import type { BattleLogActor, BattleLogLine, BattleSegment } from '../../../../api/combatApi';
import { logTypes } from '../../../../api/combatApi';

/**
 * A line of the log as the panel shows it: the key of its text and what the text names.
 */
export interface LogEntry {
  key: string;
  tick: number;
  shipId: number;
  shots: number;
  hits: number;
  ship: BattleLogActor | null;
  from: BattleLogActor | null;
  to: BattleLogActor | null;
  moduleNameKey: string | null;
}

const knownTypes: ReadonlySet<string> = new Set(Object.values(logTypes));

/**
 * The lines of the log of a cycle for the panel. A type the screen has no text for is shown as an event of an unknown kind,
 * so a new type of the engine never makes a line vanish.
 *
 * @param segment What the cycle did.
 * @param limit The most lines to keep.
 */
export function buildLog(segment: BattleSegment | null, limit: number): LogEntry[] {
  if (segment === null) {
    return [];
  }

  return segment.log.slice(0, limit).map((line: BattleLogLine) => ({
    key: knownTypes.has(line.type) ? `combat.log.${line.type}` : 'combat.log.unknown',
    tick: line.tick,
    shipId: line.shipId,
    shots: line.shots,
    hits: line.hits,
    ship: line.ship ?? null,
    from: line.from ?? null,
    to: line.to ?? null,
    moduleNameKey: line.moduleNameKey ?? null,
  }));
}

/**
 * How many ships were lost in the log of a cycle, for the summary above it.
 *
 * @param segment What the cycle did.
 */
export function lossesIn(segment: BattleSegment | null): number {
  return segment === null ? 0 : segment.log.filter((line) => line.type === logTypes.shipDestroyed).length;
}
