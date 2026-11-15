import type { BattleField } from '../../../../api/combatApi';
import { combatConfig } from '../../../../config/combat';
import type { SceneModel } from '../scene/types';
import type { SquadronMarker } from './squadrons';

const field: BattleField = { width: 20000, height: 12000, objects: [{ kind: 'planet', x: 10000, y: 6000, radius: 800 }] };
const squadronSize = 20;
const spacing = 120;
/**
 * A scene of the size the screen must carry, for measuring the frame rate (`/combat?perf=1`, task 00069): the number of the ships
 * the config names, in squadrons laid out on a grid, with no server behind it.
 */
export function syntheticModel(ships: number = combatConfig.perfShips): SceneModel {
  const squadrons: SquadronMarker[] = [];

  for (let first = 0; first < ships; first += squadronSize) {
    const id = squadrons.length + 1;
    const column = id % squadronSize;
    const row = Math.floor(id / squadronSize);
    const count = Math.min(squadronSize, ships - first);
    const x = 2000 + (column * spacing * 4);
    const y = 1500 + (row * spacing * 4);

    squadrons.push({
      id,
      name: `S${id}`,
      fleetId: 1,
      x,
      y,
      hullGroupId: id,
      radarRange: 1500,
      weaponRange: 600,
      stats: { shield: 0.7, armor: 0.8, hull: 0.9, rounds: 100, drones: 0, hasCarrier: false, alive: count },
      ships: Array.from({ length: count }, (_, index) => ({ id: first + index + 1, x: x + ((index % 5) * spacing), y: y + (Math.floor(index / 5) * spacing), destroyed: false, left: false })),
    });
  }

  return {
    field,
    zone: null,
    deploying: false,
    canOrder: false,
    squadrons,
    enemies: [],
    ghosts: [],
    routes: [],
    myTracks: [],
    enemyTracks: [],
    destroyed: [],
    selectedId: null,
    focusShipId: null,
    layers: { routes: true, myTracks: true, enemyTracks: true, ranges: true, fog: true, lastKnown: true },
  };
}

