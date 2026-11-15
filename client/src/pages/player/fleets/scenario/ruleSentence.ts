import type { CombatReferences } from '../../../../api/scenarioApi';
import type { MessageKey } from '../../../../i18n/uk';
import { actionOf, conditionOf, operatorTextKeys, type DraftRule, type SquadronChoice } from './scenarioDraft';

/**
 * The tools a sentence of a rule is written with: the texts of the interface and of the game data.
 */
export interface SentenceTools {
  t: (key: MessageKey, params?: Record<string, string | number>) => string;
  name: (key: string | null | undefined, fallback?: string) => string;
  language: string;
}

/**
 * The units that are written as a sign after the value.
 */
const shortUnits: ReadonlySet<string> = new Set(['ratio', 'percent']);

/**
 * Writes a rule in one sentence of the player's language: «If the share of own losses is more than 50% — retreat
 * with the whole fleet.» Every name comes from the texts of the game data; only the join words are texts of the interface.
 *
 * @param rule The row.
 * @param references The references.
 * @param squadrons The squadrons of the formations of the fleet, to name the one the rule points at.
 * @param formations The formations of the fleet by id.
 * @param tools The texts.
 */
export function ruleSentence(
  rule: DraftRule,
  references: CombatReferences,
  squadrons: readonly SquadronChoice[],
  formations: ReadonlyMap<number, string>,
  tools: SentenceTools,
): string {
  const { t, name, language } = tools;
  const condition = conditionOf(references, rule.conditionCode);
  const action = actionOf(references, rule.actionCode);
  const operatorKey = operatorTextKeys[rule.operator as keyof typeof operatorTextKeys];
  const conditionName = lowerFirst(withoutUnit(name(condition?.nameKey, rule.conditionCode)), language);
  // Only a ratio and a share have a sign after the number; a cycle and a flag are plain numbers.
  const unit = condition === undefined || !shortUnits.has(condition.unit) ? '' : t(`scenario.unitShort.${condition.unit}` as MessageKey);
  const actionName = lowerFirst(name(action?.nameKey, rule.actionCode), language);
  const parts: string[] = [];

  for (const parameter of action?.parameters ?? []) {
    if (parameter === 'formation' && rule.params.formationId !== null) {
      parts.push(`«${formations.get(rule.params.formationId) ?? ''}»`);
    } else if (parameter === 'squadron') {
      const squadron = squadrons.find((entry) => entry.id === rule.params.squadronId);

      parts.push(squadron === undefined ? t('scenario.sentenceSquadrons') : `«${squadron.label}»`);
    } else if (parameter === 'behavior' && rule.params.behaviorCode !== null) {
      parts.push(lowerFirst(name(references.behaviors.find((entry) => entry.code === rule.params.behaviorCode)?.nameKey, rule.params.behaviorCode), language));
    } else if (parameter === 'target_rule' && rule.params.targetRuleCode !== null) {
      parts.push(lowerFirst(name(references.targetRules.find((entry) => entry.code === rule.params.targetRuleCode)?.nameKey, rule.params.targetRuleCode), language));
    }
  }

  return t('scenario.sentence', {
    condition: conditionName,
    operator: operatorKey === undefined ? rule.operator : t(operatorKey),
    value: `${rule.valueText}${unit}`,
    action: parts.length === 0 ? actionName : t('scenario.sentenceWith', { action: actionName, parameter: parts.join(', ') }),
  });
}

/**
 * Drops the unit a name of a condition ends with after a comma («Own losses, %»): the sentence writes the unit after the value.
 */
function withoutUnit(text: string): string {
  return text.replace(/,\s*\S{1,3}$/, '');
}

/**
 * Makes the first letter of a name small so it fits into a sentence.
 */
function lowerFirst(text: string, language: string): string {
  return text.length === 0 ? text : text.charAt(0).toLocaleLowerCase(language) + text.slice(1);
}
