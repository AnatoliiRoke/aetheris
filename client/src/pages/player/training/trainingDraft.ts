import { trainingConfig } from '../../../config/training';
import type {
  TrainingDesign,
  TrainingHoldLine,
  TrainingOverview,
  TrainingPart,
  TrainingSetup,
  TrainingShipLine,
  TrainingSquadronSetup,
} from '../../../api/trainingApi';

/** The kinds of stock a hold carries, as the server names them. */
export const holdKinds = { ammo: 'ammo', drone: 'drone' } as const;

/**
 * How many ships of every design a side has, by design.
 */
export type ShipCounts = Readonly<Record<number, number>>;

/**
 * A squadron while the player edits it: how many ships of every design it holds.
 */
export interface SquadronDraft {
  /** A key of the card that stays the same while the squadrons change. */
  key: number;
  name: string;
  behaviorCode: string;
  targetRuleCode: string;
  deployX: number;
  deployY: number;
  ships: ShipCounts;
}

/**
 * What the player sets up while he looks at the form.
 */
export interface TrainingDraft {
  /** The ships of the player. */
  player: ShipCounts;
  /** The rounds, by round. */
  ammo: Readonly<Record<number, number>>;
  /** The drones, by drone. */
  drones: Readonly<Record<number, number>>;
  /** The squadrons the player made, or `null` for one squadron with every ship. */
  squadrons: readonly SquadronDraft[] | null;
  /** Whether the enemy has the same ships as the player. */
  mirror: boolean;
  /** The ships of the enemy when it is not a mirror. */
  enemy: ShipCounts;
  /** The seed of the chance the enemy is made from. */
  seed: number;
}

/**
 * What is wrong with the form.
 */
export type TrainingFault = 'no_ships' | 'ship_limit' | 'enemy_no_ships' | 'enemy_ship_limit' | 'hold_heavy';

/**
 * Sums the ships of a side.
 *
 * @param counts The ships by design.
 */
export function totalOf(counts: ShipCounts): number {
  return Object.values(counts).reduce((sum, count) => sum + count, 0);
}

/**
 * A draft with no ships: the player adds some.
 *
 * @param seed The first seed of the enemy.
 */
export function emptyDraft(seed: number): TrainingDraft {
  return { player: {}, ammo: {}, drones: {}, squadrons: null, mirror: true, enemy: {}, seed };
}

/**
 * Makes the form again from the setup of the last session, so a change of it starts from what was fought.
 *
 * @param setup The setup of the session.
 * @param seed The seed the enemy was made from.
 */
export function draftOfSetup(setup: TrainingSetup, seed: number): TrainingDraft {
  const counts = (lines: readonly TrainingShipLine[]) => Object.fromEntries(lines.map((line) => [line.designId, line.count]));
  const hold = (kind: string) => Object.fromEntries((setup.player.hold ?? []).filter((line) => line.kind === kind).map((line) => [line.partTypeId, line.quantity]));

  return {
    player: counts(setup.player.ships),
    ammo: hold(holdKinds.ammo),
    drones: hold(holdKinds.drone),
    squadrons:
      setup.player.squadrons?.map((squadron, index) => ({
        key: index + 1,
        name: squadron.name ?? '',
        behaviorCode: squadron.behaviorCode,
        targetRuleCode: squadron.targetRuleCode,
        deployX: squadron.deployX,
        deployY: squadron.deployY,
        ships: counts(squadron.ships),
      })) ?? null,
    mirror: setup.enemy.mirror,
    enemy: counts(setup.enemy.ships ?? []),
    seed,
  };
}

/**
 * Sets the number of ships of a design; a number below zero or one that is not whole is zero.
 *
 * @param counts The ships by design.
 * @param designId The design.
 * @param count The new number.
 */
export function withCount(counts: ShipCounts, designId: number, count: number): ShipCounts {
  const next = { ...counts };
  const whole = Number.isFinite(count) ? Math.max(0, Math.floor(count)) : 0;

  if (whole === 0) {
    delete next[designId];
  } else {
    next[designId] = whole;
  }

  return next;
}

/**
 * Keeps the squadrons holding every ship of the side exactly once whatever the player changes: a design that has fewer ships
 * than the squadrons hold loses them from the last squadrons, and one that has more gives the rest to the first squadron.
 *
 * @param squadrons The squadrons the player made.
 * @param totals The ships of the side by design.
 */
export function fitSquadrons(squadrons: readonly SquadronDraft[], totals: ShipCounts): SquadronDraft[] {
  if (squadrons.length === 0) {
    return [];
  }

  const fitted = squadrons.map((squadron) => ({ ...squadron, ships: { ...squadron.ships } as Record<number, number> }));

  for (const designId of new Set([...Object.keys(totals).map(Number), ...squadrons.flatMap((squadron) => Object.keys(squadron.ships).map(Number))])) {
    const total = totals[designId] ?? 0;
    let held = fitted.reduce((sum, squadron) => sum + (squadron.ships[designId] ?? 0), 0);

    for (let index = fitted.length - 1; index > 0 && held > total; index--) {
      const take = Math.min(fitted[index].ships[designId] ?? 0, held - total);

      fitted[index].ships[designId] = (fitted[index].ships[designId] ?? 0) - take;
      held -= take;
    }

    if (held > total) {
      fitted[0].ships[designId] = Math.max(0, (fitted[0].ships[designId] ?? 0) - (held - total));
    } else if (held < total) {
      fitted[0].ships[designId] = (fitted[0].ships[designId] ?? 0) + (total - held);
    }

    for (const squadron of fitted) {
      if (squadron.ships[designId] === 0) {
        delete squadron.ships[designId];
      }
    }
  }

  return fitted;
}

/**
 * Makes one more squadron with the first behavior and rule of the targets, in the middle of the zone.
 *
 * @param squadrons The squadrons so far.
 * @param key The key of the new one.
 * @param behaviorCode The behavior it starts with.
 * @param targetRuleCode The rule of the targets it starts with.
 */
export function addSquadron(squadrons: readonly SquadronDraft[], key: number, behaviorCode: string, targetRuleCode: string): SquadronDraft[] {
  return [
    ...squadrons,
    { key, name: '', behaviorCode, targetRuleCode, deployX: trainingConfig.defaultPlace, deployY: trainingConfig.defaultPlace, ships: {} },
  ];
}

/**
 * Takes a squadron away and gives its ships to the first one that is left.
 *
 * @param squadrons The squadrons.
 * @param key The squadron to remove.
 * @param totals The ships of the side by design.
 */
export function removeSquadron(squadrons: readonly SquadronDraft[], key: number, totals: ShipCounts): SquadronDraft[] {
  return fitSquadrons(
    squadrons.filter((squadron) => squadron.key !== key),
    totals,
  );
}

/**
 * Sets how many ships of a design a squadron holds. The other squadrons give up ships, the first one first, when the squadron
 * takes more than is left, and the first of them takes the rest when it holds fewer, so every ship stays in exactly one squadron.
 *
 * @param squadrons The squadrons.
 * @param designId The design.
 * @param key The squadron that changes.
 * @param count The new number of the ships of the design in the squadron.
 * @param totals The ships of the side by design.
 */
export function setSquadronShips(squadrons: readonly SquadronDraft[], designId: number, key: number, count: number, totals: ShipCounts): SquadronDraft[] {
  const total = totals[designId] ?? 0;
  const bounded = Math.min(total, Math.max(0, Number.isFinite(count) ? Math.floor(count) : 0));
  const next = squadrons.map((squadron) => ({ ...squadron, ships: { ...squadron.ships } as Record<number, number> }));
  const own = next.find((squadron) => squadron.key === key);

  if (own === undefined) {
    return next;
  }

  own.ships[designId] = bounded;

  const others = next.filter((squadron) => squadron.key !== key);
  let surplus = next.reduce((sum, squadron) => sum + (squadron.ships[designId] ?? 0), 0) - total;

  for (const other of others) {
    if (surplus <= 0) {
      break;
    }

    const take = Math.min(other.ships[designId] ?? 0, surplus);

    other.ships[designId] = (other.ships[designId] ?? 0) - take;
    surplus -= take;
  }

  if (surplus < 0) {
    const receiver = others[0] ?? own;

    receiver.ships[designId] = (receiver.ships[designId] ?? 0) - surplus;
  }

  for (const squadron of next) {
    if ((squadron.ships[designId] ?? 0) === 0) {
      delete squadron.ships[designId];
    }
  }

  return next;
}

/**
 * The rounds the weapons of the chosen ships take.
 *
 * @param designs The designs of the player.
 * @param counts The ships by design.
 */
export function usableAmmunition(designs: readonly TrainingDesign[], counts: ShipCounts): number[] {
  return [...new Set(designs.filter((design) => (counts[design.designId] ?? 0) > 0).flatMap((design) => design.ammunitionIds))].sort((left, right) => left - right);
}

/**
 * How much the drones of the hold weigh and how much the holds of the chosen ships take, in tonnes.
 *
 * @param designs The designs of the player.
 * @param counts The ships by design.
 * @param drones The drone types of the catalog.
 * @param held The drones in the hold, by drone.
 */
export function droneLoad(
  designs: readonly TrainingDesign[],
  counts: ShipCounts,
  drones: readonly TrainingPart[],
  held: Readonly<Record<number, number>>,
): { mass: number; capacity: number } {
  const weight = new Map(drones.map((part) => [part.partTypeId, part.weight]));
  const mass = Object.entries(held).reduce((sum, [id, quantity]) => sum + quantity * (weight.get(Number(id)) ?? 0), 0);
  const capacity = designs.reduce((sum, design) => sum + design.holdCapacity * (counts[design.designId] ?? 0), 0);

  return { mass, capacity };
}

/**
 * Tells what is wrong with the form. The server checks the same again; this only saves the player a round trip.
 *
 * @param draft The form.
 * @param overview What the screen reads.
 */
export function faultsOf(draft: TrainingDraft, overview: TrainingOverview): TrainingFault[] {
  const faults: TrainingFault[] = [];
  const own = totalOf(draft.player);
  const enemy = draft.mirror ? own : totalOf(draft.enemy);
  const load = droneLoad(overview.designs, draft.player, overview.drones, draft.drones);

  if (own === 0) {
    faults.push('no_ships');
  } else if (own > overview.shipMax) {
    faults.push('ship_limit');
  }

  if (!draft.mirror) {
    if (enemy === 0) {
      faults.push('enemy_no_ships');
    } else if (enemy > overview.shipMax) {
      faults.push('enemy_ship_limit');
    }
  }

  if (load.mass > load.capacity) {
    faults.push('hold_heavy');
  }

  return faults;
}

const linesOf = (counts: ShipCounts): TrainingShipLine[] =>
  Object.entries(counts)
    .filter(([, count]) => count > 0)
    .map(([designId, count]) => ({ designId: Number(designId), count }))
    .sort((left, right) => left.designId - right.designId);

/**
 * Writes the form as the setup the server reads: only what is still valid goes in (a round no chosen weapon takes is left out).
 *
 * @param draft The form.
 * @param overview What the screen reads.
 */
export function setupOf(draft: TrainingDraft, overview: TrainingOverview): TrainingSetup {
  const usable = new Set(usableAmmunition(overview.designs, draft.player));
  const hold: TrainingHoldLine[] = [
    ...Object.entries(draft.ammo)
      .filter(([id, quantity]) => quantity > 0 && usable.has(Number(id)))
      .map(([id, quantity]) => ({ kind: holdKinds.ammo, partTypeId: Number(id), quantity })),
    ...Object.entries(draft.drones)
      .filter(([, quantity]) => quantity > 0)
      .map(([id, quantity]) => ({ kind: holdKinds.drone, partTypeId: Number(id), quantity })),
  ].sort((left, right) => left.partTypeId - right.partTypeId);
  const squadrons: TrainingSquadronSetup[] | null =
    draft.squadrons === null
      ? null
      : draft.squadrons
          .filter((squadron) => totalOf(squadron.ships) > 0)
          .map((squadron) => ({
            name: squadron.name.trim() === '' ? null : squadron.name.trim(),
            behaviorCode: squadron.behaviorCode,
            targetRuleCode: squadron.targetRuleCode,
            deployX: squadron.deployX,
            deployY: squadron.deployY,
            ships: linesOf(squadron.ships),
            holdShares: null,
          }));

  return {
    player: { ships: linesOf(draft.player), hold: hold.length === 0 ? null : hold, squadrons: squadrons === null || squadrons.length === 0 ? null : squadrons },
    enemy: { ships: draft.mirror ? null : linesOf(draft.enemy), mirror: draft.mirror, seed: draft.seed },
  };
}

/**
 * Keeps only the ships of the designs the player still has.
 *
 * @param counts The ships by design.
 * @param designs The designs of the player.
 */
export function onlyKnown(counts: ShipCounts, designs: readonly TrainingDesign[]): ShipCounts {
  const known = new Set(designs.map((design) => design.designId));

  return Object.fromEntries(Object.entries(counts).filter(([designId]) => known.has(Number(designId))));
}

/**
 * Makes a draft from the last session of the player, dropping what is not valid any more: the ships of a design that is gone and the
 * squadrons that no longer hold the ships of the side exactly once.
 *
 * @param setup The setup of the session.
 * @param seed The seed of the session.
 * @param designs The designs the player has now.
 */
export function restoredDraft(setup: TrainingSetup, seed: number, designs: readonly TrainingDesign[]): TrainingDraft {
  const draft = draftOfSetup(setup, seed);
  const player = onlyKnown(draft.player, designs);

  return {
    ...draft,
    player,
    enemy: onlyKnown(draft.enemy, designs),
    squadrons: draft.squadrons === null ? null : fitSquadrons(draft.squadrons.map((squadron) => ({ ...squadron, ships: onlyKnown(squadron.ships, designs) })), player),
  };
}

/**
 * A new random seed of the enemy.
 */
export function newSeed(): number {
  return Math.floor(Math.random() * trainingConfig.seedMax);
}
