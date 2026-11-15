import type { BattleSegment, BattleShip, BattleSquadron, BattleView } from '../../../../api/combatApi';

/**
 * A ship of the player in a battle, with a full shield, armor and hull.
 */
export function sampleShip(overrides: Partial<BattleShip> = {}): BattleShip {
  return {
    id: 1,
    x: 1000,
    y: 1000,
    hull: 100,
    hullMax: 100,
    armor: 50,
    armorMax: 50,
    shield: 20,
    shieldMax: 20,
    hullGroupId: 1,
    isCarrier: false,
    ammo: { '7': 40 },
    drones: {},
    radarRange: 800,
    weaponRange: 400,
    destroyed: false,
    left: false,
    ...overrides,
  };
}

/**
 * A squadron of two ships of one fleet.
 */
export function sampleSquadron(overrides: Partial<BattleSquadron> = {}): BattleSquadron {
  return {
    id: 11,
    name: '',
    fleetId: 1,
    shipIds: [1, 2],
    behaviorCode: 'behavior_1',
    targetRuleCode: 'target_rule_1',
    order: null,
    deployX: 0.5,
    deployY: 0.25,
    ships: [sampleShip({ id: 1, x: 1000, y: 1000 }), sampleShip({ id: 2, x: 1200, y: 1000 })],
    ...overrides,
  };
}

/**
 * A battle in its orders, cycle 2 of 6, with one squadron of two ships and one visible enemy.
 */
export function sampleView(overrides: Partial<BattleView> = {}): BattleView {
  return {
    battleId: 5,
    phase: 'orders',
    cycle: 2,
    maxCycles: 6,
    phaseEndsAt: '2026-11-15T12:10:00Z',
    field: { width: 20000, height: 12000, objects: [{ kind: 'planet', x: 10000, y: 6000, radius: 800 }, { kind: 'asteroid_field', x: 14000, y: 3000, radius: 1200 }] },
    myZone: { edge: 'west', minX: 0, minY: 0, maxX: 2000, maxY: 12000 },
    mySquadrons: [sampleSquadron()],
    visibleEnemies: [{ shipId: 90, x: 5000, y: 4000, hullGroupId: 2, lastSeenCycle: 2 }],
    formations: [{ fleetId: 1, items: [{ id: 10, name: 'Клин', isDefault: true }, { id: 11, name: 'Стіна', isDefault: false }] }],
    ready: false,
    myRole: 'attacker',
    ...overrides,
  };
}

/**
 * What a cycle did: one own track, one enemy track, one ship lost and two lines of the log.
 */
export function sampleSegment(overrides: Partial<BattleSegment> = {}): BattleSegment {
  return {
    cycle: 1,
    positionsBefore: [sampleShip({ id: 1, x: 800, y: 900 }), sampleShip({ id: 2, x: 900, y: 900 })],
    positionsAfter: [sampleShip({ id: 1, x: 1000, y: 1000 }), sampleShip({ id: 2, x: 1200, y: 1000, destroyed: true })],
    myTracks: [{ squadronId: 11, points: [{ x: 800, y: 900 }, { x: 1000, y: 1000 }] }, { squadronId: 12, points: [{ x: 5, y: 5 }] }],
    enemyTracks: [{ squadronId: 90, points: [{ x: 5200, y: 4100 }, { x: 5000, y: 4000 }] }],
    log: [
      { tick: 3, type: 'fire_summary', shipId: 1, shots: 4, hits: 3 },
      { tick: 9, type: 'ship_destroyed', shipId: 2, shots: 0, hits: 0 },
      { tick: 12, type: 'something_new', shipId: 1, shots: 0, hits: 0 },
    ],
    outcome: 'continue',
    ...overrides,
  };
}
