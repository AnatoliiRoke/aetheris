import type { HttpClient } from './http';
import { camelize } from './planetApi';

/**
 * A weapon of a design with the rounds it takes (task 00074).
 */
export interface TrainingWeapon {
  partTypeId: number;
  nameKey: string;
  /** How many of them one ship carries. */
  count: number;
  /** How many rounds the magazine of one weapon holds. */
  magazine: number;
  /** The rounds the weapon takes. */
  ammunitionIds: number[];
}

/**
 * A project of the player that a training battle may take.
 */
export interface TrainingDesign {
  designId: number;
  name: string;
  hullNameKey: string;
  classNameKey: string;
  /** The room of the hold of one ship, in tonnes. */
  holdCapacity: number;
  /** The rounds the weapons of the design take. */
  ammunitionIds: number[];
  /** The weapons of the design that take rounds. */
  weapons: TrainingWeapon[];
}

/**
 * A round or a drone a hold may carry.
 */
export interface TrainingPart {
  partTypeId: number;
  nameKey: string;
  /** What one weighs, in tonnes; a round weighs nothing in a hold. */
  weight: number;
}

/**
 * Some ships of one design.
 */
export interface TrainingShipLine {
  designId: number;
  count: number;
}

/**
 * Some of one kind of stock in the common hold.
 */
export interface TrainingHoldLine {
  /** `ammo` or `drone`. */
  kind: string;
  partTypeId: number;
  quantity: number;
}

/**
 * A wanted share of the common hold that goes to a squadron.
 */
export interface TrainingHoldShare {
  kind: string;
  partTypeId: number;
  share: number;
}

/**
 * A squadron of the formation of the player.
 */
export interface TrainingSquadronSetup {
  name: string | null;
  behaviorCode: string;
  targetRuleCode: string;
  /** The place along the zone, from zero to one. */
  deployX: number;
  /** The place in depth, from zero to one. */
  deployY: number;
  ships: TrainingShipLine[];
  holdShares: TrainingHoldShare[] | null;
}

/**
 * What the player set up for his own side.
 */
export interface TrainingPlayerSetup {
  ships: TrainingShipLine[];
  hold: TrainingHoldLine[] | null;
  /** The squadrons of the formation; `null` for one squadron with every ship. */
  squadrons: TrainingSquadronSetup[] | null;
}

/**
 * What the player set up for the enemy: how many ships; the rest is by chance.
 */
export interface TrainingEnemySetup {
  ships: TrainingShipLine[] | null;
  /** Whether the enemy has the same ships as the player. */
  mirror: boolean;
  /** The seed of the chance; the same seed makes the same enemy. */
  seed: number | null;
}

/**
 * What the player asked for.
 */
export interface TrainingSetup {
  player: TrainingPlayerSetup;
  enemy: TrainingEnemySetup;
}

/**
 * How many ships of a design a side had and what became of them.
 */
export interface TrainingSummaryLine {
  designId: number;
  name: string;
  classNameKey: string;
  total: number;
  lost: number;
  left: number;
  damaged: number;
}

/**
 * The summary of a finished training battle.
 */
export interface TrainingSummary {
  /** `victory`, `defeat` or `draw`. */
  result: string;
  cycles: number;
  maxCycles: number;
  player: TrainingSummaryLine[];
  enemy: TrainingSummaryLine[];
}

/**
 * The training session of the player.
 */
export interface TrainingSession {
  battleId: number | null;
  /** `active` or `finished`. */
  state: string;
  seed: number;
  expiresAt: string;
  setup: TrainingSetup;
  summary: TrainingSummary | null;
}

/**
 * What the screen of the training needs.
 */
export interface TrainingOverview {
  designs: TrainingDesign[];
  ammunition: TrainingPart[];
  drones: TrainingPart[];
  shipMax: number;
  squadronMax: number;
  session: TrainingSession | null;
}

/**
 * The training battles (task 00074).
 */
export interface TrainingApi {
  /** Reads the projects, the stock, the limits and the last session. */
  overview(): Promise<TrainingOverview>;
  /** Starts a training battle; the old session of the player is removed. */
  start(setup: TrainingSetup): Promise<{ battleId: number }>;
  /** Starts the same battle again with the same enemy. */
  repeat(battleId: number): Promise<{ battleId: number }>;
  /** Ends a training battle at once and removes everything of it. */
  abort(battleId: number): Promise<void>;
}

const prefix = '/api/v1/combat/training';

const ships = (lines: readonly TrainingShipLine[]) => lines.map((line) => ({ design_id: line.designId, count: line.count }));

/**
 * Writes a setup the way the server reads it.
 *
 * @param setup What the player asked for.
 */
export function setupBody(setup: TrainingSetup): unknown {
  return {
    player: {
      ships: ships(setup.player.ships),
      hold: setup.player.hold?.map((line) => ({ kind: line.kind, part_type_id: line.partTypeId, quantity: line.quantity })) ?? null,
      squadrons:
        setup.player.squadrons?.map((squadron) => ({
          name: squadron.name,
          behavior_code: squadron.behaviorCode,
          target_rule_code: squadron.targetRuleCode,
          deploy_x: squadron.deployX,
          deploy_y: squadron.deployY,
          ships: ships(squadron.ships),
          hold_shares: squadron.holdShares?.map((share) => ({ kind: share.kind, part_type_id: share.partTypeId, share: share.share })) ?? null,
        })) ?? null,
    },
    enemy: {
      ships: setup.enemy.ships === null ? null : ships(setup.enemy.ships),
      mirror: setup.enemy.mirror,
      seed: setup.enemy.seed,
    },
  };
}

/**
 * The training battles over HTTP.
 */
export function createTrainingApi(http: HttpClient): TrainingApi {
  return {
    async overview() {
      return camelize<TrainingOverview>(await http.get<unknown>(prefix));
    },
    async start(setup) {
      return camelize<{ battleId: number }>(await http.command<unknown>(`${prefix}/start`, setupBody(setup)));
    },
    async repeat(battleId) {
      return camelize<{ battleId: number }>(await http.command<unknown>(`${prefix}/repeat`, { battle_id: battleId }));
    },
    async abort(battleId) {
      await http.command<unknown>(`${prefix}/abort`, { battle_id: battleId });
    },
  };
}
