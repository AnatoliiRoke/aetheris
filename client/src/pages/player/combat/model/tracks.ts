import type { BattleSegment, BattleShip, BattleTrack, RoutePoint, SquadronOrder } from '../../../../api/combatApi';
import type { Point } from './camera';

/**
 * A line the scene draws over the field.
 */
export interface Polyline {
  /** The squadron the line belongs to. */
  squadronId: number;
  points: Point[];
}

/**
 * A place where a ship of the player was lost during a cycle.
 */
export interface DestroyedMark {
  shipId: number;
  x: number;
  y: number;
}

function toLines(tracks: readonly BattleTrack[]): Polyline[] {
  return tracks
    .filter((track) => track.points.length >= 2)
    .map((track) => ({ squadronId: track.squadronId, points: track.points.map((point) => ({ x: point.x, y: point.y })) }));
}

/**
 * The lines of the movement of the own squadrons during a cycle. A track of a single point has no direction and is dropped;
 * the points are already spaced by the server.
 *
 * @param segment What the cycle did.
 */
export function buildMyTracks(segment: BattleSegment | null): Polyline[] {
  return segment === null ? [] : toLines(segment.myTracks);
}

/**
 * The lines of the movement of the enemy squadrons during a cycle, only between the places where the side saw them.
 *
 * @param segment What the cycle did.
 */
export function buildEnemyTracks(segment: BattleSegment | null): Polyline[] {
  return segment === null ? [] : toLines(segment.enemyTracks);
}

/**
 * The lines of the routes the player has given: from the place of a squadron through the points of its route.
 *
 * @param squadrons The places of the squadrons, by identifier.
 * @param orders The orders of the squadrons, by identifier.
 */
export function buildRoutes(squadrons: ReadonlyMap<number, Point>, orders: ReadonlyMap<number, SquadronOrder>): Polyline[] {
  const lines: Polyline[] = [];

  for (const [squadronId, order] of orders) {
    const start = squadrons.get(squadronId);
    const route: readonly RoutePoint[] = order.route ?? [];

    if (start !== undefined && route.length > 0) {
      lines.push({ squadronId, points: [start, ...route.map((point) => ({ x: point.x, y: point.y }))] });
    }
  }

  return lines;
}

/**
 * The places where ships of the player were lost during a cycle: a ship that is destroyed at the end and was not at the start.
 *
 * @param segment What the cycle did.
 */
export function buildDestroyedMarks(segment: BattleSegment | null): DestroyedMark[] {
  if (segment === null) {
    return [];
  }

  const before = new Map<number, BattleShip>(segment.positionsBefore.map((ship) => [ship.id, ship]));

  return segment.positionsAfter
    .filter((ship) => ship.destroyed && before.get(ship.id)?.destroyed !== true)
    .map((ship) => ({ shipId: ship.id, x: ship.x, y: ship.y }));
}
