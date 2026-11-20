import { describe, expect, it } from 'vitest';
import { combatConfig } from '../../../../config/combat';
import { fitCamera } from '../model/camera';
import { gridPlan, gridStepFor } from '../model/grid';

const field = { width: 20000, height: 12000 };
const screen = { width: 1000, height: 600 };

describe('the reference grid of the field (task 00074)', () => {
  it('keeps the cell of the config while the lines are far enough apart, and doubles it while they are not', () => {
    expect(gridStepFor(1)).toBe(combatConfig.gridStep);
    expect(gridStepFor(combatConfig.gridMinPixels / combatConfig.gridStep / 2)).toBe(combatConfig.gridStep * 2);
    expect(gridStepFor(0)).toBe(combatConfig.gridStep);
  });

  it('draws only lines that are inside the field and on the screen, and never a gap smaller than the least', () => {
    const plan = gridPlan(fitCamera(field, screen), field, screen);
    const zoom = fitCamera(field, screen).zoom;

    expect(plan.xs[0].value).toBe(0);
    expect(plan.xs[plan.xs.length - 1].value).toBeLessThanOrEqual(field.width);
    expect(plan.ys[plan.ys.length - 1].value).toBeLessThanOrEqual(field.height);
    expect(plan.step * zoom).toBeGreaterThanOrEqual(combatConfig.gridMinPixels);
  });

  it('marks a main line every few cells and labels the lines the numbers fit on', () => {
    const plan = gridPlan(fitCamera(field, screen), field, screen);

    expect(plan.xs.filter((line) => line.major).every((line) => (line.value / plan.step) % combatConfig.gridMajorEvery === 0)).toBe(true);
    expect(plan.xs.some((line) => line.labelled)).toBe(true);
    expect(plan.xs.filter((line) => line.labelled).length).toBeLessThan(plan.xs.length);
  });

  it('shows only the lines of the part of the field the view looks at', () => {
    const near = { x: 10000, y: 6000, zoom: 1 };
    const plan = gridPlan(near, field, screen);

    expect(plan.xs[0].value).toBeGreaterThanOrEqual(10000 - (screen.width / 2));
    expect(plan.xs[plan.xs.length - 1].value).toBeLessThanOrEqual(10000 + (screen.width / 2));
    expect(plan.xs.length).toBeLessThanOrEqual((screen.width / plan.step) + 1);
  });
});
