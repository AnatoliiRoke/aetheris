import { describe, expect, it } from 'vitest';
import type { BattleLogActor } from '../../../../api/combatApi';
import { shipText, squadronText, type ActorWords } from '../model/logActor';

const words: ActorWords = {
  name: (key, fallback) => (key === 'class.frigate' ? 'Фрегат' : (fallback ?? key ?? '')),
  ownSquadron: (number) => `Ескадрилья ${number}`,
  enemySquadron: (number) => `ворожа ескадрилья ${number}`,
  enemyShip: (className) => (className === null ? 'Ворожий корабель' : `Ворожий корабель (${className})`),
  unknownShip: (shipId) => `корабель №${shipId}`,
  unknownSquadron: () => 'ескадрилья',
  join: (ship, squadron) => `${ship} · ${squadron}`,
};

const own = (overrides: Partial<BattleLogActor> = {}): BattleLogActor => ({ own: true, squadronId: 5, squadronNumber: 2, squadronName: null, projectName: 'Левіафан', classNameKey: 'class.frigate', ...overrides });

describe('the names in the log of a battle (task 00074)', () => {
  it('names an own ship by its project and its squadron, the squadron by its name or its number', () => {
    expect(shipText(own(), -12582960, words)).toBe('Левіафан · Ескадрилья 2');
    expect(shipText(own({ squadronName: 'Молот' }), 1, words)).toBe('Левіафан · Молот');
    expect(shipText(own({ squadronName: '  ' }), 1, words)).toBe('Левіафан · Ескадрилья 2');
  });

  it('names an own ship without a known project by the class of its hull', () => {
    expect(shipText(own({ projectName: null }), 1, words)).toBe('Фрегат · Ескадрилья 2');
  });

  it('names an enemy ship by its class and the number of its squadron, never by a project or a name', () => {
    const enemy = own({ own: false, projectName: 'Секрет', squadronName: 'Таємниця' });

    expect(shipText(enemy, 1, words)).toBe('Ворожий корабель (Фрегат) · ворожа ескадрилья 2');
    expect(squadronText(enemy, words)).toBe('ворожа ескадрилья 2');
  });

  it('names a ship nothing is known about by its number, without the sign a training ship has', () => {
    expect(shipText(null, -12582960, words)).toBe('корабель №12582960');
    expect(squadronText(null, words)).toBe('ескадрилья');
  });
});
