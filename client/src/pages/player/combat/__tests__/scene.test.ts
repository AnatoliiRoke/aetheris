import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { buildSceneModel } from '../model/scene';
import { updateOrder, withPoint } from '../model/draft';
import { CombatScene, chooseResolution } from '../scene/CombatScene';
import { FpsMeter } from '../scene/FpsMeter';
import { parseColour } from '../scene/palette';
import type { Palette } from '../scene/palette';
import type { SceneCallbacks, SceneLayers, SceneModel } from '../scene/types';
import { sampleSegment, sampleSquadron, sampleView } from './fixtures';

const calls = vi.hoisted(() => ({ init: [] as unknown[], render: 0, destroy: 0, tickerStop: 0, resize: [] as unknown[][], graphics: 0, texts: 0 }));

// PixiJS needs WebGL, which the tests do not have: a double that only records how it is driven.
vi.mock('pixi.js', () => {
  class Graphics {
    constructor() {
      calls.graphics += 1;
    }
  }

  for (const name of ['clear', 'circle', 'rect', 'poly', 'moveTo', 'lineTo', 'fill', 'stroke', 'cut']) {
    (Graphics.prototype as unknown as Record<string, unknown>)[name] = function chain(this: unknown) {
      return this;
    };
  }

  class Container {
    children: unknown[] = [];
    addChild(...items: unknown[]) {
      this.children.push(...items);
    }
  }

  class Text {
    text = '';
    x = 0;
    y = 0;
    alpha = 1;
    visible = true;
    constructor() {
      calls.texts += 1;
    }
  }

  class Application {
    canvas = document.createElement('canvas');
    stage = new Container();
    ticker = {
      stop: () => {
        calls.tickerStop += 1;
      },
    };
    renderer = {
      resize: (...args: unknown[]) => {
        calls.resize.push(args);
      },
    };
    async init(options: unknown) {
      calls.init.push(options);
    }
    render() {
      calls.render += 1;
    }
    destroy() {
      calls.destroy += 1;
    }
  }

  return { Application, Graphics, Container, Text };
});

const colour = parseColour('#ffffff');
const palette = Object.fromEntries(
  ['background', 'planet', 'border', 'borderStrong', 'own', 'ownBright', 'enemy', 'ally', 'neutral', 'shield', 'armor', 'hullGood', 'hullWarn', 'hullBad', 'text', 'textSoft', 'fog'].map((name) => [name, colour]),
) as unknown as Palette;
const layers: SceneLayers = { routes: true, myTracks: true, enemyTracks: true, ranges: true, fog: true, lastKnown: true };

function callbacks(): SceneCallbacks {
  return { onSelect: vi.fn(), onAddPoint: vi.fn(), onMovePoint: vi.fn(), onRemovePoint: vi.fn(), onFocus: vi.fn(), onPlace: vi.fn() };
}

function model(overrides: Partial<Parameters<typeof buildSceneModel>[0]> = {}): SceneModel {
  return buildSceneModel({ view: sampleView(), segment: sampleSegment(), historical: false, canOrder: true, drafts: {}, lastKnown: new Map(), selectedId: null, layers, ...overrides });
}

interface Frames {
  pending: ((now: number) => void)[];
  request: (callback: (now: number) => void) => number;
  cancel: (handle: number) => void;
  run: () => void;
  cancelled: number[];
}

function frames(): Frames {
  const state: Frames = {
    pending: [],
    cancelled: [],
    request: (callback) => state.pending.push(callback),
    cancel: (handle) => {
      state.cancelled.push(handle);
      state.pending.splice(handle - 1, 1);
    },
    run: () => {
      const next = state.pending.splice(0);

      next.forEach((callback) => callback(16));
    },
  };

  return state;
}

async function make(options: { callbacks?: SceneCallbacks; frame?: Frames; meter?: FpsMeter; mobile?: boolean } = {}) {
  const container = document.createElement('div');

  Object.defineProperty(container, 'clientWidth', { value: 1000 });
  Object.defineProperty(container, 'clientHeight', { value: 600 });
  document.body.appendChild(container);

  const frame = options.frame ?? frames();
  const given = options.callbacks ?? callbacks();
  const scene = await CombatScene.create(container, {
    callbacks: given,
    labels: { ghost: (cycle) => `seen ${cycle}`, ownZone: 'zone', radar: (range) => `radar ${range}`, weapon: (range) => `weapon ${range}` },
    palette,
    fontFamily: 'sans-serif',
    mobile: options.mobile ?? false,
    meter: options.meter,
    requestFrame: frame.request,
    cancelFrame: frame.cancel,
    pixelRatio: 3,
  });
  const canvas = container.querySelector('canvas') as HTMLCanvasElement;

  canvas.getBoundingClientRect = () => ({ left: 0, top: 0, right: 1000, bottom: 600, width: 1000, height: 600, x: 0, y: 0, toJSON: () => ({}) });

  return { scene, container, canvas, frame, given };
}

function pointer(canvas: HTMLElement, type: string, x: number, y: number, init: { shift?: boolean; id?: number } = {}) {
  const event = new MouseEvent(type, { clientX: x, clientY: y, shiftKey: init.shift ?? false, bubbles: true });

  Object.assign(event, { pointerId: init.id ?? 1 });
  canvas.dispatchEvent(event);
}

beforeEach(() => {
  calls.init.length = 0;
  calls.render = 0;
  calls.destroy = 0;
  calls.tickerStop = 0;
  calls.resize.length = 0;
});

afterEach(() => {
  document.body.innerHTML = '';
});

describe('the resolution', () => {
  it('follows the screen and is cut at the limit of the kind of the device', () => {
    expect(chooseResolution(3, false)).toBe(2);
    expect(chooseResolution(3, true)).toBe(1.5);
    expect(chooseResolution(1, true)).toBe(1);
    expect(chooseResolution(0, false)).toBe(1);
  });
});

describe('the colours', () => {
  it('reads hex and rgba tokens and shows a missing token as white', () => {
    expect(parseColour('#2EC4C4')).toEqual({ color: 0x2ec4c4, alpha: 1 });
    expect(parseColour('#fff')).toEqual({ color: 0xffffff, alpha: 1 });
    expect(parseColour('rgba(160, 190, 255, 0.16)')).toEqual({ color: 0xa0beff, alpha: 0.16 });
    expect(parseColour('')).toEqual({ color: 0xffffff, alpha: 1 });
  });
});

describe('the scene of the field', () => {
  it('is drawn only when asked: the ticker is stopped and many requests make one frame', async () => {
    const { scene, frame } = await make();

    expect(calls.init[0]).toMatchObject({ autoStart: false, antialias: true, resolution: 2, autoDensity: true });
    expect(calls.tickerStop).toBe(1);
    expect(frame.pending).toHaveLength(0);

    scene.setModel(model());
    scene.invalidate();
    scene.invalidate();
    scene.zoomBy(2);

    expect(frame.pending).toHaveLength(1);
    expect(calls.render).toBe(0);

    frame.run();
    expect(calls.render).toBe(1);
    expect(scene.renderCount).toBe(1);

    // Nothing asks again: no frame is drawn by itself.
    expect(frame.pending).toHaveLength(0);
    scene.invalidate();
    frame.run();
    expect(scene.renderCount).toBe(2);
  });

  it('turns the smoothing off on a phone and counts the frames for the meter', async () => {
    const meter = new FpsMeter();
    const { scene, frame } = await make({ mobile: true, meter });

    expect(calls.init[0]).toMatchObject({ antialias: false, resolution: 1.5 });
    scene.setModel(model());
    frame.run();
    scene.invalidate();
    frame.run();

    expect(meter.summary().frames).toBe(2);
  });

  it('takes down the pending frame, the listeners and the canvas', async () => {
    const { scene, frame, canvas, given } = await make();

    scene.setModel(model());
    scene.destroy();
    scene.destroy();

    expect(frame.cancelled).toHaveLength(1);
    expect(calls.destroy).toBe(1);

    pointer(canvas, 'pointerdown', 55, 50);
    pointer(canvas, 'pointerup', 55, 50);
    expect(given.onSelect).not.toHaveBeenCalled();
  });

  it('chooses a squadron by a click and drops the choice on the empty field', async () => {
    const { scene, canvas, given } = await make();

    scene.setModel(model());
    pointer(canvas, 'pointerdown', 55, 50);
    pointer(canvas, 'pointerup', 55, 50);
    expect(given.onSelect).toHaveBeenLastCalledWith(11);

    pointer(canvas, 'pointerdown', 800, 500);
    pointer(canvas, 'pointerup', 800, 500);
    expect(given.onSelect).toHaveBeenLastCalledWith(null);
  });

  it('adds a point to the route of the chosen squadron on a click on the field, only when it may give orders', async () => {
    const { scene, canvas, given } = await make();

    scene.setModel(model({ selectedId: 11 }));
    pointer(canvas, 'pointerdown', 500, 300);
    pointer(canvas, 'pointerup', 500, 300);
    expect(given.onAddPoint).toHaveBeenCalledWith(11, { x: 10000, y: 6000 });

    scene.setModel(model({ selectedId: 11, canOrder: false }));
    pointer(canvas, 'pointerdown', 600, 300);
    pointer(canvas, 'pointerup', 600, 300);
    expect(given.onAddPoint).toHaveBeenCalledTimes(1);
  });

  it('removes a point with Shift and drags a point of the route', async () => {
    const drafts = updateOrder({}, sampleSquadron(), 'orders', (order) => withPoint(order, { x: 10000, y: 6000 }));
    const { scene, canvas, given } = await make();

    scene.setModel(model({ selectedId: 11, drafts }));
    pointer(canvas, 'pointerdown', 500, 300, { shift: true });
    pointer(canvas, 'pointerup', 500, 300, { shift: true });
    expect(given.onRemovePoint).toHaveBeenCalledWith(11, 0);

    pointer(canvas, 'pointerdown', 500, 300);
    pointer(canvas, 'pointermove', 540, 320);
    pointer(canvas, 'pointerup', 540, 320);
    expect(given.onMovePoint).toHaveBeenCalledWith(11, 0, { x: 10800, y: 6400 });
  });

  it('names the focus on a click on a visible enemy', async () => {
    const { scene, canvas, given } = await make();

    scene.setModel(model({ selectedId: 11 }));
    pointer(canvas, 'pointerdown', 250, 200);
    pointer(canvas, 'pointerup', 250, 200);

    expect(given.onFocus).toHaveBeenCalledWith(90);
  });

  it('drags a squadron inside the zone in the deployment and does not pan the field', async () => {
    const { scene, canvas, given } = await make();

    scene.setModel(model({ view: sampleView({ phase: 'deploy' }) }));

    // The squadron stands at 500, 6000 in the deployment: on the screen at 25, 300.
    pointer(canvas, 'pointerdown', 25, 300);
    pointer(canvas, 'pointermove', 60, 300);
    pointer(canvas, 'pointerup', 60, 300);

    expect(given.onPlace).toHaveBeenCalledWith(11, { x: 1200, y: 6000 });
    expect(scene.view.x).toBe(10000);
  });

  it('pans with a drag on the empty field and zooms with the wheel, each as one frame', async () => {
    const { scene, canvas, frame } = await make();

    scene.setModel(model());
    frame.run();
    scene.zoomBy(4);
    frame.run();

    const before = scene.view;

    pointer(canvas, 'pointerdown', 500, 300);
    pointer(canvas, 'pointermove', 560, 300);
    pointer(canvas, 'pointerup', 560, 300);
    expect(scene.view.x).toBeLessThan(before.x);
    expect(frame.pending).toHaveLength(1);
    frame.run();

    const wheel = new WheelEvent('wheel', { clientX: 500, clientY: 300, deltaY: -100, cancelable: true });

    canvas.dispatchEvent(wheel);
    expect(wheel.defaultPrevented).toBe(true);
    expect(scene.view.zoom).toBeGreaterThan(before.zoom);
    expect(frame.pending).toHaveLength(1);
  });

  it('moves a squadron by the arrow keys in the deployment and the camera otherwise', async () => {
    const { scene, canvas, given } = await make();

    scene.setModel(model({ view: sampleView({ phase: 'deploy' }), selectedId: 11 }));
    canvas.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowRight' }));
    expect(given.onPlace).toHaveBeenCalledTimes(1);

    scene.setModel(model({ selectedId: 11 }));
    canvas.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
    expect(given.onSelect).toHaveBeenLastCalledWith(null);
  });
});
