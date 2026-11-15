import type { BattleView } from '../../../../api/combatApi';

/**
 * An enemy ship the side saw once, with the place and the cycle of the last sighting.
 */
export interface LastKnownEnemy {
  shipId: number;
  x: number;
  y: number;
  lastSeenCycle: number;
}

/**
 * Keeps what the side has seen of the enemy: every ship the view shows now is written with the cycle it was seen in.
 * The memory lives as long as the screen: the server tells only what the side sees now.
 *
 * @param known What was known before.
 * @param view The battle now.
 */
export function rememberEnemies(known: ReadonlyMap<number, LastKnownEnemy>, view: BattleView): Map<number, LastKnownEnemy> {
  const next = new Map(known);

  for (const enemy of view.visibleEnemies) {
    next.set(enemy.shipId, { shipId: enemy.shipId, x: enemy.x, y: enemy.y, lastSeenCycle: view.cycle });
  }

  return next;
}

/**
 * The enemies that are not in sight now but were seen before, drawn where they were last seen.
 *
 * @param known What was known.
 * @param view The battle now.
 */
export function ghostsOf(known: ReadonlyMap<number, LastKnownEnemy>, view: BattleView): LastKnownEnemy[] {
  const visible = new Set(view.visibleEnemies.map((enemy) => enemy.shipId));

  return [...known.values()].filter((enemy) => !visible.has(enemy.shipId)).sort((first, second) => first.shipId - second.shipId);
}
