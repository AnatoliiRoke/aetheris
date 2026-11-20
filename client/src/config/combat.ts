/**
 * The numbers of the battle screen that belong to the screen and not to the rules of the game (task 00069). The rules
 * themselves (the length of a phase, the number of the cycles, the points of a route) are settings of the server, which
 * refuses what breaks them; here are only the pauses, the sizes and the limits of the drawing.
 */
export const combatConfig = {
  /** The pause after the last change of the orders before they are sent, in milliseconds. */
  autosaveDelayMs: 1500,

  /** How many times a refused autosave (the orders came too soon) is tried again before the player sees the refusal. */
  autosaveRetryLimit: 3,

  /** How long the screen waits after an event of the server before it reads the battle, so a burst of events is one read. */
  eventReadDelayMs: 150,

  /** How long after the planned end of a phase the screen reads the battle once, in case the event of the server was lost, in milliseconds. */
  phaseEndGraceMs: 4000,

  /** The pause before the hub of the events is asked to connect again, one pause per attempt; the last pause repeats. */
  hubRetryDelaysMs: [0, 2_000, 5_000, 10_000, 20_000],

  /** The greatest zoom of the field, as a multiple of the zoom that shows the whole field. */
  zoomMaxFactor: 32,

  /** The zoom from which the ships of a squadron are drawn one by one, as a multiple of the zoom that shows the whole field. */
  shipsFromZoomFactor: 6,

  /** How much a turn of the wheel by one step changes the zoom, as a multiple. */
  wheelZoomStep: 1.15,

  /** The share of the field, at each edge, that may be dragged out of the view. */
  cameraMargin: 0.1,

  /** The radius of a squadron marker, in screen pixels. */
  squadronRadius: 14,

  /** The radius of a ship marker, in screen pixels. */
  shipRadius: 4,

  /** The radius of a marker of a visible enemy, in screen pixels. */
  enemyRadius: 7,

  /** The radius of a point of a route, in screen pixels. */
  waypointRadius: 6,

  /** The distance, in screen pixels, from which a touch or a click still hits a marker. */
  hitSlop: 10,

  /** The distance, in screen pixels, a pointer has to move before a press is a drag and not a click. */
  dragThreshold: 4,

  /** The width of the lines of the routes and the tracks, in screen pixels. */
  lineWidth: 2,

  /** The length of a dash and of the gap after it in the dashed lines, in screen pixels. */
  dash: [8, 6] as const,

  /** The size of the head of the arrow of a route, in screen pixels. */
  arrowSize: 9,

  /** The size of the mark of a destroyed ship, in screen pixels. */
  destroyedMarkSize: 6,

  /** The share of the opacity of an enemy that is shown where it was last seen. */
  lastKnownAlpha: 0.45,

  /** The opacity of the fog over what no radar of the side covers. */
  fogAlpha: 0.6,

  /** The opacity of the zone of the deployment. */
  zoneAlpha: 0.1,

  /** The most pixels of a side of the picture the resolution of the screen may give, as a multiple of the css pixels. */
  resolution: { desktop: 2, mobile: 1.5 },

  /** The step of a key that moves a squadron in the deployment, as a share of the zone. */
  keyStep: 0.05,

  /** The step of a key that moves the camera, in screen pixels. */
  keyPan: 60,

  /** The width, in css pixels, at and below which the screen takes the layout of the phone. */
  mobileMaxWidth: 760,

  /** How many lines of the log stay in the panel of the log before the player asks for more. */
  logLines: 200,

  /** The cell of the reference grid, in units of the field. */
  gridStep: 500,

  /** The least gap between two lines of the grid on the screen, in pixels; the cell is doubled while a gap would be smaller. */
  gridMinPixels: 28,

  /** Every how many cells a main line of the grid is drawn, stronger and with marks where it crosses another one. */
  gridMajorEvery: 4,

  /** The least gap between two numbers on the edge of the screen, in pixels. */
  gridLabelMinPixels: 64,

  /** The gap of a number of the grid from the edge of the screen, in pixels. */
  gridLabelGap: 4,

  /** The half length of the mark where two main lines cross, in pixels. */
  gridMarkSize: 4,

  /** The opacity of the main lines of the grid and of its numbers. */
  gridMajorAlpha: 0.9,

  /** The opacity of the rings of the radar and of the weapon of a squadron that is not chosen. */
  ringAlpha: 0.55,

  /** The width of the rings of the chosen squadron, in pixels. */
  ringChosenWidth: 2,

  /** The opacity of the reference grid. */
  gridAlpha: 0.5,

  /** How many segments a drawn circle of a range or of a field of asteroids has. */
  ringSegments: 72,

  /** The opacity of the fill of a marker. */
  markerFillAlpha: 0.25,

  /** The gap between a marker and the ring that shows it is chosen, in screen pixels. */
  focusRingGap: 4,

  /** The height of a bar of the shield, the armor or the hull under a marker, in screen pixels. */
  barHeight: 3,

  /** The gap between a marker and its bars, in screen pixels. */
  barGap: 3,

  /** The share of the hull below which its bar turns to the warning colour. */
  hullWarnBelow: 0.5,

  /** The share of the hull below which its bar turns to the colour of danger. */
  hullBadBelow: 0.25,

  /** The opacity of the routes of the squadrons that are not chosen. */
  otherRouteAlpha: 0.45,

  /** The opacity of the tracks of the movement. */
  trackAlpha: 0.8,

  /** The angle between the shaft of an arrow and each side of its head, in radians. */
  arrowAngle: 0.5,

  /** The size of the letters written on the field, in screen pixels. */
  labelSize: 12,

  /** How many ships the synthetic scene of the frame rate meter (`?perf=1`) draws. */
  perfShips: 600,

  /** How often the overlay of the frame rate reads the meter, in milliseconds. */
  perfRefreshMs: 500,

  /** The frames the meter of the frame rate keeps to count the average and the least rate. */
  fpsWindow: 120,
} as const;
