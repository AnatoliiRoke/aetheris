import type { BattleLogActor } from '../../../../api/combatApi';

/**
 * The words that name a ship or a squadron in a line of the log; the texts come from the screen, so the model stays free of the language.
 */
export interface ActorWords {
  /** The name of a thing of the game data by its key, or the fallback. */
  name: (key: string | null | undefined, fallback?: string) => string;
  /** «Squadron N» for a squadron of the player that has no name. */
  ownSquadron: (number: number) => string;
  /** «Enemy squadron N». */
  enemySquadron: (number: number) => string;
  /** «Enemy ship» with the class of its hull, or without it. */
  enemyShip: (className: string | null) => string;
  /** «Ship» when nothing is known about it, with the number of the ship. */
  unknownShip: (shipId: number) => string;
  /** «Squadron» when nothing is known about it. */
  unknownSquadron: () => string;
  /** Joins the ship and its squadron: «Project · Squadron». */
  join: (ship: string, squadron: string) => string;
}

/**
 * Names the squadron of an actor: the name the player gave or its number; the other side only has a number.
 *
 * @param actor The actor, or `null`.
 * @param words The words of the screen.
 */
export function squadronText(actor: BattleLogActor | null, words: ActorWords): string {
  if (actor === null) {
    return words.unknownSquadron();
  }

  if (!actor.own) {
    return words.enemySquadron(actor.squadronNumber);
  }

  const name = actor.squadronName?.trim() ?? '';

  return name === '' ? words.ownSquadron(actor.squadronNumber) : name;
}

/**
 * Names a ship in a line of the log: the project and the squadron for an own ship (the player reads «Leviathan · Squadron 2»), the class
 * and the squadron for an enemy one; a ship nothing is known about is named by its number.
 *
 * @param actor The actor, or `null`.
 * @param shipId The ship of the line.
 * @param words The words of the screen.
 */
export function shipText(actor: BattleLogActor | null, shipId: number, words: ActorWords): string {
  if (actor === null) {
    return words.unknownShip(Math.abs(shipId));
  }

  const className = actor.classNameKey === null ? null : words.name(actor.classNameKey);
  const ship = actor.own ? (actor.projectName ?? className ?? words.unknownShip(Math.abs(shipId))) : words.enemyShip(className);

  return words.join(ship, squadronText(actor, words));
}
