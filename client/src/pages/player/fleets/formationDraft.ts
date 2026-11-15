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

/**
 * Moves a squadron to a place of the deployment zone.
 *
 * @param squadrons The squadrons.
 * @param key The squadron.
 * @param deployX The share along the edge, from zero to one.
 * @param deployY The share in depth, from zero to one; zero is the own edge.
 * @returns The squadrons after the move.
 */
export function placeSquadron(squadrons: readonly DraftSquadron[], key: number, deployX: number, deployY: number): DraftSquadron[] {
  const clamp = (share: number) => Math.min(1, Math.max(0, share));

  return squadrons.map((squadron) => (squadron.key === key ? { ...squadron, deployX: clamp(deployX), deployY: clamp(deployY) } : squadron));
}

/**
 * Splits a squadron: the second half of its ships goes to a new squadron that has the same behavior and rule.
 *
 * @param squadrons The squadrons.
 * @param key The squadron to split.
 * @param name The name of the new squadron.
 * @returns The squadrons after the split; the same ones when the squadron has fewer than two ships.
 */
export function splitSquadron(squadrons: readonly DraftSquadron[], key: number, name: string): DraftSquadron[] {
  const source = squadrons.find((squadron) => squadron.key === key);

  if (source === undefined || source.shipIds.length < 2) {
    return [...squadrons];
  }

  const keep = Math.ceil(source.shipIds.length / 2);
  const created: DraftSquadron = {
    ...newSquadron(squadrons, name, source.behaviorCode, source.targetRuleCode),
    deployX: source.deployX,
    deployY: source.deployY,
    shipIds: source.shipIds.slice(keep),
  };

  return [...squadrons.map((squadron) => (squadron.key === key ? { ...squadron, shipIds: source.shipIds.slice(0, keep) } : squadron)), created];
}

/**
 * Merges a squadron into another: its ships and its shares of the hold go over, and the squadron is gone.
 *
 * @param squadrons The squadrons.
 * @param key The squadron that goes away.
 * @param intoKey The squadron that takes its ships.
 * @returns The squadrons after the merge.
 */
export function mergeSquadron(squadrons: readonly DraftSquadron[], key: number, intoKey: number): DraftSquadron[] {
  const source = squadrons.find((squadron) => squadron.key === key);

  if (source === undefined || key === intoKey || !squadrons.some((squadron) => squadron.key === intoKey)) {
    return [...squadrons];
  }

  return squadrons
    .filter((squadron) => squadron.key !== key)
    .map((squadron) => {
      if (squadron.key !== intoKey) {
        return squadron;
      }

      const shares = [...squadron.holdShares];

      for (const share of source.holdShares) {
        const index = shares.findIndex((entry) => entry.kind === share.kind && entry.partTypeId === share.partTypeId);

        if (index >= 0) {
          shares[index] = { ...shares[index], share: shares[index].share + share.share };
        } else {
          shares.push({ ...share });
        }
      }

      return { ...squadron, shipIds: [...squadron.shipIds, ...source.shipIds].sort((first, second) => first - second), holdShares: shares };
    });
}
