import { vi } from 'vitest';
import type {
  CombatReferences,
  Scenario,
  ScenarioApi,
  ScenarioCheck,
} from '../api/scenarioApi';

/**
 * The references the editor of a scenario names its rows from, with the neutral keys of the server.
 */
export function sampleCombatReferences(overrides: Partial<CombatReferences> = {}): CombatReferences {
  const row = (group: string, number: number, logic: string) => ({
    code: `${group}_${number}`,
    nameKey: `combat.${group}.${group}_${number}.name`,
    descriptionKey: `combat.${group}.${group}_${number}.description`,
    logicCode: logic,
  });

  return {
    behaviors: [row('behavior', 1, 'approach'), row('behavior', 2, 'keep_distance')],
    targetRules: [row('target_rule', 1, 'nearest'), row('target_rule', 2, 'weakest')],
    scenarioConditions: [
      { code: 'scenario_condition_1', nameKey: 'combat.scenario_condition.scenario_condition_1.name', descriptionKey: 'combat.scenario_condition.scenario_condition_1.description', unit: 'ratio', min: 0, max: 5, aboutSquadron: false },
      { code: 'scenario_condition_2', nameKey: 'combat.scenario_condition.scenario_condition_2.name', descriptionKey: 'combat.scenario_condition.scenario_condition_2.description', unit: 'percent', min: 0, max: 100, aboutSquadron: false },
      { code: 'scenario_condition_3', nameKey: 'combat.scenario_condition.scenario_condition_3.name', descriptionKey: 'combat.scenario_condition.scenario_condition_3.description', unit: 'cycle', min: 0, max: 6, aboutSquadron: false },
      { code: 'scenario_condition_6', nameKey: 'combat.scenario_condition.scenario_condition_6.name', descriptionKey: 'combat.scenario_condition.scenario_condition_6.description', unit: 'percent', min: 0, max: 100, aboutSquadron: true },
    ],
    scenarioActions: [
      { code: 'scenario_action_1', nameKey: 'combat.scenario_action.scenario_action_1.name', descriptionKey: 'combat.scenario_action.scenario_action_1.description', parameters: ['formation'], phase: 'deploy' },
      { code: 'scenario_action_2', nameKey: 'combat.scenario_action.scenario_action_2.name', descriptionKey: 'combat.scenario_action.scenario_action_2.description', parameters: [], phase: 'orders' },
      { code: 'scenario_action_3', nameKey: 'combat.scenario_action.scenario_action_3.name', descriptionKey: 'combat.scenario_action.scenario_action_3.description', parameters: ['squadron'], phase: 'orders' },
      { code: 'scenario_action_4', nameKey: 'combat.scenario_action.scenario_action_4.name', descriptionKey: 'combat.scenario_action.scenario_action_4.description', parameters: ['squadron', 'behavior'], phase: 'orders' },
    ],
    scenarioTemplates: [
      { code: 'scenario_template_1', nameKey: 'combat.scenario_template.scenario_template_1.name', descriptionKey: 'combat.scenario_template.scenario_template_1.description', isDefault: false },
      { code: 'scenario_template_2', nameKey: 'combat.scenario_template.scenario_template_2.name', descriptionKey: 'combat.scenario_template.scenario_template_2.description', isDefault: true },
    ],
    ...overrides,
  };
}

/**
 * The texts of the references of the samples in Ukrainian.
 */
export const sampleScenarioTexts: Record<string, string> = {
  'combat.scenario_condition.scenario_condition_1.name': 'Співвідношення сил',
  'combat.scenario_condition.scenario_condition_2.name': 'Власні втрати, %',
  'combat.scenario_condition.scenario_condition_3.name': 'Номер циклу',
  'combat.scenario_condition.scenario_condition_6.name': 'Щит ескадри нижче, %',
  'combat.scenario_action.scenario_action_1.name': 'Застосувати формацію',
  'combat.scenario_action.scenario_action_2.name': 'Відступити всім флотом',
  'combat.scenario_action.scenario_action_3.name': 'Відвести ескадрилью',
  'combat.scenario_action.scenario_action_4.name': 'Задати поведінку',
  'combat.scenario_template.scenario_template_1.name': 'Агресивний',
  'combat.scenario_template.scenario_template_2.name': 'Обережний',
  'combat.behavior.behavior_1.name': 'Наближатися',
  'combat.behavior.behavior_2.name': 'Тримати дистанцію',
};

/**
 * A scenario of a fleet as the server reads it: one rule that retreats the whole fleet.
 */
export function sampleScenario(overrides: Partial<Scenario> = {}): Scenario {
  return {
    fleetId: 1,
    templateCode: 'scenario_template_2',
    version: 3,
    ruleMax: 4,
    rules: [
      {
        position: 1,
        conditionCode: 'scenario_condition_2',
        operator: '>=',
        value: 50,
        actionCode: 'scenario_action_2',
        actionParams: { formationId: null, squadronId: null, behaviorCode: null, targetRuleCode: null },
      },
    ],
    updatedAt: '2026-11-15T14:02:00Z',
    checkAvailableAt: null,
    ...overrides,
  };
}

/**
 * The outcome of a check of the samples.
 */
export function sampleScenarioCheck(overrides: Partial<ScenarioCheck> = {}): ScenarioCheck {
  return { outcome: 'victory', myLossesPct: 34, opponentLossesPct: 78, cycles: 4, fired: [{ cycle: 2, position: 1 }], ...overrides };
}

/**
 * A scenario API whose every method is a spy; a test overrides what it needs.
 */
export function fakeScenarioApi(overrides: Partial<ScenarioApi> = {}): ScenarioApi {
  return {
    combatReferences: vi.fn().mockResolvedValue(sampleCombatReferences()),
    scenario: vi.fn().mockResolvedValue(sampleScenario()),
    saveScenario: vi.fn().mockImplementation((request: { expectedVersion: number }) =>
      Promise.resolve(sampleScenario({ version: request.expectedVersion + 1, templateCode: null })),
    ),
    applyScenarioTemplate: vi.fn().mockImplementation((request: { templateCode: string }) =>
      Promise.resolve(sampleScenario({ templateCode: request.templateCode, version: 4 })),
    ),
    checkScenario: vi.fn().mockResolvedValue(sampleScenarioCheck()),
    ...overrides,
  };
}
