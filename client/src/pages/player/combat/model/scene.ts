import type { BattleSegment, BattleView } from '../../../../api/combatApi';
import { battlePhases } from '../../../../api/combatApi';
import type { Drafts } from './draft';
import { orderOf } from './draft';
import { ghostsOf, type LastKnownEnemy } from './lastKnown';
import { buildPositions, type Placements } from './squadrons';
import { buildDestroyedMarks, buildEnemyTracks, buildMyTracks, buildRoutes } from './tracks';
import type { SceneLayers, SceneModel } from '../scene/types';

/**
 * What decides how a battle is drawn.
 */
export interface SceneInput {
  view: BattleView;
  /** The segment whose tracks are shown, or `null`. */
  segment: BattleSegment | null;
  /** Whether a past cycle is shown, with the ships where they stood at its end. */
  historical: boolean;
  /** Whether the player may give orders. */
  canOrder: boolean;
  drafts: Drafts;
  lastKnown: ReadonlyMap<number, LastKnownEnemy>;
  selectedId: number | null;
  layers: SceneLayers;
}

/**
 * The shares of the zone the player has dragged squadrons to and the server has not heard of yet.
 */
export function placementsOf(view: BattleView, drafts: Drafts): Placements {
  const placed: Record<number, { deployX: number; deployY: number }> = {};

  for (const squadron of view.mySquadrons) {
    const draft = drafts[squadron.id];

    if (draft !== undefined && draft.deployX !== null && draft.deployY !== null) {
      placed[squadron.id] = { deployX: draft.deployX, deployY: draft.deployY };
    }
  }

  return placed;
}

/**
 * Turns the state of the screen into the picture the scene draws.
 *
 * @param input The state of the screen.
 */
export function buildSceneModel(input: SceneInput): SceneModel {
  const { view, segment, historical, canOrder, drafts, lastKnown, selectedId, layers } = input;
  const squadrons = buildPositions(view, historical ? segment?.positionsAfter : undefined, placementsOf(view, drafts));
  const places = new Map(squadrons.map((squadron) => [squadron.id, { x: squadron.x, y: squadron.y }]));
  const orders = new Map(view.mySquadrons.map((squadron) => [squadron.id, orderOf(squadron, drafts, view.phase)]));
  const selected = view.mySquadrons.find((squadron) => squadron.id === selectedId);
  const deploying = view.phase === battlePhases.deploy && !historical;

  return {
    field: view.field,
    zone: deploying ? view.myZone : null,
    deploying,
    canOrder,
    squadrons,
    enemies: historical ? [] : view.visibleEnemies,
    ghosts: historical ? [] : ghostsOf(lastKnown, view),
    routes: historical || deploying ? [] : buildRoutes(places, orders),
    myTracks: buildMyTracks(segment),
    enemyTracks: buildEnemyTracks(segment),
    destroyed: buildDestroyedMarks(segment),
    selectedId: selected?.id ?? null,
    focusShipId: selected === undefined ? null : orders.get(selected.id)?.focusShipId ?? null,
    layers,
  };
}
