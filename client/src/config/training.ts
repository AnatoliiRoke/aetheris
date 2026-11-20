/**
 * The numbers of the screen of the training battle that belong to the screen and not to the rules of the game (task 00074). The
 * limits of the ships and of the squadrons are settings of the server, which refuses what breaks them.
 */
export const trainingConfig = {
  /** How much of a share a whole per cent is. */
  percentScale: 100,
  /** How far the shares of one stock may exceed the whole through rounding. */
  shareTolerance: 0.000001,
  /** The greatest number a random seed of the enemy takes: the numbers the screen can show and the server keep exactly. */
  seedMax: Number.MAX_SAFE_INTEGER,

  /** How far one step moves the share of a stock of a squadron, in per cent. */
  shareStep: 5,

  /** How far one step moves the place of a squadron in the deployment zone, as a share of the zone. */
  placeStep: 0.05,

  /** The place a new squadron is put at, as a share of the zone. */
  defaultPlace: 0.5,

  /** The longest name of a squadron, as the server holds it. */
  nameMax: 40,
} as const;
