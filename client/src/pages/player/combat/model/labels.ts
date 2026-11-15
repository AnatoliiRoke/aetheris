import type { BattleView } from '../../../../api/combatApi';

/**
 * The names the player sees for the squadrons of a battle. A squadron the player has not named has an empty name, so the
 * text of the language stands in for it, numbered along its fleet.
 *
 * @param view The battle.
 * @param fallback Writes the default name for a number.
 */
export function squadronLabels(view: BattleView, fallback: (number: number) => string): Map<number, string> {
  const counters = new Map<number, number>();
  const labels = new Map<number, string>();

  for (const squadron of view.mySquadrons) {
    const number = (counters.get(squadron.fleetId) ?? 0) + 1;

    counters.set(squadron.fleetId, number);
    labels.set(squadron.id, squadron.name.trim() === '' ? fallback(number) : squadron.name);
  }

  return labels;
}

/**
 * A share from zero to one as a whole number of per cent.
 *
 * @param share The share.
 */
export function percent(share: number): number {
  return Math.round(share * 100);
}
