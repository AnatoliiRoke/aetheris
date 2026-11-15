import { describe, expect, it } from 'vitest';
import type { BattleView, SquadronOrder } from '../../../../api/combatApi';
import { clampCamera, fitCamera, fitZoom, panBy, screenToWorld, showsShips, worldToScreen, zoomAt } from '../model/camera';
import {
  orderOf,
  pendingOrders,
  serverOrderOf,
  settleDrafts,
  updateOrder,
  withDroneCommand,
  withFocus,
  withMovedPoint,
  withPlace,
  withPoint,
  withRetreat,
  withoutPoint,
} from '../model/draft';
import { hitTest, type HitCandidate } from '../model/hit';
import { ghostsOf, rememberEnemies } from '../model/lastKnown';
import { squadronLabels } from '../model/labels';
import { buildLog, lossesIn } from '../model/log';
import { formatClock, secondsLeft } from '../model/phase';
import { buildSceneModel } from '../model/scene';
import { buildPositions, statsOf } from '../model/squadrons';
import { buildDestroyedMarks, buildEnemyTracks, buildMyTracks, buildRoutes } from '../model/tracks';
import { zoneContains, zonePoint, zoneShares } from '../model/zone';
import { sampleSegment, sampleShip, sampleSquadron, sampleView } from './fixtures';

const viewport = { width: 1000, height: 600 };
const field = { width: 20000, height: 12000 };

describe('the camera', () => {
  it('fits the whole field and maps points both ways', () => {
    const camera = fitCamera(field, viewport);

    expect(camera.zoom).toBeCloseTo(0.05);
    const screen = worldToScreen(camera, viewport, { x: 5000, y: 3000 });

    expect(screenToWorld(camera, viewport, screen)).toEqual({ x: expect.closeTo(5000), y: expect.closeTo(3000) });
    expect(fitZoom(field, { width: 0, height: 0 })).toBe(1);
  });

  it('keeps the zoom between the whole field and the greatest zoom', () => {
    const camera = fitCamera(field, viewport);

    expect(clampCamera({ ...camera, zoom: camera.zoom / 10 }, field, viewport).zoom).toBeCloseTo(camera.zoom);
    expect(clampCamera({ ...camera, zoom: camera.zoom * 10_000 }, field, viewport).zoom).toBeLessThan(camera.zoom * 10_000);
  });

  it('zooms around a place so that the point under it stays under it', () => {
    const camera = fitCamera(field, viewport);
    const around = { x: 800, y: 200 };
    const before = screenToWorld(camera, viewport, around);
    const zoomed = zoomAt(camera, field, viewport, around, 4);
    const after = screenToWorld(zoomed, viewport, around);

    expect(zoomed.zoom).toBeGreaterThan(camera.zoom);
    expect(after.x).toBeCloseTo(before.x, 3);
    expect(after.y).toBeCloseTo(before.y, 3);
  });

  it('pans against the movement of the pointer and shows ships only when near', () => {
    const camera = fitCamera(field, viewport);
    const panned = panBy({ ...camera, zoom: camera.zoom * 2 }, field, viewport, 100, 0);

    expect(panned.x).toBeLessThan(camera.x);
    expect(showsShips(camera, field, viewport)).toBe(false);
    expect(showsShips({ ...camera, zoom: camera.zoom * 8 }, field, viewport)).toBe(true);
  });
});

describe('the zone of the deployment', () => {
  const west = { edge: 'west', minX: 0, minY: 0, maxX: 2000, maxY: 12000 };
  const south = { edge: 'south', minX: 0, minY: 0, maxX: 20000, maxY: 2000 };

  it('puts a place along the edge and in depth, as the server does', () => {
    expect(zonePoint(west, 0.5, 0.25)).toEqual({ x: 500, y: 6000 });
    expect(zonePoint({ ...west, edge: 'east' }, 0.5, 0.25)).toEqual({ x: 1500, y: 6000 });
    expect(zonePoint(south, 0.25, 0.5)).toEqual({ x: 5000, y: 1000 });
    expect(zonePoint({ ...south, edge: 'north' }, 0.25, 0.5)).toEqual({ x: 5000, y: 1000 });
  });

  it('turns a place back into shares and cuts a place outside to the nearest edge', () => {
    expect(zoneShares(west, { x: 500, y: 6000 })).toEqual({ along: 0.5, depth: 0.25 });
    expect(zoneShares(west, { x: 9000, y: -50 })).toEqual({ along: 0, depth: 1 });
    expect(zoneContains(west, { x: 1999, y: 10 })).toBe(true);
    expect(zoneContains(west, { x: 2001, y: 10 })).toBe(false);
  });
});

describe('the squadrons on the field', () => {
  it('counts what a squadron has left from the ships that are in the fight', () => {
    const stats = statsOf([sampleShip({ shield: 10, armor: 25 }), sampleShip({ id: 2, destroyed: true }), sampleShip({ id: 3, isCarrier: true, drones: { '9': 4 } })]);

    expect(stats.alive).toBe(2);
    expect(stats.shield).toBeCloseTo((10 + 20) / 40);
    expect(stats.armor).toBeCloseTo((25 + 50) / 100);
    expect(stats.drones).toBe(4);
    expect(stats.hasCarrier).toBe(true);
    expect(stats.rounds).toBe(80);
  });

  it('stands at the centre of its ships in the orders and at its shares of the zone in the deployment', () => {
    const [orders] = buildPositions(sampleView());
    const [deploy] = buildPositions(sampleView({ phase: 'deploy' }));
    const [moved] = buildPositions(sampleView({ phase: 'deploy' }), undefined, { 11: { deployX: 1, deployY: 0 } });

    expect(orders).toMatchObject({ x: 1100, y: 1000, radarRange: 800, weaponRange: 400 });
    expect(deploy).toMatchObject({ x: 500, y: 6000 });
    expect(moved).toMatchObject({ x: 0, y: 12000 });
  });

  it('takes the ships of a past cycle in place of the ships of the view', () => {
    const [past] = buildPositions(sampleView(), sampleSegment().positionsBefore);

    expect(past).toMatchObject({ x: 850, y: 900 });
  });
});

describe('tracks, routes and marks', () => {
  it('draws only the tracks that have a direction', () => {
    const segment = sampleSegment();

    expect(buildMyTracks(segment)).toHaveLength(1);
    expect(buildEnemyTracks(segment)).toHaveLength(1);
    expect(buildMyTracks(null)).toEqual([]);
  });

  it('marks the ships that were lost in the cycle and not before', () => {
    expect(buildDestroyedMarks(sampleSegment())).toEqual([{ shipId: 2, x: 1200, y: 1000 }]);
    expect(buildDestroyedMarks(null)).toEqual([]);
  });

  it('draws a route from the squadron through the points of its orders', () => {
    const order: SquadronOrder = { ...serverOrderOf(sampleSquadron(), 'orders'), route: [{ x: 2000, y: 2000 }] };
    const lines = buildRoutes(new Map([[11, { x: 1100, y: 1000 }]]), new Map([[11, order]]));

    expect(lines).toEqual([{ squadronId: 11, points: [{ x: 1100, y: 1000 }, { x: 2000, y: 2000 }] }]);
  });
});

describe('what a click hits', () => {
  const camera = { x: 0, y: 0, zoom: 1 };
  const view = { width: 200, height: 200 };
  const candidates: HitCandidate[] = [
    { kind: 'enemy', id: 90, x: 10, y: 10, radius: 7 },
    { kind: 'squadron', id: 11, x: 12, y: 10, radius: 14 },
    { kind: 'waypoint', id: 11, index: 0, x: 14, y: 10, radius: 6 },
  ];

  it('prefers a point of a route over a squadron over an enemy', () => {
    const middle = worldToScreen(camera, view, { x: 12, y: 10 });

    expect(hitTest(candidates, middle, camera, view)).toEqual({ kind: 'waypoint', id: 11, index: 0 });
    expect(hitTest(candidates.slice(0, 2), middle, camera, view)).toEqual({ kind: 'squadron', id: 11, index: undefined });
  });

  it('finds nothing on the empty field', () => {
    expect(hitTest(candidates, { x: 190, y: 190 }, camera, view)).toBeNull();
  });
});

describe('the orders a player writes', () => {
  const squadron = sampleSquadron();

  it('starts from what the server holds, and the place belongs to the deployment alone', () => {
    expect(serverOrderOf(squadron, 'orders')).toMatchObject({ behaviorCode: 'behavior_1', deployX: null, deployY: null });
    expect(serverOrderOf(squadron, 'deploy')).toMatchObject({ deployX: 0.5, deployY: 0.25 });
  });

  it('adds, moves and takes out the points of a route, and a retreat empties the route', () => {
    let order = withPoint(serverOrderOf(squadron, 'orders'), { x: 1, y: 2 });

    order = withPoint(order, { x: 3, y: 4 });
    order = withMovedPoint(order, 0, { x: 9, y: 9 });
    expect(order.route).toEqual([{ x: 9, y: 9 }, { x: 3, y: 4 }]);
    expect(withoutPoint(order, 0).route).toEqual([{ x: 3, y: 4 }]);
    expect(withMovedPoint(order, 7, { x: 0, y: 0 })).toBe(order);
    expect(withRetreat(order, true)).toMatchObject({ retreat: true, route: [] });
  });

  it('gives a command to the drones and takes it back by the same command, and names a focus', () => {
    const order = serverOrderOf(squadron, 'orders');

    expect(withDroneCommand(order, 'launch').droneCommand).toBe('launch');
    expect(withDroneCommand(withDroneCommand(order, 'launch'), 'launch').droneCommand).toBeNull();
    expect(withFocus(order, 90).focusShipId).toBe(90);
    expect(withPlace(order, 0.1, 0.9)).toMatchObject({ deployX: 0.1, deployY: 0.9 });
  });

  it('sends no place once the deployment is over', () => {
    const squadron = sampleSquadron();
    const drafts = updateOrder({}, squadron, 'deploy', (order) => withPlace(order, 0.9, 0.9));

    expect(pendingOrders(drafts, sampleView({ phase: 'deploy' }))).toHaveLength(1);
    expect(pendingOrders(drafts, sampleView({ phase: 'orders' }))).toEqual([]);
    expect(settleDrafts(drafts, sampleView({ phase: 'orders' }))).toEqual({});
  });

  it('sends only what differs from the server, and drops a draft the server now holds', () => {
    const view = sampleView();
    const drafts = updateOrder({}, squadron, 'orders', (order) => withFocus(order, 90));

    expect(orderOf(squadron, drafts, 'orders').focusShipId).toBe(90);
    expect(pendingOrders(drafts, view)).toHaveLength(1);
    expect(pendingOrders({}, view)).toEqual([]);

    const held: BattleView = { ...view, mySquadrons: [{ ...squadron, order: drafts[11] }] };

    expect(pendingOrders(drafts, held)).toEqual([]);
    expect(settleDrafts(drafts, held)).toEqual({});
    expect(settleDrafts(drafts, { ...view, mySquadrons: [] })).toEqual({});
  });
});

describe('the memory of the enemy', () => {
  it('remembers an enemy seen once and shows it where it was last seen when it is out of sight', () => {
    const seen = sampleView({ cycle: 1 });
    const known = rememberEnemies(new Map(), seen);
    const later = sampleView({ cycle: 3, visibleEnemies: [] });

    expect(ghostsOf(known, seen)).toEqual([]);
    expect(ghostsOf(rememberEnemies(known, later), later)).toEqual([{ shipId: 90, x: 5000, y: 4000, lastSeenCycle: 1 }]);
  });
});

describe('the log, the clock and the names', () => {
  it('gives every line of the log a text, and an unknown type the general one', () => {
    const entries = buildLog(sampleSegment(), 10);

    expect(entries.map((entry) => entry.key)).toEqual(['combat.log.fire_summary', 'combat.log.ship_destroyed', 'combat.log.unknown']);
    expect(lossesIn(sampleSegment())).toBe(1);
    expect(buildLog(sampleSegment(), 1)).toHaveLength(1);
    expect(buildLog(null, 10)).toEqual([]);
  });

  it('writes the time that is left as minutes and seconds, never below zero', () => {
    const now = Date.parse('2026-11-15T12:00:00Z');

    expect(secondsLeft('2026-11-15T12:04:12Z', now)).toBe(252);
    expect(secondsLeft('2026-11-15T11:59:00Z', now)).toBe(0);
    expect(formatClock(252)).toBe('04:12');
  });

  it('names an unnamed squadron by its number along its fleet', () => {
    const view = sampleView({ mySquadrons: [sampleSquadron({ id: 1, name: 'Сокіл' }), sampleSquadron({ id: 2, name: '  ' }), sampleSquadron({ id: 3, name: '', fleetId: 2 })] });
    const labels = squadronLabels(view, (number) => `Ескадрилья ${number}`);

    expect([labels.get(1), labels.get(2), labels.get(3)]).toEqual(['Сокіл', 'Ескадрилья 2', 'Ескадрилья 1']);
  });
});

describe('the picture of the scene', () => {
  const layers = { routes: true, myTracks: true, enemyTracks: true, ranges: true, fog: true, lastKnown: true };

  it('shows the zone and no route in the deployment, and routes with tracks afterwards', () => {
    const deploy = buildSceneModel({ view: sampleView({ phase: 'deploy' }), segment: null, historical: false, canOrder: true, drafts: {}, lastKnown: new Map(), selectedId: 11, layers });
    const drafts = updateOrder({}, sampleSquadron(), 'orders', (order) => withPoint(order, { x: 3000, y: 3000 }));
    const orders = buildSceneModel({ view: sampleView(), segment: sampleSegment(), historical: false, canOrder: true, drafts, lastKnown: new Map(), selectedId: 11, layers });

    expect(deploy).toMatchObject({ deploying: true, routes: [] });
    expect(deploy.zone).not.toBeNull();
    expect(orders.zone).toBeNull();
    expect(orders.routes).toHaveLength(1);
    expect(orders.myTracks).toHaveLength(1);
    expect(orders.destroyed).toHaveLength(1);
    expect(orders.enemies).toHaveLength(1);
  });

  it('shows a past cycle without enemies in sight and without routes', () => {
    const past = buildSceneModel({ view: sampleView(), segment: sampleSegment(), historical: true, canOrder: false, drafts: {}, lastKnown: new Map(), selectedId: null, layers });

    expect(past.enemies).toEqual([]);
    expect(past.routes).toEqual([]);
    expect(past.squadrons[0].ships.some((ship) => ship.destroyed)).toBe(true);
  });
});
