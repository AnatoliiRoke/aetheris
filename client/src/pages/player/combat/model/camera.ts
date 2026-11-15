import { combatConfig } from '../../../../config/combat';

/**
 * The view of the field: the world point at the centre of the screen and the zoom, in screen pixels per world unit.
 */
export interface Camera {
  x: number;
  y: number;
  zoom: number;
}

/**
 * A point of the screen or of the world.
 */
export interface Point {
  x: number;
  y: number;
}

/**
 * The size of the screen, in css pixels.
 */
export interface Viewport {
  width: number;
  height: number;
}

/**
 * The size of the field of the battle, in world units.
 */
export interface FieldSize {
  width: number;
  height: number;
}

/**
 * The zoom that shows the whole field in the viewport.
 *
 * @param field The field.
 * @param viewport The screen.
 */
export function fitZoom(field: FieldSize, viewport: Viewport): number {
  if (field.width <= 0 || field.height <= 0 || viewport.width <= 0 || viewport.height <= 0) {
    return 1;
  }

  return Math.min(viewport.width / field.width, viewport.height / field.height);
}

/**
 * The camera that shows the whole field.
 *
 * @param field The field.
 * @param viewport The screen.
 */
export function fitCamera(field: FieldSize, viewport: Viewport): Camera {
  return { x: field.width / 2, y: field.height / 2, zoom: fitZoom(field, viewport) };
}

/**
 * The place of a world point on the screen.
 *
 * @param camera The view.
 * @param viewport The screen.
 * @param world The world point.
 */
export function worldToScreen(camera: Camera, viewport: Viewport, world: Point): Point {
  return { x: ((world.x - camera.x) * camera.zoom) + (viewport.width / 2), y: ((world.y - camera.y) * camera.zoom) + (viewport.height / 2) };
}

/**
 * The world point under a place of the screen.
 *
 * @param camera The view.
 * @param viewport The screen.
 * @param screen The place of the screen.
 */
export function screenToWorld(camera: Camera, viewport: Viewport, screen: Point): Point {
  return { x: ((screen.x - (viewport.width / 2)) / camera.zoom) + camera.x, y: ((screen.y - (viewport.height / 2)) / camera.zoom) + camera.y };
}

/**
 * Keeps the zoom between the whole field and the greatest zoom, and the centre inside the field with the margin.
 *
 * @param camera The wanted view.
 * @param field The field.
 * @param viewport The screen.
 */
export function clampCamera(camera: Camera, field: FieldSize, viewport: Viewport): Camera {
  const fit = fitZoom(field, viewport);
  const zoom = Math.min(Math.max(camera.zoom, fit), fit * combatConfig.zoomMaxFactor);
  const marginX = field.width * combatConfig.cameraMargin;
  const marginY = field.height * combatConfig.cameraMargin;

  return {
    zoom,
    x: Math.min(Math.max(camera.x, -marginX), field.width + marginX),
    y: Math.min(Math.max(camera.y, -marginY), field.height + marginY),
  };
}

/**
 * Zooms by a factor around a place of the screen, so the world point under it stays under it.
 *
 * @param camera The view.
 * @param field The field.
 * @param viewport The screen.
 * @param around The place of the screen that stays.
 * @param factor The multiple of the zoom.
 */
export function zoomAt(camera: Camera, field: FieldSize, viewport: Viewport, around: Point, factor: number): Camera {
  const anchor = screenToWorld(camera, viewport, around);
  const zoomed = clampCamera({ ...camera, zoom: camera.zoom * factor }, field, viewport);
  const moved = screenToWorld({ ...zoomed, x: 0, y: 0 }, viewport, around);

  return clampCamera({ ...zoomed, x: anchor.x - moved.x, y: anchor.y - moved.y }, field, viewport);
}

/**
 * Moves the view by a distance of the screen.
 *
 * @param camera The view.
 * @param field The field.
 * @param viewport The screen.
 * @param dx The distance along the first axis, in screen pixels.
 * @param dy The distance along the second axis, in screen pixels.
 */
export function panBy(camera: Camera, field: FieldSize, viewport: Viewport, dx: number, dy: number): Camera {
  return clampCamera({ ...camera, x: camera.x - (dx / camera.zoom), y: camera.y - (dy / camera.zoom) }, field, viewport);
}

/**
 * Whether the view is close enough for the ships of a squadron to be drawn one by one.
 *
 * @param camera The view.
 * @param field The field.
 * @param viewport The screen.
 */
export function showsShips(camera: Camera, field: FieldSize, viewport: Viewport): boolean {
  return camera.zoom >= fitZoom(field, viewport) * combatConfig.shipsFromZoomFactor;
}
