import type { BattleHoldShare, BattleSquadron } from '../../../api/fleetApi';

/**
 * A squadron the player edits: the squadron of the server with a key that stays the same while the
 * player renames, moves ships and adds squadrons, so a field is never taken for another one.
 */
export interface DraftSquadron extends Omit<BattleSquadron, 'id'> {
  key: number;
}

/** The shares that count as the whole stock, with the room a float needs. */
const wholeStock = 1.000001;

/**
 * Makes the squadrons of a formation editable.
 *
 * @param squadrons The squadrons the server sent.
 * @returns The squadrons with their keys; the key of a squadron is its identifier.
 */
export function copyOfSquadrons(squadrons: readonly BattleSquadron[]): DraftSquadron[] {
  return squadrons.map(({ id, ...squadron }) => ({
    ...squadron,
    key: id,
    shipIds: [...squadron.shipIds],
    holdShares: squadron.holdShares.map((share) => ({ ...share })),
  }));
}

/**
 * Moves a ship to another squadron of the formation.
 *
 * @param squadrons The squadrons.
 * @param shipId The ship.
 * @param targetKey The key of the squadron the ship goes to.
 * @returns The squadrons after the move.
 */
export function moveShip(squadrons: readonly DraftSquadron[], shipId: number, targetKey: number): DraftSquadron[] {
  return squadrons.map((squadron) => {
    const without = squadron.shipIds.filter((id) => id !== shipId);

    return squadron.key === targetKey ? { ...squadron, shipIds: [...without, shipId].sort((first, second) => first - second) } : { ...squadron, shipIds: without };
  });
}

/**
 * Adds an empty squadron.
 *
 * @param squadrons The squadrons the formation has.
 * @param name The name of the new squadron.
 * @param behaviorCode The behavior it gets.
 * @param targetRuleCode The rule of the targets it gets.
 * @returns The new squadron; its key is below every key in use, so it never meets one of the server.
 */
export function newSquadron(squadrons: readonly DraftSquadron[], name: string, behaviorCode: string, targetRuleCode: string): DraftSquadron {
  return {
    key: Math.min(0, ...squadrons.map((squadron) => squadron.key)) - 1,
    name,
    behaviorCode,
    targetRuleCode,
    deployX: 0.5,
    deployY: 0.5,
    shipIds: [],
    holdShares: [],
  };
}

/**
 * Removes a squadron.
 *
 * @param squadrons The squadrons.
 * @param key The key of the squadron to remove.
 * @returns The squadrons without it.
 */
export function removeSquadron(squadrons: readonly DraftSquadron[], key: number): DraftSquadron[] {
  return squadrons.filter((squadron) => squadron.key !== key);
}

/**
 * Sets the share of a stock a squadron gets; a share of zero is not kept.
 *
 * @param squadrons The squadrons.
 * @param key The squadron.
 * @param kind The kind of the stock.
 * @param partTypeId The part.
 * @param share The share, from zero to one.
 * @returns The squadrons after the change.
 */
export function setHoldShare(squadrons: readonly DraftSquadron[], key: number, kind: string, partTypeId: number, share: number): DraftSquadron[] {
  return squadrons.map((squadron) => {
    if (squadron.key !== key) {
      return squadron;
    }

    const others = squadron.holdShares.filter((entry) => !(entry.kind === kind && entry.partTypeId === partTypeId));
    const written: BattleHoldShare[] = share > 0 ? [...others, { kind, partTypeId, share }] : others;

    return { ...squadron, holdShares: written };
  });
}

/**
 * Tells whether the shares of one stock add up to more than the whole.
 *
 * @param squadrons The squadrons.
 * @returns `true` when a stock is spent more than once.
 */
export function holdShareOver(squadrons: readonly DraftSquadron[]): boolean {
  const totals = new Map<string, number>();

  for (const squadron of squadrons) {
    for (const share of squadron.holdShares) {
      const key = `${share.kind}:${share.partTypeId}`;

      totals.set(key, (totals.get(key) ?? 0) + share.share);
    }
  }

  return [...totals.values()].some((total) => total > wholeStock);
}
