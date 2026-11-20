import type { Application, Container, Graphics, Text } from 'pixi.js';
import { combatConfig } from '../../../../config/combat';
import {
  clampCamera,
  fitCamera,
  panBy,
  screenToWorld,
  showsShips,
  zoomAt,
  type Camera,
  type Point,
  type Viewport,
} from '../model/camera';
import { hitTest, type Hit, type HitCandidate } from '../model/hit';
import { zoneShares, zonePoint } from '../model/zone';
import { gridPlan } from '../model/grid';
import { drawBodies, drawEnemies, drawField, drawFog, drawRanges, drawRoutes, drawSquadrons, drawTracks, drawZone, screenOf, type DrawContext } from './drawing';
import type { FpsMeter } from './FpsMeter';
import type { Palette } from './palette';
import type { SceneCallbacks, SceneLabels, SceneModel } from './types';

type Pixi = typeof import('pixi.js');

/**
 * What the scene needs from the page besides the model.
 */
export interface SceneOptions {
  callbacks: SceneCallbacks;
  labels: SceneLabels;
  palette: Palette;
  /** The font of the letters on the field, from the token of the page. */
  fontFamily: string;
  /** Whether the screen is a phone: a lower resolution and no smoothing of the edges. */
  mobile: boolean;
  /** Counts the frames, for `?perf=1`. */
  meter?: FpsMeter;
  /** Asks for the next frame of the browser; the test replaces it. */
  requestFrame?: (callback: (now: number) => void) => number;
  /** Takes a request of a frame back. */
  cancelFrame?: (handle: number) => void;
  /** The device pixel ratio; the browser's when none is given. */
  pixelRatio?: number;
}

type Drag =
  | { kind: 'pan'; last: Point }
  | { kind: 'waypoint'; squadronId: number; index: number }
  | { kind: 'place'; squadronId: number };

/**
 * The resolution of the canvas: the pixel ratio of the screen, cut at the limit of the kind of the device.
 *
 * @param pixelRatio The pixel ratio of the screen.
 * @param mobile Whether the device is a phone.
 */
export function chooseResolution(pixelRatio: number, mobile: boolean): number {
  return Math.min(pixelRatio || 1, mobile ? combatConfig.resolution.mobile : combatConfig.resolution.desktop);
}

/**
 * The PixiJS scene of the battle (task 00069): a static tactical map. The ticker is stopped, a frame is drawn only after
 * `invalidate()`, and every request in the same turn of the browser makes one frame. The layers, from the bottom up: the field
 * and its grid, the asteroid fields and planets, the zone of the deployment, the enemies seen before, the squadrons, the routes
 * of the orders, the tracks of the movement, the ranges of the chosen squadron, the fog.
 *
 * All the drawing is done in screen coordinates, so lines and markers keep their width in pixels at every zoom.
 */
export class CombatScene {
  private readonly pixi: Pixi;
  private readonly app: Application;
  private readonly options: SceneOptions;
  private readonly pens: Record<'field' | 'bodies' | 'zone' | 'enemies' | 'squadrons' | 'routes' | 'tracks' | 'ranges' | 'fog', Graphics>;
  private readonly labelLayer: Container;
  private readonly labels = new Map<string, Text>();
  private readonly pointers = new Map<number, Point>();
  private readonly cleanups: (() => void)[] = [];
  private model: SceneModel | null = null;
  private camera: Camera = { x: 0, y: 0, zoom: 1 };
  private viewport: Viewport = { width: 1, height: 1 };
  private fitted = true;
  private queued: number | null = null;
  private drag: Drag | null = null;
  private pressed: { hit: Hit | null; start: Point; shift: boolean; moved: boolean } | null = null;
  private pinch: number | null = null;
  private frames = 0;
  private destroyed = false;

  private constructor(pixi: Pixi, app: Application, options: SceneOptions) {
    this.pixi = pixi;
    this.app = app;
    this.options = options;
    const make = () => new pixi.Graphics();

    this.pens = { field: make(), bodies: make(), zone: make(), enemies: make(), squadrons: make(), routes: make(), tracks: make(), ranges: make(), fog: make() };
    this.labelLayer = new pixi.Container();
    app.stage.addChild(this.pens.field, this.pens.bodies, this.pens.zone, this.pens.enemies, this.pens.squadrons, this.pens.routes, this.pens.tracks, this.pens.ranges, this.pens.fog, this.labelLayer);
  }

  /**
   * Loads PixiJS, makes the scene and puts its canvas into the container. PixiJS is loaded here and nowhere else, so the
   * rest of the site does not carry it.
   *
   * @param container The element that holds the canvas; the canvas takes its size.
   * @param options What the scene needs from the page.
   */
  static async create(container: HTMLElement, options: SceneOptions): Promise<CombatScene> {
    const pixi = await import('pixi.js');
    const app = new pixi.Application();

    await app.init({
      background: options.palette.background.color,
      resizeTo: container,
      antialias: !options.mobile,
      autoDensity: true,
      autoStart: false,
      resolution: chooseResolution(options.pixelRatio ?? window.devicePixelRatio, options.mobile),
    });
    app.ticker.stop();
    container.appendChild(app.canvas);

    const scene = new CombatScene(pixi, app, options);

    scene.attach(container);

    return scene;
  }

  /**
   * How many frames have been drawn.
   */
  get renderCount(): number {
    return this.frames;
  }

  /**
   * The view now.
   */
  get view(): Camera {
    return this.camera;
  }

  /**
   * Gives the scene the next picture to draw.
   *
   * @param model Everything the scene shows.
   */
  setModel(model: SceneModel): void {
    const fieldChanged = this.model === null || this.model.field.width !== model.field.width || this.model.field.height !== model.field.height;

    this.model = model;

    if (fieldChanged || this.fitted) {
      this.fit();

      return;
    }

    this.invalidate();
  }

  /**
   * Shows the whole field.
   */
  fit(): void {
    if (this.model === null) {
      return;
    }

    this.fitted = true;
    this.camera = fitCamera(this.model.field, this.viewport);
    this.invalidate();
  }

  /**
   * Zooms by a factor around the middle of the screen.
   *
   * @param factor The multiple of the zoom.
   */
  zoomBy(factor: number): void {
    if (this.model === null) {
      return;
    }

    this.fitted = false;
    this.camera = zoomAt(this.camera, this.model.field, this.viewport, { x: this.viewport.width / 2, y: this.viewport.height / 2 }, factor);
    this.invalidate();
  }

  /**
   * Asks for a frame. Many requests before the browser draws are one frame.
   */
  invalidate(): void {
    if (this.queued !== null || this.destroyed) {
      return;
    }

    const request = this.options.requestFrame ?? ((callback: (now: number) => void) => window.requestAnimationFrame(callback));

    this.queued = request((now) => {
      this.queued = null;
      this.render(now);
    });
  }

  /**
   * Takes the scene down: the listeners, the pending frame, the canvas and every object of the drawing.
   */
  destroy(): void {
    if (this.destroyed) {
      return;
    }

    this.destroyed = true;

    if (this.queued !== null) {
      (this.options.cancelFrame ?? ((handle: number) => window.cancelAnimationFrame(handle)))(this.queued);
      this.queued = null;
    }

    for (const cleanup of this.cleanups) {
      cleanup();
    }

    this.app.destroy(true, { children: true });
  }

  private attach(container: HTMLElement): void {
    const canvas = this.app.canvas;
    const bounds = () => canvas.getBoundingClientRect();
    const local = (event: PointerEvent | WheelEvent): Point => {
      const box = bounds();

      return { x: event.clientX - box.left, y: event.clientY - box.top };
    };
    const listen = <K extends keyof HTMLElementEventMap>(type: K, handler: (event: HTMLElementEventMap[K]) => void, passive = true) => {
      canvas.addEventListener(type, handler as EventListener, { passive });
      this.cleanups.push(() => canvas.removeEventListener(type, handler as EventListener));
    };

    canvas.tabIndex = 0;
    canvas.style.touchAction = 'none';

    listen('pointerdown', (event) => this.onPointerDown(event, local(event)));
    listen('pointermove', (event) => this.onPointerMove(event, local(event)));
    listen('pointerup', (event) => this.onPointerUp(event, local(event)));
    listen('pointercancel', (event) => this.onPointerCancel(event));
    listen(
      'wheel',
      (event) => {
        event.preventDefault();
        this.wheel(local(event), event.deltaY);
      },
      false,
    );
    listen('keydown', (event) => this.onKey(event));

    this.measure(container);

    if (typeof ResizeObserver !== 'undefined') {
      const observer = new ResizeObserver(() => this.onResize(container));

      observer.observe(container);
      this.cleanups.push(() => observer.disconnect());
    }
  }

  private measure(container: HTMLElement): void {
    this.viewport = { width: Math.max(container.clientWidth, 1), height: Math.max(container.clientHeight, 1) };
  }

  private onResize(container: HTMLElement): void {
    this.measure(container);
    this.app.renderer.resize(this.viewport.width, this.viewport.height);

    if (this.model !== null) {
      this.camera = this.fitted ? fitCamera(this.model.field, this.viewport) : clampCamera(this.camera, this.model.field, this.viewport);
    }

    this.invalidate();
  }

  private candidates(): HitCandidate[] {
    const model = this.model;

    if (model === null) {
      return [];
    }

    const list: HitCandidate[] = [];
    const route = model.canOrder && !model.deploying ? model.routes.find((entry) => entry.squadronId === model.selectedId) : undefined;

    route?.points.slice(1).forEach((point, index) => list.push({ kind: 'waypoint', id: route.squadronId, index, x: point.x, y: point.y, radius: combatConfig.waypointRadius }));

    for (const squadron of model.squadrons) {
      list.push({ kind: 'squadron', id: squadron.id, x: squadron.x, y: squadron.y, radius: combatConfig.squadronRadius });
    }

    for (const enemy of model.enemies) {
      list.push({ kind: 'enemy', id: enemy.shipId, x: enemy.x, y: enemy.y, radius: combatConfig.enemyRadius });
    }

    return list;
  }

  private fieldPoint(screen: Point): Point {
    const model = this.model;
    const world = screenToWorld(this.camera, this.viewport, screen);

    if (model === null) {
      return world;
    }

    return { x: Math.min(Math.max(world.x, 0), model.field.width), y: Math.min(Math.max(world.y, 0), model.field.height) };
  }

  private onPointerDown(event: PointerEvent, screen: Point): void {
    this.app.canvas.setPointerCapture?.(event.pointerId);
    this.pointers.set(event.pointerId, screen);

    if (this.pointers.size === 2) {
      this.drag = null;
      this.pressed = null;
      this.pinch = this.pinchDistance();

      return;
    }

    const model = this.model;
    const hit = hitTest(this.candidates(), screen, this.camera, this.viewport);

    this.pressed = { hit, start: screen, shift: event.shiftKey, moved: false };

    if (model?.canOrder && hit?.kind === 'waypoint' && hit.index !== undefined) {
      this.drag = { kind: 'waypoint', squadronId: hit.id, index: hit.index };
    } else if (model?.canOrder && model.deploying && hit?.kind === 'squadron') {
      this.drag = { kind: 'place', squadronId: hit.id };
    } else {
      this.drag = { kind: 'pan', last: screen };
    }
  }

  private onPointerMove(event: PointerEvent, screen: Point): void {
    if (!this.pointers.has(event.pointerId)) {
      return;
    }

    this.pointers.set(event.pointerId, screen);

    if (this.pointers.size === 2) {
      this.onPinch();

      return;
    }

    const pressed = this.pressed;
    const drag = this.drag;

    if (pressed === null || drag === null || this.model === null) {
      return;
    }

    if (!pressed.moved && Math.hypot(screen.x - pressed.start.x, screen.y - pressed.start.y) < combatConfig.dragThreshold) {
      return;
    }

    pressed.moved = true;

    if (drag.kind === 'pan') {
      this.fitted = false;
      this.camera = panBy(this.camera, this.model.field, this.viewport, screen.x - drag.last.x, screen.y - drag.last.y);
      drag.last = screen;
      this.invalidate();
    } else if (drag.kind === 'waypoint') {
      this.options.callbacks.onMovePoint(drag.squadronId, drag.index, this.fieldPoint(screen));
    } else {
      this.options.callbacks.onPlace(drag.squadronId, this.fieldPoint(screen));
    }
  }

  private onPointerUp(event: PointerEvent, screen: Point): void {
    this.pointers.delete(event.pointerId);
    this.pinch = null;

    const pressed = this.pressed;

    this.pressed = null;
    this.drag = null;

    if (pressed === null || pressed.moved) {
      return;
    }

    this.click(pressed.hit, screen, pressed.shift);
  }

  private onPointerCancel(event: PointerEvent): void {
    this.pointers.delete(event.pointerId);
    this.pressed = null;
    this.drag = null;
    this.pinch = null;
  }

  private click(hit: Hit | null, screen: Point, shift: boolean): void {
    const model = this.model;
    const callbacks = this.options.callbacks;

    if (model === null) {
      return;
    }

    if (hit?.kind === 'waypoint' && hit.index !== undefined) {
      if (shift && model.canOrder) {
        callbacks.onRemovePoint(hit.id, hit.index);
      }

      return;
    }

    if (hit?.kind === 'squadron') {
      callbacks.onSelect(hit.id);

      return;
    }

    if (hit?.kind === 'enemy') {
      if (model.canOrder && model.selectedId !== null && !model.deploying) {
        callbacks.onFocus(hit.id);
      }

      return;
    }

    if (model.canOrder && !model.deploying && model.selectedId !== null) {
      callbacks.onAddPoint(model.selectedId, this.fieldPoint(screen));

      return;
    }

    callbacks.onSelect(null);
  }

  private pinchDistance(): number {
    const [first, second] = [...this.pointers.values()];

    return Math.hypot(second.x - first.x, second.y - first.y);
  }

  private onPinch(): void {
    if (this.model === null || this.pinch === null || this.pinch === 0) {
      return;
    }

    const [first, second] = [...this.pointers.values()];
    const distance = this.pinchDistance();

    this.fitted = false;
    this.camera = zoomAt(this.camera, this.model.field, this.viewport, { x: (first.x + second.x) / 2, y: (first.y + second.y) / 2 }, distance / this.pinch);
    this.pinch = distance;
    this.invalidate();
  }

  private wheel(screen: Point, deltaY: number): void {
    if (this.model === null) {
      return;
    }

    this.fitted = false;
    this.camera = zoomAt(this.camera, this.model.field, this.viewport, screen, deltaY < 0 ? combatConfig.wheelZoomStep : 1 / combatConfig.wheelZoomStep);
    this.invalidate();
  }

  private onKey(event: KeyboardEvent): void {
    const model = this.model;

    if (model === null) {
      return;
    }

    const arrows: Record<string, [number, number]> = { ArrowLeft: [-1, 0], ArrowRight: [1, 0], ArrowUp: [0, -1], ArrowDown: [0, 1] };
    const arrow = arrows[event.key];

    if (arrow !== undefined) {
      event.preventDefault();

      const selected = model.squadrons.find((entry) => entry.id === model.selectedId);

      if (model.canOrder && model.deploying && selected !== undefined && model.zone !== null) {
        const shares = zoneShares(model.zone, selected);
        const world = zonePoint(model.zone, shares.along, shares.depth);
        const step = combatConfig.keyStep;
        const width = model.zone.maxX - model.zone.minX;
        const height = model.zone.maxY - model.zone.minY;

        this.options.callbacks.onPlace(selected.id, { x: world.x + (arrow[0] * step * width), y: world.y + (arrow[1] * step * height) });

        return;
      }

      this.fitted = false;
      this.camera = panBy(this.camera, model.field, this.viewport, -arrow[0] * combatConfig.keyPan, -arrow[1] * combatConfig.keyPan);
      this.invalidate();

      return;
    }

    if (event.key === '+' || event.key === '=') {
      this.zoomBy(combatConfig.wheelZoomStep);
    } else if (event.key === '-') {
      this.zoomBy(1 / combatConfig.wheelZoomStep);
    } else if (event.key === '0') {
      this.fit();
    } else if (event.key === 'Escape') {
      this.options.callbacks.onSelect(null);
    }
  }

  private render(now: number): void {
    const model = this.model;

    if (model === null || this.destroyed) {
      return;
    }

    const started = performance.now();
    const base = { camera: this.camera, viewport: this.viewport, palette: this.options.palette, model };
    const context = (g: Graphics): DrawContext => ({ g, ...base });

    for (const pen of Object.values(this.pens)) {
      pen.clear();
    }

    drawField(context(this.pens.field));
    drawBodies(context(this.pens.bodies));
    drawZone(context(this.pens.zone));
    drawEnemies(context(this.pens.enemies));
    drawSquadrons(context(this.pens.squadrons));
    drawRoutes(context(this.pens.routes));
    drawTracks(context(this.pens.tracks));
    drawRanges(context(this.pens.ranges));
    drawFog(context(this.pens.fog));
    this.drawLabels(model);

    this.app.render();
    this.frames += 1;
    this.options.meter?.record(now, performance.now() - started);
  }

  private label(key: string, text: string, place: Point, colour: number, alpha = 1): void {
    let entry = this.labels.get(key);

    if (entry === undefined) {
      entry = new this.pixi.Text({ text, style: { fontSize: combatConfig.labelSize, fill: colour, fontFamily: this.options.fontFamily } });
      this.labelLayer.addChild(entry);
      this.labels.set(key, entry);
    }

    entry.text = text;
    entry.x = place.x;
    entry.y = place.y;
    entry.alpha = alpha;
    entry.visible = true;
  }

  private drawLabels(model: SceneModel): void {
    for (const entry of this.labels.values()) {
      entry.visible = false;
    }

    const palette = this.options.palette;
    const single = showsShips(this.camera, model.field, this.viewport);

    // The numbers of the grid stand on the top and the left edge of the screen: they tell where the field is whatever the view.
    const plan = gridPlan(this.camera, model.field, this.viewport);
    const gap = combatConfig.gridLabelGap;

    for (const line of plan.xs.filter((entry) => entry.labelled)) {
      const at = screenOf({ g: this.pens.field, camera: this.camera, viewport: this.viewport, palette, model }, { x: line.value, y: 0 });

      this.label(`gx${line.value}`, `${line.value}`, { x: at.x + gap, y: gap }, palette.textSoft.color, combatConfig.gridMajorAlpha);
    }

    for (const line of plan.ys.filter((entry) => entry.labelled)) {
      const at = screenOf({ g: this.pens.field, camera: this.camera, viewport: this.viewport, palette, model }, { x: 0, y: line.value });

      this.label(`gy${line.value}`, `${line.value}`, { x: gap, y: at.y + gap }, palette.textSoft.color, combatConfig.gridMajorAlpha);
    }

    for (const squadron of model.squadrons) {
      const place = screenOf({ g: this.pens.field, camera: this.camera, viewport: this.viewport, palette, model }, squadron);

      this.label(`s${squadron.id}`, `${squadron.stats.alive}`, { x: place.x + combatConfig.squadronRadius + combatConfig.barGap, y: place.y - combatConfig.squadronRadius }, palette.text.color);
    }

    // The rings of the chosen squadron say how far its radar and its weapon reach, in units of the field.
    const chosen = model.layers.ranges ? model.squadrons.find((entry) => entry.id === model.selectedId) : undefined;

    if (chosen !== undefined) {
      const centre = screenOf({ g: this.pens.field, camera: this.camera, viewport: this.viewport, palette, model }, chosen);

      if (chosen.radarRange > 0) {
        this.label('ring-radar', this.options.labels.radar(chosen.radarRange), { x: centre.x + (chosen.radarRange * this.camera.zoom) + combatConfig.barGap, y: centre.y - combatConfig.labelSize }, palette.shield.color);
      }

      if (chosen.weaponRange > 0) {
        this.label('ring-weapon', this.options.labels.weapon(chosen.weaponRange), { x: centre.x + (chosen.weaponRange * this.camera.zoom) + combatConfig.barGap, y: centre.y }, palette.enemy.color);
      }
    }

    if (model.layers.lastKnown) {
      for (const ghost of model.ghosts) {
        const place = screenOf({ g: this.pens.field, camera: this.camera, viewport: this.viewport, palette, model }, ghost);

        this.label(`g${ghost.shipId}`, this.options.labels.ghost(ghost.lastSeenCycle), { x: place.x + combatConfig.enemyRadius, y: place.y + combatConfig.enemyRadius }, palette.textSoft.color, combatConfig.lastKnownAlpha);
      }
    }

    if (single) {
      for (const enemy of model.enemies) {
        const place = screenOf({ g: this.pens.field, camera: this.camera, viewport: this.viewport, palette, model }, enemy);

        this.label(`e${enemy.shipId}`, `#${enemy.shipId}`, { x: place.x + combatConfig.enemyRadius, y: place.y - combatConfig.enemyRadius }, palette.textSoft.color);
      }
    }

    if (model.zone !== null && model.deploying) {
      const corner = screenOf({ g: this.pens.field, camera: this.camera, viewport: this.viewport, palette, model }, { x: model.zone.minX, y: model.zone.minY });

      this.label('zone', this.options.labels.ownZone, { x: corner.x + combatConfig.barGap * 2, y: corner.y + combatConfig.barGap * 2 }, palette.ownBright.color);
    }
  }
}
