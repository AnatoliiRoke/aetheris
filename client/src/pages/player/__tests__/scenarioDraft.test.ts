import { describe, expect, it } from 'vitest';
import { sampleCombatReferences, sampleScenario } from '../../../test/scenarioFakes';
import {
  draftOf,
  faultCount,
  faultsOf,
  moveRule,
  newRule,
  rulesOf,
  sameAsSaved,
  withAction,
  withCondition,
} from '../fleets/scenario/scenarioDraft';

const references = sampleCombatReferences();

describe('the draft of a scenario (task 00070)', () => {
  it('turns the rules into rows and back, numbered from one in the order of the rows', () => {
    const rules = sampleScenario({
      rules: [
        { position: 2, conditionCode: 'scenario_condition_3', operator: '>=', value: 3, actionCode: 'scenario_action_2', actionParams: { formationId: null, squadronId: null, behaviorCode: null, targetRuleCode: null } },
        { position: 1, conditionCode: 'scenario_condition_2', operator: '>', value: 50, actionCode: 'scenario_action_2', actionParams: { formationId: null, squadronId: null, behaviorCode: null, targetRuleCode: null } },
      ],
    }).rules;

    const rows = draftOf(rules, 10);

    expect(rows.map((row) => row.conditionCode)).toEqual(['scenario_condition_2', 'scenario_condition_3']);
    expect(rows.map((row) => row.key)).toEqual([10, 11]);
    expect(rulesOf(rows).map((rule) => [rule.position, rule.value])).toEqual([
      [1, 50],
      [2, 3],
    ]);
  });

  it('knows when the rows differ from the saved rules, the order included', () => {
    const saved = sampleScenario().rules;
    const rows = draftOf(saved, 1);

    expect(sameAsSaved(rows, saved)).toBe(true);
    expect(sameAsSaved([...rows, ...draftOf(saved, 5)], saved)).toBe(false);
    expect(sameAsSaved([{ ...rows[0], valueText: '51' }], saved)).toBe(false);

    const two = draftOf([...saved, { ...saved[0], position: 2, value: 10 }], 1);

    expect(sameAsSaved(moveRule(two, 0, 1), [...saved, { ...saved[0], position: 2, value: 10 }])).toBe(false);
  });

  it('moves a row to another place and leaves the rows alone when the place is outside the list', () => {
    const rows = [1, 2, 3].map((key) => ({ ...draftOf(sampleScenario().rules, key)[0] }));

    expect(moveRule(rows, 0, 2).map((row) => row.key)).toEqual([2, 3, 1]);
    expect(moveRule(rows, 2, 0).map((row) => row.key)).toEqual([3, 1, 2]);
    expect(moveRule(rows, 0, 5).map((row) => row.key)).toEqual([1, 2, 3]);
    expect(moveRule(rows, -1, 1).map((row) => row.key)).toEqual([1, 2, 3]);
  });

  it('makes a new rule from the first condition and the first action of the references', () => {
    const rule = newRule(references, 7);

    expect(rule).toMatchObject({ key: 7, conditionCode: 'scenario_condition_1', operator: '<', valueText: '0', actionCode: 'scenario_action_1' });
    expect(newRule({ ...references, scenarioActions: [] }, 1)).toBeNull();
  });

  it('puts the value back inside the bounds when the condition changes, and drops the parameters the new action does not need', () => {
    const base = { ...draftOf(sampleScenario().rules, 1)[0], valueText: '80', conditionCode: 'scenario_condition_2' };

    expect(withCondition(base, references, 'scenario_condition_1').valueText).toBe('0');
    expect(withCondition(base, references, 'scenario_condition_3').valueText).toBe('0');
    expect(withCondition({ ...base, valueText: '4' }, references, 'scenario_condition_3').valueText).toBe('4');

    const named = { ...base, actionCode: 'scenario_action_4', params: { formationId: 10, squadronId: 100, behaviorCode: 'behavior_1', targetRuleCode: null } };
    const retreating = withAction(named, references, 'scenario_action_3');

    expect(retreating.params).toEqual({ formationId: null, squadronId: 100, behaviorCode: null, targetRuleCode: null });
  });

  it('finds the faults the server would refuse: a value out of bounds, an empty value and a parameter that is not named', () => {
    const base = { ...draftOf(sampleScenario().rules, 1)[0] };

    expect(faultsOf(base, references)).toEqual({});
    expect(faultsOf({ ...base, valueText: '101' }, references)).toEqual({ value: 'value_range' });
    expect(faultsOf({ ...base, valueText: '' }, references)).toEqual({ value: 'value_required' });
    expect(faultsOf({ ...base, actionCode: 'scenario_action_1' }, references)).toEqual({ formation: 'formation_required' });
    expect(faultsOf({ ...base, actionCode: 'scenario_action_4' }, references)).toEqual({ squadron: 'squadron_required', behavior: 'behavior_required' });
    expect(faultCount([base, { ...base, valueText: '-1', actionCode: 'scenario_action_1' }], references)).toBe(2);
  });

  it('lets a squadron action take the squadrons that meet a squadron condition without naming one', () => {
    const base = { ...draftOf(sampleScenario().rules, 1)[0], conditionCode: 'scenario_condition_6', actionCode: 'scenario_action_3' };

    expect(faultsOf(base, references)).toEqual({});
    expect(faultsOf({ ...base, conditionCode: 'scenario_condition_2' }, references)).toEqual({ squadron: 'squadron_required' });
  });
});
