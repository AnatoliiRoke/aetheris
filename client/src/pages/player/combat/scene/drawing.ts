import type { Graphics } from 'pixi.js';
import { fieldObjectKinds } from '../../../../api/combatApi';
import { gridPlan } from '../model/grid';
import { combatConfig } from '../../../../config/combat';
import { showsShips, worldToScreen, type Camera, type Point, type Viewport } from '../model/camera';
import type { SquadronMarker } from '../model/squadrons';
import type { Polyline } from '../model/tracks';
import type { Colour, Palette } from './palette';
import type { SceneModel } from './types';

/**
 * What every drawing function gets: the pen of the layer and the view.
 */
export interface DrawContext {
  g: Graphics;
  camera: Camera;
  viewport: Viewport;
  palette: Palette;
  model: SceneModel;
}

/**
 * The corners of the shapes of the squadron markers, as multiples of the radius, from the centre; the shape of a marker is
 * taken by the group of the hull, so ships of one class look alike.
 */
const shapes: readonly (readonly (readonly [number, number])[])[] = [
  [[0, -1], [0.87, 0.5], [-0.87, 0.5]],
  [[0, -1], [1, 0], [0, 1], [-1, 0]],
  [[-0.8, -0.8], [0.8, -0.8], [0.8, 0.8], [-0.8, 0.8]],
  [[0.5, -0.87], [1, 0], [0.5, 0.87], [-0.5, 0.87], [-1, 0], [-0.5, -0.87]],
];

/**
 * Where a world point is on the screen.
 */
export function screenOf(context: DrawContext, point: Point): Point {
  return worldToScreen(context.camera, context.viewport, point);
}

function fill(colour: Colour, alpha = 1) {
  return { color: colour.color, alpha: colour.alpha * alpha };
}

function stroke(colour: Colour, width: number, alpha = 1) {
  return { width, color: colour.color, alpha: colour.alpha * alpha };
}

/**
 * Draws a line of dashes between points of the screen.
 *
 * @param g The pen.
 * @param points The corners of the line.
 * @param dash The length of a dash and of the gap after it.
 * @param pen The line style.
 */
export function dashedLine(g: Graphics, points: readonly Point[], dash: readonly [number, number], pen: { width: number; color: number; alpha: number }): void {
  const [on, off] = dash;
  let drawing = true;
  let left = on;

  for (let i = 1; i < points.length; i += 1) {
    const from = points[i - 1];
    const to = points[i];
    const length = Math.hypot(to.x - from.x, to.y - from.y);
    let travelled = 0;

    while (travelled < length) {
      const step = Math.min(left, length - travelled);
      const start = travelled / length;
      const end = (travelled + step) / length;

      if (drawing) {
        g.moveTo(from.x + ((to.x - from.x) * start), from.y + ((to.y - from.y) * start));
        g.lineTo(from.x + ((to.x - from.x) * end), from.y + ((to.y - from.y) * end));
      }

      travelled += step;
      left -= step;

      if (left <= 0) {
        drawing = !drawing;
        left = drawing ? on : off;
      }
    }
  }

  g.stroke(pen);
}

/**
 * The reference lines of the field and its edge.
 */
export function drawField(context: DrawContext): void {
  const { g, model, palette, camera, viewport } = context;
  const { width, height } = model.field;
  const plan = gridPlan(camera, model.field, viewport);
  const top = screenOf(context, { x: 0, y: 0 });
  const bottom = screenOf(context, { x: width, y: height });

  // The cells: thin lines; the main lines every few cells are stronger and are crossed with a small mark where they meet.
  for (const line of plan.xs.filter((entry) => !entry.major)) {
    const x = screenOf(context, { x: line.value, y: 0 }).x;

    g.moveTo(x, top.y).lineTo(x, bottom.y);
  }

  for (const line of plan.ys.filter((entry) => !entry.major)) {
    const y = screenOf(context, { x: 0, y: line.value }).y;

    g.moveTo(top.x, y).lineTo(bottom.x, y);
  }

  g.stroke(stroke(palette.border, 1, combatConfig.gridAlpha));

  for (const line of plan.xs.filter((entry) => entry.major)) {
    const x = screenOf(context, { x: line.value, y: 0 }).x;

    g.moveTo(x, top.y).lineTo(x, bottom.y);
  }

  for (const line of plan.ys.filter((entry) => entry.major)) {
    const y = screenOf(context, { x: 0, y: line.value }).y;

    g.moveTo(top.x, y).lineTo(bottom.x, y);
  }

  g.stroke(stroke(palette.borderStrong, 1, combatConfig.gridMajorAlpha));

  const mark = combatConfig.gridMarkSize;

  for (const column of plan.xs.filter((entry) => entry.major)) {
    for (const row of plan.ys.filter((entry) => entry.major)) {
      const at = screenOf(context, { x: column.value, y: row.value });

      g.moveTo(at.x - mark, at.y).lineTo(at.x + mark, at.y);
      g.moveTo(at.x, at.y - mark).lineTo(at.x, at.y + mark);
    }
  }

  g.stroke(stroke(palette.text, 1, combatConfig.gridMajorAlpha));

  const origin = screenOf(context, { x: 0, y: 0 });
  const far = screenOf(context, { x: width, y: height });

  g.rect(origin.x, origin.y, far.x - origin.x, far.y - origin.y).stroke(stroke(palette.borderStrong, 1));
}

/**
 * The planets and the fields of asteroids.
 */
export function drawBodies(context: DrawContext): void {
  const { g, model, palette, camera } = context;

  for (const body of model.field.objects) {
    const centre = screenOf(context, { x: body.x, y: body.y });
    const radius = body.radius * camera.zoom;

    if (body.kind === fieldObjectKinds.planet) {
      g.circle(centre.x, centre.y, radius).fill(fill(palette.planet)).stroke(stroke(palette.borderStrong, 2));
    } else {
      const ring: Point[] = [];

      for (let i = 0; i <= combatConfig.ringSegments; i += 1) {
        const angle = (i / combatConfig.ringSegments) * Math.PI * 2;

        ring.push({ x: centre.x + (Math.cos(angle) * radius), y: centre.y + (Math.sin(angle) * radius) });
      }

      dashedLine(g, ring, combatConfig.dash, stroke(palette.borderStrong, combatConfig.lineWidth));
    }
  }
}

/**
 * The zone of the deployment of the own side.
 */
export function drawZone(context: DrawContext): void {
  const { g, model, palette } = context;

  if (model.zone === null || !model.deploying) {
    return;
  }

  const first = screenOf(context, { x: model.zone.minX, y: model.zone.minY });
  const second = screenOf(context, { x: model.zone.maxX, y: model.zone.maxY });

  g.rect(first.x, first.y, second.x - first.x, second.y - first.y).fill(fill(palette.own, combatConfig.zoneAlpha));
  dashedLine(
    g,
    [first, { x: second.x, y: first.y }, second, { x: first.x, y: second.y }, first],
    combatConfig.dash,
    stroke(palette.own, 1),
  );
}

function shapePoints(centre: Point, radius: number, hullGroupId: number): number[] {
  const corners = shapes[Math.abs(hullGroupId) % shapes.length];

  return corners.flatMap(([x, y]) => [centre.x + (x * radius), centre.y + (y * radius)]);
}

function drawMarker(context: DrawContext, centre: Point, radius: number, hullGroupId: number, colour: Colour, alpha: number, outline: boolean): void {
  const { g } = context;

  g.poly(shapePoints(centre, radius, hullGroupId)).fill(fill(colour, alpha * combatConfig.markerFillAlpha));

  if (outline) {
    g.poly(shapePoints(centre, radius, hullGroupId)).stroke(stroke(colour, combatConfig.lineWidth, alpha));
  }
}

/**
 * The enemy ships that are seen now, and the ones that were seen before drawn where they were last seen.
 */
export function drawEnemies(context: DrawContext): void {
  const { g, model, palette } = context;

  if (model.layers.lastKnown) {
    for (const ghost of model.ghosts) {
      const place = screenOf(context, ghost);

      g.poly(shapePoints(place, combatConfig.enemyRadius, 0)).stroke(stroke(palette.enemy, 1, combatConfig.lastKnownAlpha));
    }
  }

  for (const enemy of model.enemies) {
    const place = screenOf(context, enemy);

    drawMarker(context, place, combatConfig.enemyRadius, enemy.hullGroupId, palette.enemy, 1, true);

    if (enemy.shipId === model.focusShipId) {
      g.circle(place.x, place.y, combatConfig.enemyRadius + combatConfig.focusRingGap).stroke(stroke(palette.neutral, combatConfig.lineWidth));
    }
  }
}

/**
 * The share of a bar that is full, as a width.
 */
function bar(context: DrawContext, left: number, top: number, width: number, share: number, colour: Colour): void {
  const { g, palette } = context;

  g.rect(left, top, width, combatConfig.barHeight).fill(fill(palette.border));
  g.rect(left, top, width * share, combatConfig.barHeight).fill(fill(colour));
}

function hullColour(palette: Palette, share: number): Colour {
  if (share < combatConfig.hullBadBelow) {
    return palette.hullBad;
  }

  return share < combatConfig.hullWarnBelow ? palette.hullWarn : palette.hullGood;
}

/**
 * The own squadrons: a marker of the group of the hull with the three bars under it; near enough, the ships one by one.
 */
export function drawSquadrons(context: DrawContext): void {
  const { g, model, palette, camera, viewport } = context;
  const single = showsShips(camera, model.field, viewport);

  for (const squadron of model.squadrons) {
    const place = screenOf(context, squadron);
    const selected = squadron.id === model.selectedId;

    if (single) {
      drawShips(context, squadron);
    } else {
      drawMarker(context, place, combatConfig.squadronRadius, squadron.hullGroupId, palette.own, squadron.stats.alive > 0 ? 1 : combatConfig.lastKnownAlpha, true);
    }

    if (selected) {
      g.circle(place.x, place.y, combatConfig.squadronRadius + combatConfig.focusRingGap).stroke(stroke(palette.ownBright, combatConfig.lineWidth));
    }

    if (!single && squadron.stats.alive > 0) {
      const left = place.x - combatConfig.squadronRadius;
      const width = combatConfig.squadronRadius * 2;
      const top = place.y + combatConfig.squadronRadius + combatConfig.barGap;

      bar(context, left, top, width, squadron.stats.shield, palette.shield);
      bar(context, left, top + combatConfig.barHeight + 1, width, squadron.stats.armor, palette.armor);
      bar(context, left, top + ((combatConfig.barHeight + 1) * 2), width, squadron.stats.hull, hullColour(palette, squadron.stats.hull));
    }
  }
}

function drawShips(context: DrawContext, squadron: SquadronMarker): void {
  const { g, palette } = context;

  for (const ship of squadron.ships) {
    const place = screenOf(context, ship);

    if (ship.destroyed) {
      const size = combatConfig.destroyedMarkSize;

      g.moveTo(place.x - size, place.y - size).lineTo(place.x + size, place.y + size);
      g.moveTo(place.x + size, place.y - size).lineTo(place.x - size, place.y + size);
      g.stroke(stroke(palette.enemy, combatConfig.lineWidth, combatConfig.lastKnownAlpha));
    } else if (!ship.left) {
      g.circle(place.x, place.y, combatConfig.shipRadius).fill(fill(palette.own));
    }
  }
}

function arrowHead(g: Graphics, from: Point, to: Point, pen: { width: number; color: number; alpha: number }): void {
  const angle = Math.atan2(to.y - from.y, to.x - from.x);
  const size = combatConfig.arrowSize;

  g.moveTo(to.x, to.y).lineTo(to.x - (Math.cos(angle - combatConfig.arrowAngle) * size), to.y - (Math.sin(angle - combatConfig.arrowAngle) * size));
  g.moveTo(to.x, to.y).lineTo(to.x - (Math.cos(angle + combatConfig.arrowAngle) * size), to.y - (Math.sin(angle + combatConfig.arrowAngle) * size));
  g.stroke(pen);
}

/**
 * The routes the player has given: an arrow along the points, and a handle on every point of the chosen squadron.
 */
export function drawRoutes(context: DrawContext): void {
  const { g, model, palette } = context;

  if (!model.layers.routes) {
    return;
  }

  for (const route of model.routes) {
    const points = route.points.map((point) => screenOf(context, point));
    const selected = route.squadronId === model.selectedId;
    const pen = stroke(palette.ownBright, combatConfig.lineWidth, selected ? 1 : combatConfig.otherRouteAlpha);

    g.moveTo(points[0].x, points[0].y);

    for (const point of points.slice(1)) {
      g.lineTo(point.x, point.y);
    }

    g.stroke(pen);
    arrowHead(g, points[points.length - 2], points[points.length - 1], pen);

    if (selected && model.canOrder) {
      for (const point of points.slice(1)) {
        g.circle(point.x, point.y, combatConfig.waypointRadius).fill(fill(palette.background)).stroke(stroke(palette.ownBright, combatConfig.lineWidth));
      }
    }
  }
}

/**
 * The lines of the movement during the cycle that is shown: the own ones solid, the enemy ones dashed.
 */
export function drawTracks(context: DrawContext): void {
  const { g, model, palette } = context;

  const lines = (tracks: readonly Polyline[], colour: Colour, dashed: boolean) => {
    for (const track of tracks) {
      const points = track.points.map((point) => screenOf(context, point));
      const pen = stroke(colour, combatConfig.lineWidth, combatConfig.trackAlpha);

      if (dashed) {
        dashedLine(g, points, combatConfig.dash, pen);
      } else {
        g.moveTo(points[0].x, points[0].y);

        for (const point of points.slice(1)) {
          g.lineTo(point.x, point.y);
        }

        g.stroke(pen);
      }
    }
  };

  if (model.layers.myTracks) {
    lines(model.myTracks, palette.own, false);
  }

  if (model.layers.enemyTracks) {
    lines(model.enemyTracks, palette.enemy, true);
  }

  for (const mark of model.destroyed) {
    const place = screenOf(context, mark);
    const size = combatConfig.destroyedMarkSize;

    g.moveTo(place.x - size, place.y - size).lineTo(place.x + size, place.y + size);
    g.moveTo(place.x + size, place.y - size).lineTo(place.x - size, place.y + size);
  }

  g.stroke(stroke(palette.enemy, combatConfig.lineWidth));
}

/**
 * The circles of the radar and of the weapon of every own squadron, to the scale of the field: the chosen squadron has them stronger.
 * A range is not shown larger than it is, so on a far view a ring is small, and that is what the player is meant to see.
 */
export function drawRanges(context: DrawContext): void {
  const { g, model, palette, camera } = context;

  if (!model.layers.ranges) {
    return;
  }

  for (const squadron of model.squadrons) {
    const chosen = squadron.id === model.selectedId;
    const alpha = chosen ? 1 : combatConfig.ringAlpha;
    const width = chosen ? combatConfig.ringChosenWidth : 1;
    const centre = screenOf(context, squadron);
    const circle = (radiusWorld: number, colour: Colour) => {
      const points: Point[] = [];

      for (let i = 0; i <= combatConfig.ringSegments; i += 1) {
        const angle = (i / combatConfig.ringSegments) * Math.PI * 2;

        points.push({ x: centre.x + (Math.cos(angle) * radiusWorld * camera.zoom), y: centre.y + (Math.sin(angle) * radiusWorld * camera.zoom) });
      }

      dashedLine(g, points, combatConfig.dash, stroke(colour, width, alpha));
    };

    if (squadron.radarRange > 0) {
      circle(squadron.radarRange, palette.shield);
    }

    if (squadron.weaponRange > 0) {
      circle(squadron.weaponRange, palette.enemy);
    }
  }
}

/**
 * The darkening of what the radars of the own squadrons do not cover. The view of a squadron reaches as far as its radar
 * plus the spread of its ships.
 */
export function drawFog(context: DrawContext): void {
  const { g, model, palette, camera } = context;

  if (!model.layers.fog || model.deploying) {
    return;
  }

  const first = screenOf(context, { x: 0, y: 0 });
  const second = screenOf(context, { x: model.field.width, y: model.field.height });

  g.rect(first.x, first.y, second.x - first.x, second.y - first.y).fill(fill(palette.fog, combatConfig.fogAlpha));

  for (const squadron of model.squadrons) {
    if (squadron.radarRange <= 0 || squadron.stats.alive === 0) {
      continue;
    }

    const spread = Math.max(0, ...squadron.ships.filter((ship) => !ship.destroyed && !ship.left).map((ship) => Math.hypot(ship.x - squadron.x, ship.y - squadron.y)));
    const centre = screenOf(context, squadron);

    g.circle(centre.x, centre.y, (squadron.radarRange + spread) * camera.zoom).cut();
  }
}
