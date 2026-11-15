import type { BattleShip, BattleSquadron, BattleView } from '../../../../api/combatApi';
import { battlePhases } from '../../../../api/combatApi';
import type { Point } from './camera';
import { zonePoint } from './zone';

/**
 * A ship as the scene draws it.
 */
export interface ShipMarker {
  id: number;
  x: number;
  y: number;
  destroyed: boolean;
  left: boolean;
}

/**
 * How much a squadron has left, each as a share from zero to one of what its ships had.
 */
export interface SquadronStats {
  shield: number;
  armor: number;
  hull: number;
  /** The rounds the ships carry, all kinds together. */
  rounds: number;
  /** The drones in the holds of the ships. */
  drones: number;
  /** Whether a ship of the squadron carries drones. */
  hasCarrier: boolean;
  /** The ships that are still in the fight. */
  alive: number;
}

/**
 * A squadron as the scene and the panels show it.
 */
export interface SquadronMarker {
  id: number;
  name: string;
  fleetId: number;
  x: number;
  y: number;
  ships: ShipMarker[];
  stats: SquadronStats;
  /** The group of the hull of the first ship that is still in the fight; the scene draws a shape for it. */
  hullGroupId: number;
  /** The reach of the best radar of the squadron, in world units. */
  radarRange: number;
  /** The range of the longest weapon of the squadron, in world units. */
  weaponRange: number;
}

/**
 * The shares of the deployment zone a player has given to squadrons that the server has not heard of yet.
 */
export type Placements = Readonly<Record<number, { deployX: number; deployY: number }>>;

function sum(values: Iterable<number>): number {
  let total = 0;

  for (const value of values) {
    total += value;
  }

  return total;
}

function share(part: number, whole: number): number {
  return whole > 0 ? Math.min(Math.max(part / whole, 0), 1) : 0;
}

/**
 * Counts what the ships of a squadron have left.
 *
 * @param ships The ships of the squadron.
 */
export function statsOf(ships: readonly BattleShip[]): SquadronStats {
  const alive = ships.filter((ship) => !ship.destroyed && !ship.left);

  return {
    shield: share(sum(alive.map((ship) => ship.shield)), sum(alive.map((ship) => ship.shieldMax))),
    armor: share(sum(alive.map((ship) => ship.armor)), sum(alive.map((ship) => ship.armorMax))),
    hull: share(sum(alive.map((ship) => ship.hull)), sum(alive.map((ship) => ship.hullMax))),
    rounds: sum(alive.flatMap((ship) => Object.values(ship.ammo))),
    drones: sum(alive.flatMap((ship) => Object.values(ship.drones))),
    hasCarrier: alive.some((ship) => ship.isCarrier),
    alive: alive.length,
  };
}

function centre(ships: readonly ShipMarker[]): Point {
  const fighting = ships.filter((ship) => !ship.destroyed && !ship.left);
  const counted = fighting.length > 0 ? fighting : ships;

  if (counted.length === 0) {
    return { x: 0, y: 0 };
  }

  return { x: sum(counted.map((ship) => ship.x)) / counted.length, y: sum(counted.map((ship) => ship.y)) / counted.length };
}

/**
 * Puts the squadrons of the player on the field.
 *
 * In the deployment the ships are not placed yet: a squadron stands where its shares of the zone say, as the server
 * will put it when the deployment ends. In every other phase it stands at the centre of its ships that are still in the
 * fight. A segment may give other places for the ships, to show a past cycle.
 *
 * @param view The battle.
 * @param shipsOverride The ships of a past cycle, replacing the ships of the view by identifier.
 * @param placements The places the player has given in the deployment and that are not sent yet.
 */
export function buildPositions(view: BattleView, shipsOverride?: readonly BattleShip[], placements: Placements = {}): SquadronMarker[] {
  const replaced = new Map((shipsOverride ?? []).map((ship) => [ship.id, ship]));
  const deploying = view.phase === battlePhases.deploy && shipsOverride === undefined;

  return view.mySquadrons.map((squadron: BattleSquadron) => {
    const ships = squadron.ships.map((ship) => replaced.get(ship.id) ?? ship);
    const markers: ShipMarker[] = ships.map((ship) => ({ id: ship.id, x: ship.x, y: ship.y, destroyed: ship.destroyed, left: ship.left }));
    const placed = placements[squadron.id];
    const place = deploying ? zonePoint(view.myZone, placed?.deployX ?? squadron.deployX, placed?.deployY ?? squadron.deployY) : centre(markers);

    return {
      id: squadron.id,
      name: squadron.name,
      fleetId: squadron.fleetId,
      x: place.x,
      y: place.y,
      ships: markers,
      stats: statsOf(ships),
      hullGroupId: (ships.find((ship) => !ship.destroyed && !ship.left) ?? ships[0])?.hullGroupId ?? 0,
      radarRange: Math.max(0, ...ships.filter((ship) => !ship.destroyed && !ship.left).map((ship) => ship.radarRange)),
      weaponRange: Math.max(0, ...ships.filter((ship) => !ship.destroyed && !ship.left).map((ship) => ship.weaponRange)),
    };
  });
}
