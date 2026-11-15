import type { BattleZone } from '../../../../api/combatApi';
import type { Point } from './camera';

/**
 * The edges of the field a zone of the deployment may lie at, as the server names them.
 */
const edges = { west: 'west', east: 'east', south: 'south' } as const;

/**
 * The place of the world that two shares of a zone name: along the edge it lies at, and into the field from the edge.
 * The same rule as the server's, so the marker stands where the ships will be put.
 *
 * @param zone The zone.
 * @param along The share along the edge, from zero to one.
 * @param depth The share in depth, from zero to one.
 */
export function zonePoint(zone: BattleZone, along: number, depth: number): Point {
  const width = zone.maxX - zone.minX;
  const height = zone.maxY - zone.minY;

  switch (zone.edge) {
    case edges.west:
      return { x: zone.minX + (depth * width), y: zone.minY + (along * height) };
    case edges.east:
      return { x: zone.maxX - (depth * width), y: zone.minY + (along * height) };
    case edges.south:
      return { x: zone.minX + (along * width), y: zone.minY + (depth * height) };
    default:
      return { x: zone.minX + (along * width), y: zone.maxY - (depth * height) };
  }
}

/**
 * The two shares of a zone that a place of the world falls on, cut to the zone: a squadron dropped outside of it
 * goes back to the nearest edge.
 *
 * @param zone The zone.
 * @param point The place of the world.
 * @returns The share along the edge and the share in depth, each from zero to one.
 */
export function zoneShares(zone: BattleZone, point: Point): { along: number; depth: number } {
  const width = zone.maxX - zone.minX;
  const height = zone.maxY - zone.minY;
  const fromMinX = width > 0 ? clampShare((point.x - zone.minX) / width) : 0;
  const fromMinY = height > 0 ? clampShare((point.y - zone.minY) / height) : 0;

  switch (zone.edge) {
    case edges.west:
      return { along: fromMinY, depth: fromMinX };
    case edges.east:
      return { along: fromMinY, depth: 1 - fromMinX };
    case edges.south:
      return { along: fromMinX, depth: fromMinY };
    default:
      return { along: fromMinX, depth: 1 - fromMinY };
  }
}

function clampShare(value: number): number {
  return Math.min(Math.max(value, 0), 1);
}

/**
 * Whether a place of the world lies inside the zone.
 *
 * @param zone The zone.
 * @param point The place.
 */
export function zoneContains(zone: BattleZone, point: Point): boolean {
  return point.x >= zone.minX && point.x <= zone.maxX && point.y >= zone.minY && point.y <= zone.maxY;
}
