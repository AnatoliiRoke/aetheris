import { serverConfig } from '../config/server';
import { combatConfig } from '../config/combat';
import type { HttpClient } from './http';
import { camelize } from './planetApi';

const prefix = '/api/v1/combat';

/**
 * The phases of a battle, as the server names them.
 */
export const battlePhases = {
  deploy: 'deploy',
  orders: 'orders',
  resolve: 'resolve',
  finished: 'finished',
} as const;

/**
 * The commands for the drones of a squadron that an order may carry.
 */
export const droneCommands = {
  launch: 'launch',
  recall: 'recall',
} as const;

/**
 * What a segment of the log says, as the engine names the lines.
 */
export const logTypes = {
  fireSummary: 'fire_summary',
  shipDestroyed: 'ship_destroyed',
  moduleDestroyed: 'module_destroyed',
  droneDestroyed: 'drone_destroyed',
  squadronLeft: 'squadron_left',
  shieldDown: 'shield_down',
} as const;

/**
 * The kinds of the bodies of the field.
 */
export const fieldObjectKinds = {
  planet: 'planet',
  asteroidField: 'asteroid_field',
} as const;

/**
 * The ways a segment ended.
 */
export const outcomeKinds = {
  continue: 'continue',
  sideWon: 'side_won',
  draw: 'draw',
} as const;

/**
 * A battle the player takes part in (`GET /combat/active`).
 */
export interface ActiveBattle {
  battleId: number;
  phase: string;
  cycle: number;
  phaseEndsAt: string;
  sectorId: number;
  myFleetIds: number[];
  /** Whether the battle is a training battle (task 00074). */
  isTraining?: boolean;
}

/**
 * A body of the field: a planet or a field of asteroids.
 */
export interface FieldObject {
  kind: string;
  x: number;
  y: number;
  radius: number;
}

/**
 * The field of a battle.
 */
export interface BattleField {
  width: number;
  height: number;
  objects: FieldObject[];
}

/**
 * The zone of the deployment of the side of the player. The places of the squadrons are shares of it.
 */
export interface BattleZone {
  /** The edge of the field the zone lies at: `west`, `east`, `south` or `north`. */
  edge: string;
  minX: number;
  minY: number;
  maxX: number;
  maxY: number;
}

/**
 * A ship of the player in a battle.
 */
export interface BattleShip {
  id: number;
  x: number;
  y: number;
  hull: number;
  hullMax: number;
  armor: number;
  armorMax: number;
  shield: number;
  shieldMax: number;
  hullGroupId: number;
  isCarrier: boolean;
  /** The rounds the ship carries, by the part they are. */
  ammo: Record<string, number>;
  /** The drones in the hold of the ship, by the part they are. */
  drones: Record<string, number>;
  /** The detection of the best working radar of the ship; the reach on a target of the full signature. */
  radarRange: number;
  /** The range of the longest weapon that works. */
  weaponRange: number;
  destroyed: boolean;
  left: boolean;
}

/**
 * A point of a route.
 */
export interface RoutePoint {
  x: number;
  y: number;
}

/**
 * The orders of a squadron for the cycle (the body of `POST /combat/orders` and what the view returns).
 */
export interface SquadronOrder {
  squadronId: number;
  route: RoutePoint[] | null;
  behaviorCode: string | null;
  targetRuleCode: string | null;
  focusShipId: number | null;
  droneCommand: string | null;
  retreat: boolean;
  deployX: number | null;
  deployY: number | null;
}

/**
 * A squadron of the player in a battle.
 */
export interface BattleSquadron {
  id: number;
  name: string;
  fleetId: number;
  shipIds: number[];
  behaviorCode: string;
  targetRuleCode: string;
  order: SquadronOrder | null;
  deployX: number;
  deployY: number;
  ships: BattleShip[];
}

/**
 * An enemy ship the side sees now.
 */
export interface VisibleEnemy {
  shipId: number;
  x: number;
  y: number;
  hullGroupId: number;
  lastSeenCycle: number;
}

/**
 * A formation of a fleet the player may put on it in the deployment.
 */
export interface BattleFormationItem {
  id: number;
  name: string;
  isDefault: boolean;
}

/**
 * The formations of one fleet of the player.
 */
export interface BattleFleetFormations {
  fleetId: number;
  items: BattleFormationItem[];
}

/**
 * A battle as the side of the player sees it (`GET /combat/{id}` and the answer of every command).
 */
export interface BattleView {
  battleId: number;
  phase: string;
  cycle: number;
  maxCycles: number;
  phaseEndsAt: string;
  field: BattleField;
  myZone: BattleZone;
  mySquadrons: BattleSquadron[];
  visibleEnemies: VisibleEnemy[];
  formations: BattleFleetFormations[];
  ready: boolean;
  myRole: string;
  /** Whether the battle is a training battle: nothing it does reaches the game (task 00074). */
  isTraining?: boolean;
}

/**
 * The line of the way of a squadron through a cycle.
 */
export interface BattleTrack {
  squadronId: number;
  points: RoutePoint[];
}

/**
 * A line of the log of a cycle.
 */
export interface BattleLogLine {
  tick: number;
  type: string;
  shipId: number;
  shots: number;
  hits: number;
  /** Who the ship of the line is, or `null` when the ship is not known. */
  ship?: BattleLogActor | null;
  /** The squadron that fired, for a summary of the fire. */
  from?: BattleLogActor | null;
  /** The squadron that was fired at, for a summary of the fire. */
  to?: BattleLogActor | null;
  /** The key of the name of the module that was lost. */
  moduleNameKey?: string | null;
}

/**
 * Who a line of the log is about: the squadron and, for an own ship, its project. The name of a squadron and the project of a ship of
 * the other side are never told.
 */
export interface BattleLogActor {
  own: boolean;
  squadronId: number;
  /** The place of the squadron among the squadrons of its side, from one. */
  squadronNumber: number;
  squadronName: string | null;
  projectName: string | null;
  /** The key of the name of the class of the hull. */
  classNameKey: string | null;
}

/**
 * What a cycle did, for the side of the player (`GET /combat/{id}/segments/{cycle}`).
 */
export interface BattleSegment {
  cycle: number;
  positionsBefore: BattleShip[];
  positionsAfter: BattleShip[];
  myTracks: BattleTrack[];
  enemyTracks: BattleTrack[];
  log: BattleLogLine[];
  outcome: string;
}

/**
 * The rounds or the drones of one kind that a ship gets from the stock of the fleet.
 */
export interface HoldRounds {
  partTypeId: number;
  quantity: number;
}

/**
 * What one ship gets from the stock of the fleet.
 */
export interface ShipHoldInput {
  shipId: number;
  ammo: HoldRounds[];
  drones: HoldRounds[];
}

/**
 * A change of the squadrons: a part of a squadron leaves into a new one, or a squadron joins another.
 */
export type SquadronChange =
  | { action: 'split'; squadronId: number; shipIds: number[] }
  | { action: 'merge'; squadronId: number; targetSquadronId: number };

/**
 * What the server tells the screen through the hub. The document holds the battle, the phase and the cycle,
 * and nothing of what a side does not see.
 */
export interface CombatEvent {
  /** `combat.started`, `combat.phase_changed`, `combat.segment_ready` or `combat.finished`; `combat.reconnected` when the hub came back. */
  type: string;
  /** The battle, or `null` for the event of the hub itself. */
  battleId: number | null;
  phase: string | null;
  cycle: number | null;
}

/**
 * The events the screen waits for.
 */
export const combatEventTypes = {
  started: 'combat.started',
  phaseChanged: 'combat.phase_changed',
  segmentReady: 'combat.segment_ready',
  finished: 'combat.finished',
  reconnected: 'combat.reconnected',
} as const;

/**
 * The battle interface of the server.
 */
export interface CombatApi {
  /** The battles the player takes part in. */
  activeBattles(): Promise<ActiveBattle[]>;
  /** A battle as the side of the player sees it. */
  battle(battleId: number): Promise<BattleView>;
  /** What a cycle did; refused until the cycle is counted. */
  segment(battleId: number, cycle: number): Promise<BattleSegment>;
  /** Gives the orders of some squadrons; an order that comes again replaces the one before it. */
  giveOrders(battleId: number, orders: SquadronOrder[]): Promise<BattleView>;
  /** Says the side is ready, or takes it back. */
  setReady(battleId: number, ready: boolean): Promise<BattleView>;
  /** Puts another formation on a fleet; the deployment only. */
  switchFormation(request: { battleId: number; fleetId: number; formationId: number }): Promise<BattleView>;
  /** Writes the squadrons of the battle into a formation of the fleet. */
  saveFormation(request: { battleId: number; fleetId: number; formationId: number }): Promise<BattleView>;
  /** Divides the rounds and the drones of the fleet between its ships; the deployment only. */
  splitHold(request: { battleId: number; fleetId: number; ships: ShipHoldInput[] }): Promise<BattleView>;
  /** Splits a squadron or joins two. */
  changeSquadrons(battleId: number, change: SquadronChange): Promise<BattleView>;
  /**
   * Listens to the events of the battles of the player. The hub is opened when the first listener comes and closed
   * when the last one goes, so the screens that do not need events do not hold a connection.
   *
   * @returns The function that stops the listening.
   */
  subscribe(listener: (event: CombatEvent) => void): () => void;
}

/**
 * The orders as the body of a request.
 */
function toOrderPayload(order: SquadronOrder) {
  return {
    squadron_id: order.squadronId,
    route: order.route === null ? null : order.route.map((point) => ({ x: point.x, y: point.y })),
    behavior_code: order.behaviorCode,
    target_rule_code: order.targetRuleCode,
    focus_ship_id: order.focusShipId,
    drone_command: order.droneCommand,
    retreat: order.retreat,
    deploy_x: order.deployX,
    deploy_y: order.deployY,
  };
}

interface HubEnvelope {
  seq: number;
  type: string;
  payload: string;
  createdAt: string;
}

interface HubPayload {
  battle_id?: number;
  phase?: string | null;
  cycle?: number | null;
}

/**
 * The connection to the hub of the game, shared by the listeners of the screens (task 00069). The library of the hub is
 * loaded when the first listener comes, so the screens that never listen do not carry it.
 *
 * @param refreshSession Asks the server for something that needs the session, so an expired session is renewed
 * before the hub is asked to connect again.
 */
export function createCombatEvents(refreshSession: () => Promise<unknown>): (listener: (event: CombatEvent) => void) => () => void {
  const listeners = new Set<(event: CombatEvent) => void>();
  let connection: { stop: () => Promise<void> } | null = null;
  let starting = false;
  let attempt = 0;
  let retryTimer: ReturnType<typeof setTimeout> | null = null;

  const emit = (event: CombatEvent) => {
    for (const listener of listeners) {
      listener(event);
    }
  };

  const connect = async (): Promise<void> => {
    if (starting || connection !== null || listeners.size === 0) {
      return;
    }

    starting = true;

    try {
      const signalr = await import('@microsoft/signalr');
      const hub = new signalr.HubConnectionBuilder()
        .withUrl(serverConfig.hubUrl)
        .withAutomaticReconnect()
        .configureLogging(signalr.LogLevel.None)
        .build();

      hub.on('gameEvent', (envelope: HubEnvelope) => {
        if (!envelope.type.startsWith('combat.')) {
          return;
        }

        let payload: HubPayload = {};

        try {
          payload = JSON.parse(envelope.payload) as HubPayload;
        } catch {
          // A document that is not JSON still tells the screen that something changed.
        }

        emit({ type: envelope.type, battleId: payload.battle_id ?? null, phase: payload.phase ?? null, cycle: payload.cycle ?? null });
      });
      // Events that came while the hub was away are lost: the screens read the battle again.
      hub.onreconnected(() => emit({ type: combatEventTypes.reconnected, battleId: null, phase: null, cycle: null }));

      await hub.start();
      attempt = 0;

      if (listeners.size === 0) {
        await hub.stop();

        return;
      }

      connection = hub;
    } catch {
      const pauses = combatConfig.hubRetryDelaysMs;
      const pause = pauses[Math.min(attempt, pauses.length - 1)];

      attempt += 1;
      retryTimer = setTimeout(() => {
        retryTimer = null;
        void refreshSession().catch(() => undefined).then(connect);
      }, pause);
    } finally {
      starting = false;
    }
  };

  return (listener) => {
    listeners.add(listener);
    void connect();

    return () => {
      listeners.delete(listener);

      if (listeners.size > 0) {
        return;
      }

      if (retryTimer !== null) {
        clearTimeout(retryTimer);
        retryTimer = null;
      }

      const open = connection;

      connection = null;
      attempt = 0;

      if (open !== null) {
        void open.stop();
      }
    };
  };
}

/**
 * The battle endpoints over HTTP.
 */
export function createCombatApi(http: HttpClient): CombatApi {
  const subscribe = createCombatEvents(() => http.get('/api/v1/auth/me'));

  return {
    async activeBattles() {
      return camelize<ActiveBattle[]>(await http.get<unknown>(`${prefix}/active`));
    },
    async battle(battleId) {
      return camelize<BattleView>(await http.get<unknown>(`${prefix}/${battleId}`));
    },
    async segment(battleId, cycle) {
      return camelize<BattleSegment>(await http.get<unknown>(`${prefix}/${battleId}/segments/${cycle}`));
    },
    async giveOrders(battleId, orders) {
      return camelize<BattleView>(await http.command<unknown>(`${prefix}/orders`, { battle_id: battleId, orders: orders.map(toOrderPayload) }));
    },
    async setReady(battleId, ready) {
      return camelize<BattleView>(await http.command<unknown>(`${prefix}/ready`, { battle_id: battleId, ready }));
    },
    async switchFormation(request) {
      return camelize<BattleView>(
        await http.command<unknown>(`${prefix}/formation`, { battle_id: request.battleId, fleet_id: request.fleetId, formation_id: request.formationId }),
      );
    },
    async saveFormation(request) {
      return camelize<BattleView>(
        await http.command<unknown>(`${prefix}/formation/save`, { battle_id: request.battleId, fleet_id: request.fleetId, formation_id: request.formationId }),
      );
    },
    async splitHold(request) {
      return camelize<BattleView>(
        await http.command<unknown>(`${prefix}/hold`, {
          battle_id: request.battleId,
          fleet_id: request.fleetId,
          ships: request.ships.map((ship) => ({
            ship_id: ship.shipId,
            ammo: ship.ammo.map((rounds) => ({ part_type_id: rounds.partTypeId, quantity: rounds.quantity })),
            drones: ship.drones.map((rounds) => ({ part_type_id: rounds.partTypeId, quantity: rounds.quantity })),
          })),
        }),
      );
    },
    async changeSquadrons(battleId, change) {
      return camelize<BattleView>(
        await http.command<unknown>(`${prefix}/squadrons`, {
          battle_id: battleId,
          action: change.action,
          squadron_id: change.squadronId,
          ship_ids: change.action === 'split' ? change.shipIds : null,
          target_squadron_id: change.action === 'merge' ? change.targetSquadronId : null,
        }),
      );
    },
    subscribe,
  };
}
