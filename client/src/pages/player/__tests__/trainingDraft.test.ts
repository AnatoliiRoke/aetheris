import { describe, expect, it } from 'vitest';
import { sampleTrainingOverview, sampleTrainingSetup } from '../../../test/trainingFakes';
import {
  addSquadron,
  droneLoad,
  emptyDraft,
  faultsOf,
  fitSquadrons,
  removeSquadron,
  restoredDraft,
  setSquadronShips,
  setupOf,
  totalOf,
  usableAmmunition,
  withCount,
  type SquadronDraft,
} from '../training/trainingDraft';

const overview = sampleTrainingOverview();
const squadron = (key: number, ships: Record<number, number>): SquadronDraft => ({ key, name: '', behaviorCode: 'behavior_1', targetRuleCode: 'target_rule_1', deployX: 0.5, deployY: 0.5, ships });

describe('the draft of the training battle (task 00074)', () => {
  it('sets the number of ships of a design and drops a design that has none', () => {
    expect(withCount({}, 7, 3)).toEqual({ 7: 3 });
    expect(withCount({ 7: 3 }, 7, 0)).toEqual({});
    expect(withCount({ 7: 3 }, 7, -2)).toEqual({});
    expect(withCount({ 7: 3 }, 8, 2.9)).toEqual({ 7: 3, 8: 2 });
    expect(totalOf({ 7: 3, 8: 2 })).toBe(5);
  });

  it('keeps every ship in exactly one squadron when the ships of the side change', () => {
    const squadrons = [squadron(1, { 7: 3 }), squadron(2, { 7: 2, 8: 1 })];

    // Fewer ships: the last squadron gives them up first.
    expect(fitSquadrons(squadrons, { 7: 4, 8: 1 }).map((entry) => entry.ships)).toEqual([{ 7: 3 }, { 7: 1, 8: 1 }]);
    // More ships: the first squadron takes the rest.
    expect(fitSquadrons(squadrons, { 7: 6, 8: 1 }).map((entry) => entry.ships)).toEqual([{ 7: 4 }, { 7: 2, 8: 1 }]);
    // A design that is gone leaves every squadron.
    expect(fitSquadrons(squadrons, { 7: 5 }).map((entry) => entry.ships)).toEqual([{ 7: 3 }, { 7: 2 }]);
    expect(fitSquadrons([], { 7: 5 })).toEqual([]);
  });

  it('moves ships between squadrons: the others give up what the squadron takes and the first takes what it leaves', () => {
    const squadrons = [squadron(1, { 7: 4 }), squadron(2, {}), squadron(3, {})];
    const taken = setSquadronShips(squadrons, 7, 3, 3, { 7: 4 });

    expect(taken.map((entry) => entry.ships[7] ?? 0)).toEqual([1, 0, 3]);
    expect(setSquadronShips(taken, 7, 3, 0, { 7: 4 }).map((entry) => entry.ships[7] ?? 0)).toEqual([4, 0, 0]);
    expect(setSquadronShips(squadrons, 7, 2, 99, { 7: 4 }).map((entry) => entry.ships[7] ?? 0)).toEqual([0, 4, 0]);
  });

  it('makes a new squadron empty, then gives it the ships it needs, and a removed squadron hands its ships on', () => {
    const made = fitSquadrons(addSquadron([], 1, 'behavior_1', 'target_rule_1'), { 7: 3 });

    expect(made).toHaveLength(1);
    expect(made[0].ships).toEqual({ 7: 3 });

    const two = addSquadron(made, 2, 'behavior_2', 'target_rule_2');
    const split = setSquadronShips(two, 7, 2, 2, { 7: 3 });

    expect(split.map((entry) => entry.ships[7] ?? 0)).toEqual([1, 2]);
    expect(removeSquadron(split, 2, { 7: 3 }).map((entry) => entry.ships)).toEqual([{ 7: 3 }]);
  });

  it('offers the rounds the weapons of the chosen ships take and weighs the drones against the holds', () => {
    expect(usableAmmunition(overview.designs, {})).toEqual([]);
    expect(usableAmmunition(overview.designs, { 7: 1 })).toEqual([10]);
    expect(usableAmmunition(overview.designs, { 8: 1 })).toEqual([]);
    expect(droneLoad(overview.designs, { 7: 2, 8: 1 }, overview.drones, { 20: 5 })).toEqual({ mass: 10, capacity: 100 });
  });

  it('finds what keeps the battle from starting', () => {
    const base = emptyDraft(1);

    expect(faultsOf(base, overview)).toEqual(['no_ships']);
    expect(faultsOf({ ...base, player: { 7: 7 } }, overview)).toEqual(['ship_limit']);
    expect(faultsOf({ ...base, player: { 7: 2 }, mirror: false }, overview)).toEqual(['enemy_no_ships']);
    expect(faultsOf({ ...base, player: { 7: 2 }, mirror: false, enemy: { 8: 9 } }, overview)).toEqual(['enemy_ship_limit']);
    expect(faultsOf({ ...base, player: { 7: 1 }, drones: { 20: 30 } }, overview)).toEqual(['hold_heavy']);
    expect(faultsOf({ ...base, player: { 7: 2 }, ammo: { 10: 50 } }, overview)).toEqual([]);
  });

  it('writes the setup the server reads: only valid stock, only squadrons that hold ships, the seed of the form', () => {
    const draft = {
      ...emptyDraft(99),
      player: { 7: 2, 8: 1 },
      // The round 11 is taken by no chosen weapon, so it is left out.
      ammo: { 10: 40, 11: 5 },
      drones: { 20: 3 },
      squadrons: [{ ...squadron(1, { 7: 2, 8: 1 }), name: ' Вістря ' }, squadron(2, {})],
    };
    const setup = setupOf(draft, overview);

    expect(setup.player.ships).toEqual([{ designId: 7, count: 2 }, { designId: 8, count: 1 }]);
    expect(setup.player.hold).toEqual([
      { kind: 'ammo', partTypeId: 10, quantity: 40 },
      { kind: 'drone', partTypeId: 20, quantity: 3 },
    ]);
    expect(setup.player.squadrons).toEqual([
      { name: 'Вістря', behaviorCode: 'behavior_1', targetRuleCode: 'target_rule_1', deployX: 0.5, deployY: 0.5, ships: [{ designId: 7, count: 2 }, { designId: 8, count: 1 }], holdShares: null },
    ]);
    expect(setup.enemy).toEqual({ ships: null, mirror: true, seed: 99 });
    expect(setupOf({ ...emptyDraft(1), player: { 7: 1 }, mirror: false, enemy: { 8: 2 } }, overview).enemy).toEqual({ ships: [{ designId: 8, count: 2 }], mirror: false, seed: 1 });
    expect(setupOf({ ...emptyDraft(1), player: { 7: 1 } }, overview).player).toEqual({ ships: [{ designId: 7, count: 1 }], hold: null, squadrons: null });
  });

  it('restores the form from the last session and drops the designs that are gone', () => {
    const setup = sampleTrainingSetup({
      player: { ships: [{ designId: 7, count: 2 }, { designId: 99, count: 4 }], hold: [{ kind: 'ammo', partTypeId: 10, quantity: 30 }], squadrons: null },
      enemy: { ships: [{ designId: 8, count: 1 }, { designId: 98, count: 1 }], mirror: false, seed: 5 },
    });
    const draft = restoredDraft(setup, 5, overview.designs);

    expect(draft.player).toEqual({ 7: 2 });
    expect(draft.enemy).toEqual({ 8: 1 });
    expect(draft.ammo).toEqual({ 10: 30 });
    expect(draft.mirror).toBe(false);
    expect(draft.seed).toBe(5);
  });
});
