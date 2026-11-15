import { routes } from '../../../../router/context';

/**
 * The address of the screen of a battle.
 *
 * @param battleId The battle.
 * @param looking Whether the battle is only looked at.
 */
export function battleAddress(battleId: number, looking = false): string {
  return `${routes.combat}?battle=${battleId}${looking ? '&view=1' : ''}`;
}
