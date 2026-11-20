import { vi } from 'vitest';
import type { TrainingApi, TrainingOverview, TrainingSession, TrainingSetup, TrainingSummary } from '../api/trainingApi';

/**
 * The texts of the names of the samples in Ukrainian.
 */
export const sampleTrainingTexts: Record<string, string> = {
  'production.part_group.hull_1.name': 'Фрегат',
  'production.part_group.hull_2.name': 'Ескорт',
  'combat.ammunition.round_1.name': 'Залізний снаряд',
  'production.drone.drone_1.name': 'Ударний дрон',
  'production.module.weapon_1.name': 'Гармата',
};

/**
 * What the screen of the training reads: two designs, a round, a drone and no session.
 */
export function sampleTrainingOverview(overrides: Partial<TrainingOverview> = {}): TrainingOverview {
  return {
    designs: [
      { designId: 7, name: 'Сокіл', hullNameKey: 'production.hull.hull_1.name', classNameKey: 'production.part_group.hull_1.name', holdCapacity: 40, ammunitionIds: [10], weapons: [{ partTypeId: 55, nameKey: 'production.module.weapon_1.name', count: 2, magazine: 10, ammunitionIds: [10] }] },
      { designId: 8, name: 'Щит', hullNameKey: 'production.hull.hull_2.name', classNameKey: 'production.part_group.hull_2.name', holdCapacity: 20, ammunitionIds: [], weapons: [] },
    ],
    ammunition: [
      { partTypeId: 10, nameKey: 'combat.ammunition.round_1.name', weight: 0 },
      { partTypeId: 11, nameKey: 'combat.ammunition.round_2.name', weight: 0 },
    ],
    drones: [{ partTypeId: 20, nameKey: 'production.drone.drone_1.name', weight: 2 }],
    shipMax: 6,
    squadronMax: 3,
    session: null,
    ...overrides,
  };
}

/**
 * The setup of the last battle: two ships of the first design against the same.
 */
export function sampleTrainingSetup(overrides: Partial<TrainingSetup> = {}): TrainingSetup {
  return {
    player: { ships: [{ designId: 7, count: 2 }], hold: null, squadrons: null },
    enemy: { ships: null, mirror: true, seed: 482910 },
    ...overrides,
  };
}

/**
 * The summary of a won battle.
 */
export function sampleTrainingSummary(overrides: Partial<TrainingSummary> = {}): TrainingSummary {
  return {
    result: 'victory',
    cycles: 4,
    maxCycles: 6,
    player: [{ designId: 7, name: 'Сокіл', classNameKey: 'production.part_group.hull_1.name', total: 2, lost: 1, left: 0, damaged: 1 }],
    enemy: [{ designId: 7, name: 'Сокіл', classNameKey: 'production.part_group.hull_1.name', total: 2, lost: 2, left: 0, damaged: 0 }],
    ...overrides,
  };
}

/**
 * The last session of the player.
 */
export function sampleTrainingSession(overrides: Partial<TrainingSession> = {}): TrainingSession {
  return {
    battleId: 55,
    state: 'finished',
    seed: 482910,
    expiresAt: '2026-11-15T20:00:00Z',
    setup: sampleTrainingSetup(),
    summary: sampleTrainingSummary(),
    ...overrides,
  };
}

/**
 * A training API whose every method is a spy; a test overrides what it needs.
 */
export function fakeTrainingApi(overrides: Partial<TrainingApi> = {}): TrainingApi {
  return {
    overview: vi.fn().mockResolvedValue(sampleTrainingOverview()),
    start: vi.fn().mockResolvedValue({ battleId: 55 }),
    repeat: vi.fn().mockResolvedValue({ battleId: 56 }),
    abort: vi.fn().mockResolvedValue(undefined),
    ...overrides,
  };
}
