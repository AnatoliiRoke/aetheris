import { combatConfig } from '../../../../config/combat';
import { screenToWorld, type Camera, type FieldSize, type Viewport } from './camera';

/**
 * One line of the reference grid of the field, along one axis.
 */
export interface GridLine {
  /** Where the line is, in units of the field. */
  value: number;
  /** Whether the line is a main one: every few cells, drawn stronger and crossed with a mark. */
  major: boolean;
  /** Whether the line carries its number. */
  labelled: boolean;
}

/**
 * The lines of the reference grid that are on the screen now.
 */
export interface GridPlan {
  /** The cell of the grid, in units of the field. */
  step: number;
  /** The vertical lines, by their place along the field. */
  xs: GridLine[];
  /** The horizontal lines, by their place across the field. */
  ys: GridLine[];
}

/**
 * Chooses the cell of the grid for the zoom: the cell of the config, doubled while two lines would be nearer than the least gap on the
 * screen, so a far view is not a black web and a near one has finer lines.
 *
 * @param zoom Screen pixels per unit of the field.
 */
export function gridStepFor(zoom: number): number {
  let step = combatConfig.gridStep;

  if (zoom <= 0) {
    return step;
  }

  while (step * zoom < combatConfig.gridMinPixels) {
    step *= 2;
  }

  return step;
}

/**
 * The grid lines inside the field that the view shows: every line that is on the screen, the main ones every few cells and the numbers on
 * lines that are far enough from each other to be read.
 *
 * @param camera The view.
 * @param field The field.
 * @param viewport The screen.
 */
export function gridPlan(camera: Camera, field: FieldSize, viewport: Viewport): GridPlan {
  const step = gridStepFor(camera.zoom);
  const topLeft = screenToWorld(camera, viewport, { x: 0, y: 0 });
  const bottomRight = screenToWorld(camera, viewport, { x: viewport.width, y: viewport.height });
  const labelEvery = Math.max(1, Math.ceil(combatConfig.gridLabelMinPixels / (step * camera.zoom)));
  const lines = (from: number, to: number, size: number): GridLine[] => {
    const first = Math.max(0, Math.ceil(from / step));
    const last = Math.min(Math.floor(size / step), Math.floor(to / step));
    const result: GridLine[] = [];

    for (let index = first; index <= last; index += 1) {
      result.push({ value: index * step, major: index % combatConfig.gridMajorEvery === 0, labelled: index % labelEvery === 0 });
    }

    return result;
  };

  return { step, xs: lines(topLeft.x, bottomRight.x, field.width), ys: lines(topLeft.y, bottomRight.y, field.height) };
}
