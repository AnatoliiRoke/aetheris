import type { BattleField, BattleZone, VisibleEnemy } from '../../../../api/combatApi';
import type { Point } from '../model/camera';
import type { LastKnownEnemy } from '../model/lastKnown';
import type { SquadronMarker } from '../model/squadrons';
import type { DestroyedMark, Polyline } from '../model/tracks';

/**
 * Which layers of the field are shown.
 */
export interface SceneLayers {
  /** The routes the player has given. */
  routes: boolean;
  /** The movement of the own squadrons in the cycle that is shown. */
  myTracks: boolean;
  /** The movement of the enemy squadrons in the cycle that is shown. */
  enemyTracks: boolean;
  /** The circles of the radar and of the weapon of the chosen squadron. */
  ranges: boolean;
  /** The darkening of what no radar covers. */
  fog: boolean;
  /** The enemies seen before, where they were last seen. */
  lastKnown: boolean;
}

/**
 * Everything the scene needs to draw one frame; the page builds it and hands it over whole.
 */
export interface SceneModel {
  field: BattleField;
  /** The zone of the own side, or `null` when the battle is past the deployment. */
  zone: BattleZone | null;
  /** Whether the squadrons are put in the zone and not yet on the field. */
  deploying: boolean;
  /** Whether the player may give orders: the battle is in the deployment or the orders and is not only looked at. */
  canOrder: boolean;
  squadrons: SquadronMarker[];
  enemies: VisibleEnemy[];
  ghosts: LastKnownEnemy[];
  routes: Polyline[];
  myTracks: Polyline[];
  enemyTracks: Polyline[];
  destroyed: DestroyedMark[];
  selectedId: number | null;
  focusShipId: number | null;
  layers: SceneLayers;
}

/**
 * What the scene tells the page when the player acts on the field.
 */
export interface SceneCallbacks {
  /** A squadron was chosen, or the choice was dropped with `null`. */
  onSelect(squadronId: number | null): void;
  /** The player asked for a new point at the end of the route of the chosen squadron. */
  onAddPoint(squadronId: number, point: Point): void;
  /** A point of the route was dragged to a new place. */
  onMovePoint(squadronId: number, index: number, point: Point): void;
  /** A point of the route was removed. */
  onRemovePoint(squadronId: number, index: number): void;
  /** A visible enemy was chosen as the target of the chosen squadron. */
  onFocus(shipId: number): void;
  /** A squadron was dragged, or moved by a key, to a place of the field in the deployment. */
  onPlace(squadronId: number, point: Point): void;
}

/**
 * The words the scene writes on the field; the scene has no language of its own.
 */
export interface SceneLabels {
  /** The note under an enemy that is shown where it was last seen. */
  ghost(cycle: number): string;
  /** The name of the zone of the own side. */
  ownZone: string;
  /** The note on the ring of the radar of the chosen squadron, with its range in units of the field. */
  radar(range: number): string;
  /** The note on the ring of the weapon of the chosen squadron, with its range in units of the field. */
  weapon(range: number): string;
}
