import type {
  CombatReferences,
  ScenarioAction,
  ScenarioActionParams,
  ScenarioCondition,
  ScenarioParameter,
  ScenarioRule,
} from '../../../../api/scenarioApi';

/**
 * The comparisons a rule may use: the closed list the server accepts.
 */
export const scenarioOperators = ['<', '<=', '>', '>=', '='] as const;

/**
 * The key of the text that names each comparison in a sentence.
 */
export const operatorTextKeys = {
  '<': 'scenario.op.lt',
  '<=': 'scenario.op.le',
  '>': 'scenario.op.gt',
  '>=': 'scenario.op.ge',
  '=': 'scenario.op.eq',
} as const;

/**
 * The test opponents of a check: the closed list the server accepts.
 */
export const scenarioOpponents = ['mirror', 'weaker', 'stronger'] as const;

/**
 * The phase in which an action acts only in the deployment.
 */
export const deployPhase = 'deploy';

/**
 * A rule of the scenario while the player edits it: the number is kept as the text he typed.
 */
export interface DraftRule {
  /** A key of the row that stays the same when the rule moves. */
  key: number;
  conditionCode: string;
  operator: string;
  valueText: string;
  actionCode: string;
  params: ScenarioActionParams;
}

/**
 * What is wrong with a field of a rule.
 */
export type RuleFault =
  | 'value_required'
  | 'value_range'
  | 'formation_required'
  | 'squadron_required'
  | 'behavior_required'
  | 'target_rule_required';

/**
 * The faults of a rule by the name of the field.
 */
export type RuleFaults = Partial<Record<'value' | ScenarioParameter, RuleFault>>;

/**
 * A squadron of a formation the rule may name, with the formation it belongs to.
 */
export interface SquadronChoice {
  id: number;
  label: string;
  formationId: number;
  formationLabel: string;
}

/**
 * The parameters of an action that names nothing.
 */
export const emptyParams: ScenarioActionParams = { formationId: null, squadronId: null, behaviorCode: null, targetRuleCode: null };

/**
 * Turns the rules of the server into the rows of the editor.
 *
 * @param rules The rules in their order.
 * @param startKey The key of the first row.
 */
export function draftOf(rules: readonly ScenarioRule[], startKey: number): DraftRule[] {
  return [...rules]
    .sort((left, right) => left.position - right.position)
    .map((rule, index) => ({
      key: startKey + index,
      conditionCode: rule.conditionCode,
      operator: rule.operator,
      valueText: String(rule.value),
      actionCode: rule.actionCode,
      params: { ...emptyParams, ...rule.actionParams },
    }));
}

/**
 * Turns the rows of the editor into the rules a save sends, numbered from one.
 *
 * @param draft The rows.
 */
export function rulesOf(draft: readonly DraftRule[]): ScenarioRule[] {
  return draft.map((rule, index) => ({
    position: index + 1,
    conditionCode: rule.conditionCode,
    operator: rule.operator,
    value: Number(rule.valueText),
    actionCode: rule.actionCode,
    actionParams: { ...rule.params },
  }));
}

/**
 * Tells whether the rows hold the same rules, in the same order, as the saved ones.
 *
 * @param draft The rows.
 * @param saved The saved rules.
 */
export function sameAsSaved(draft: readonly DraftRule[], saved: readonly ScenarioRule[]): boolean {
  if (draft.length !== saved.length) {
    return false;
  }

  const ordered = [...saved].sort((left, right) => left.position - right.position);

  return draft.every((rule, index) => {
    const other = ordered[index];
    const params = { ...emptyParams, ...other.actionParams };

    return (
      rule.conditionCode === other.conditionCode &&
      rule.operator === other.operator &&
      Number(rule.valueText) === other.value &&
      rule.actionCode === other.actionCode &&
      rule.params.formationId === params.formationId &&
      rule.params.squadronId === params.squadronId &&
      rule.params.behaviorCode === params.behaviorCode &&
      rule.params.targetRuleCode === params.targetRuleCode
    );
  });
}

/**
 * Finds a condition of the references by its code.
 */
export function conditionOf(references: CombatReferences, code: string): ScenarioCondition | undefined {
  return references.scenarioConditions.find((condition) => condition.code === code);
}

/**
 * Finds an action of the references by its code.
 */
export function actionOf(references: CombatReferences, code: string): ScenarioAction | undefined {
  return references.scenarioActions.find((action) => action.code === code);
}

/**
 * A new rule: the first condition with its least value, the first comparison and the first action the rows offer.
 *
 * @param references The references.
 * @param key The key of the new row.
 */
export function newRule(references: CombatReferences, key: number): DraftRule | null {
  const condition = references.scenarioConditions[0];
  const action = references.scenarioActions[0];

  if (condition === undefined || action === undefined) {
    return null;
  }

  return {
    key,
    conditionCode: condition.code,
    operator: scenarioOperators[0],
    valueText: String(condition.min),
    actionCode: action.code,
    params: { ...emptyParams },
  };
}

/**
 * Moves a row to another place.
 *
 * @param draft The rows.
 * @param from The place of the row now.
 * @param to The place it goes to.
 */
export function moveRule(draft: readonly DraftRule[], from: number, to: number): DraftRule[] {
  if (from === to || from < 0 || to < 0 || from >= draft.length || to >= draft.length) {
    return [...draft];
  }

  const next = [...draft];
  const [moved] = next.splice(from, 1);

  next.splice(to, 0, moved);

  return next;
}

/**
 * Takes another condition for a row: the value goes back inside the bounds of the new condition.
 *
 * @param rule The row.
 * @param references The references.
 * @param conditionCode The new condition.
 */
export function withCondition(rule: DraftRule, references: CombatReferences, conditionCode: string): DraftRule {
  const condition = conditionOf(references, conditionCode);
  const value = Number(rule.valueText);
  const inside = condition !== undefined && Number.isFinite(value) && value >= condition.min && value <= condition.max;

  return {
    ...rule,
    conditionCode,
    valueText: inside || condition === undefined ? rule.valueText : String(condition.min),
  };
}

/**
 * Takes another action for a row: the parameters the new action does not need are dropped.
 *
 * @param rule The row.
 * @param references The references.
 * @param actionCode The new action.
 */
export function withAction(rule: DraftRule, references: CombatReferences, actionCode: string): DraftRule {
  const needs = actionOf(references, actionCode)?.parameters ?? [];

  return {
    ...rule,
    actionCode,
    params: {
      formationId: needs.includes('formation') ? rule.params.formationId : null,
      squadronId: needs.includes('squadron') ? rule.params.squadronId : null,
      behaviorCode: needs.includes('behavior') ? rule.params.behaviorCode : null,
      targetRuleCode: needs.includes('target_rule') ? rule.params.targetRuleCode : null,
    },
  };
}

/**
 * Tells what is wrong with a row. The server checks the same again; this only saves the player a round trip.
 *
 * @param rule The row.
 * @param references The references.
 */
export function faultsOf(rule: DraftRule, references: CombatReferences): RuleFaults {
  const faults: RuleFaults = {};
  const condition = conditionOf(references, rule.conditionCode);
  const action = actionOf(references, rule.actionCode);

  if (rule.valueText.trim() === '' || !Number.isFinite(Number(rule.valueText))) {
    faults.value = 'value_required';
  } else if (condition !== undefined && (Number(rule.valueText) < condition.min || Number(rule.valueText) > condition.max)) {
    faults.value = 'value_range';
  }

  const needs = action?.parameters ?? [];

  if (needs.includes('formation') && rule.params.formationId === null) {
    faults.formation = 'formation_required';
  }

  // A squadron may stay empty when the condition itself names the squadrons.
  if (needs.includes('squadron') && rule.params.squadronId === null && condition?.aboutSquadron !== true) {
    faults.squadron = 'squadron_required';
  }

  if (needs.includes('behavior') && rule.params.behaviorCode === null) {
    faults.behavior = 'behavior_required';
  }

  if (needs.includes('target_rule') && rule.params.targetRuleCode === null) {
    faults.target_rule = 'target_rule_required';
  }

  return faults;
}

/**
 * Counts the faults of all the rows.
 *
 * @param draft The rows.
 * @param references The references.
 */
export function faultCount(draft: readonly DraftRule[], references: CombatReferences): number {
  return draft.reduce((sum, rule) => sum + Object.keys(faultsOf(rule, references)).length, 0);
}
