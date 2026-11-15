import { combatConfig } from '../../../../config/combat';
import { worldToScreen, type Camera, type Point, type Viewport } from './camera';

/**
 * What a click or a touch may hit.
 */
export type HitKind = 'waypoint' | 'squadron' | 'enemy';

/**
 * Something on the field that can be hit.
 */
export interface HitCandidate {
  kind: HitKind;
  /** The squadron, or the enemy ship. */
  id: number;
  /** The place of a point in the route of the squadron, for a waypoint. */
  index?: number;
  x: number;
  y: number;
  /** The radius of the thing on the screen, in pixels. */
  radius: number;
}

/**
 * What a click hit.
 */
export interface Hit {
  kind: HitKind;
  id: number;
  index?: number;
}

/**
 * The order the kinds win when several are under the pointer: a point of a route over a squadron over an enemy.
 */
const priority: Record<HitKind, number> = { waypoint: 0, squadron: 1, enemy: 2 };

/**
 * Finds what is under a place of the screen. A thing is hit when the place is within its radius and the slop of a finger;
 * of several, the kind with the highest priority wins, and of one kind the nearest.
 *
 * @param candidates The things that can be hit.
 * @param screen The place of the screen.
 * @param camera The view.
 * @param viewport The screen.
 * @returns What was hit, or `null` for the empty field.
 */
export function hitTest(candidates: readonly HitCandidate[], screen: Point, camera: Camera, viewport: Viewport): Hit | null {
  let best: { candidate: HitCandidate; distance: number } | null = null;

  for (const candidate of candidates) {
    const place = worldToScreen(camera, viewport, candidate);
    const distance = Math.hypot(place.x - screen.x, place.y - screen.y);

    if (distance > candidate.radius + combatConfig.hitSlop) {
      continue;
    }

    if (best === null || priority[candidate.kind] < priority[best.candidate.kind] || (priority[candidate.kind] === priority[best.candidate.kind] && distance < best.distance)) {
      best = { candidate, distance };
    }
  }

  return best === null ? null : { kind: best.candidate.kind, id: best.candidate.id, index: best.candidate.index };
}
