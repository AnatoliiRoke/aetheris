import type { BattleSquadron, BattleView, RoutePoint, SquadronOrder } from '../../../../api/combatApi';
import { battlePhases, droneCommands } from '../../../../api/combatApi';

/**
 * The orders the player has changed and the server has not heard yet, by squadron.
 */
export type Drafts = Readonly<Record<number, SquadronOrder>>;

/**
 * The orders a squadron has now: the ones the server holds for the cycle, or the squadron as it stands when it has none.
 * The place in the deployment belongs to the deployment alone, so another phase never carries it.
 *
 * @param squadron The squadron.
 * @param phase The phase of the battle.
 */
export function serverOrderOf(squadron: BattleSquadron, phase: string): SquadronOrder {
  const kept = squadron.order;
  const deploying = phase === battlePhases.deploy;

  return {
    squadronId: squadron.id,
    route: kept?.route ?? [],
    behaviorCode: kept?.behaviorCode ?? squadron.behaviorCode,
    targetRuleCode: kept?.targetRuleCode ?? squadron.targetRuleCode,
    focusShipId: kept?.focusShipId ?? null,
    droneCommand: kept?.droneCommand ?? null,
    retreat: kept?.retreat ?? false,
    deployX: deploying ? kept?.deployX ?? squadron.deployX : null,
    deployY: deploying ? kept?.deployY ?? squadron.deployY : null,
  };
}

/**
 * The orders to show for a squadron: the draft when the player changed something, else what the server holds.
 *
 * @param squadron The squadron.
 * @param drafts The drafts.
 * @param phase The phase of the battle.
 */
export function orderOf(squadron: BattleSquadron, drafts: Drafts, phase: string): SquadronOrder {
  return drafts[squadron.id] ?? serverOrderOf(squadron, phase);
}

/**
 * Writes a change of one squadron into the drafts.
 *
 * @param drafts The drafts.
 * @param squadron The squadron.
 * @param phase The phase of the battle.
 * @param update Turns the orders the squadron has now into the new ones.
 */
export function updateOrder(drafts: Drafts, squadron: BattleSquadron, phase: string, update: (order: SquadronOrder) => SquadronOrder): Drafts {
  return { ...drafts, [squadron.id]: update(orderOf(squadron, drafts, phase)) };
}

/**
 * Adds a point at the end of the route.
 */
export function withPoint(order: SquadronOrder, point: RoutePoint): SquadronOrder {
  return { ...order, route: [...(order.route ?? []), { x: point.x, y: point.y }], retreat: false };
}

/**
 * Moves a point of the route.
 */
export function withMovedPoint(order: SquadronOrder, index: number, point: RoutePoint): SquadronOrder {
  const route = order.route ?? [];

  return index < 0 || index >= route.length ? order : { ...order, route: route.map((entry, i) => (i === index ? { x: point.x, y: point.y } : entry)) };
}

/**
 * Takes a point out of the route.
 */
export function withoutPoint(order: SquadronOrder, index: number): SquadronOrder {
  return { ...order, route: (order.route ?? []).filter((_, i) => i !== index) };
}

/**
 * Empties the route.
 */
export function withoutRoute(order: SquadronOrder): SquadronOrder {
  return { ...order, route: [] };
}

/**
 * Names the behavior of the squadron.
 */
export function withBehavior(order: SquadronOrder, behaviorCode: string): SquadronOrder {
  return { ...order, behaviorCode };
}

/**
 * Names the rule of the targets of the squadron.
 */
export function withTargetRule(order: SquadronOrder, targetRuleCode: string): SquadronOrder {
  return { ...order, targetRuleCode };
}

/**
 * Names the ship the squadron fires at first, or takes the choice back with `null`.
 */
export function withFocus(order: SquadronOrder, focusShipId: number | null): SquadronOrder {
  return { ...order, focusShipId };
}

/**
 * Gives a command to the drones; the same command again takes it back.
 */
export function withDroneCommand(order: SquadronOrder, command: string): SquadronOrder {
  return { ...order, droneCommand: order.droneCommand === command ? null : command };
}

/**
 * Orders the squadron to retreat, or takes the order back. A retreating squadron keeps no route: it makes for the edge.
 */
export function withRetreat(order: SquadronOrder, retreat: boolean): SquadronOrder {
  return { ...order, retreat, route: retreat ? [] : order.route };
}

/**
 * Puts the squadron at a place of the deployment zone, as two shares of it.
 */
export function withPlace(order: SquadronOrder, deployX: number, deployY: number): SquadronOrder {
  return { ...order, deployX, deployY };
}

function sameRoute(first: readonly RoutePoint[] | null, second: readonly RoutePoint[] | null): boolean {
  const left = first ?? [];
  const right = second ?? [];

  return left.length === right.length && left.every((point, i) => point.x === right[i].x && point.y === right[i].y);
}

/**
 * Whether two orders say the same.
 */
export function sameOrder(first: SquadronOrder, second: SquadronOrder): boolean {
  return (
    first.squadronId === second.squadronId &&
    sameRoute(first.route, second.route) &&
    first.behaviorCode === second.behaviorCode &&
    first.targetRuleCode === second.targetRuleCode &&
    first.focusShipId === second.focusShipId &&
    first.droneCommand === second.droneCommand &&
    first.retreat === second.retreat &&
    first.deployX === second.deployX &&
    first.deployY === second.deployY
  );
}

/**
 * A draft written in the deployment keeps no place once the deployment is over: the server refuses a place in any other phase.
 *
 * @param order The draft.
 * @param phase The phase of the battle now.
 */
function forPhase(order: SquadronOrder, phase: string): SquadronOrder {
  return phase === battlePhases.deploy || (order.deployX === null && order.deployY === null) ? order : { ...order, deployX: null, deployY: null };
}

/**
 * The orders to send: the drafts that say something other than the server holds, for squadrons that are still in the battle.
 *
 * @param drafts The drafts.
 * @param view The battle as the server holds it.
 */
export function pendingOrders(drafts: Drafts, view: BattleView): SquadronOrder[] {
  return view.mySquadrons.flatMap((squadron) => {
    const draft = drafts[squadron.id] === undefined ? undefined : forPhase(drafts[squadron.id], view.phase);

    return draft !== undefined && !sameOrder(draft, serverOrderOf(squadron, view.phase)) ? [draft] : [];
  });
}

/**
 * Drops the drafts the server now holds as they are, and the drafts of squadrons that are gone (after a merge).
 *
 * @param drafts The drafts.
 * @param view The battle as the server holds it.
 */
export function settleDrafts(drafts: Drafts, view: BattleView): Drafts {
  const kept: Record<number, SquadronOrder> = {};

  for (const squadron of view.mySquadrons) {
    const draft = drafts[squadron.id] === undefined ? undefined : forPhase(drafts[squadron.id], view.phase);

    if (draft !== undefined && !sameOrder(draft, serverOrderOf(squadron, view.phase))) {
      kept[squadron.id] = draft;
    }
  }

  return kept;
}

/**
 * Whether the drones of a squadron have a command that waits.
 */
export function launches(order: SquadronOrder): boolean {
  return order.droneCommand === droneCommands.launch;
}
