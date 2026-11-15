import type { DragEvent, KeyboardEvent } from 'react';
import type { CombatReferences } from '../../../../api/scenarioApi';
import { GameIcon } from '../../../../components/GameIcon';
import { useI18n } from '../../../../i18n/useI18n';
import type { MessageKey } from '../../../../i18n/uk';
import { useTexts } from '../../../../texts/useTexts';
import { ruleSentence } from './ruleSentence';
import {
  actionOf,
  conditionOf,
  deployPhase,
  faultsOf,
  scenarioOperators,
  withAction,
  withCondition,
  type DraftRule,
  type RuleFault,
  type SquadronChoice,
} from './scenarioDraft';

/**
 * How a row of the list is moved: dragged by the handle or by the arrow keys.
 */
export interface RuleMoves {
  dragging: boolean;
  onDragStart: (event: DragEvent<HTMLElement>) => void;
  onDragEnd: () => void;
  onDragEnter: () => void;
  onMove: (delta: number) => void;
}

/**
 * A row of the editor: the condition, the comparison and the value, then the action with the parameters it needs,
 * and under them the rule as a sentence. The faults of the fields show when the row is first changed or a save was tried.
 *
 * @param rule The row.
 * @param index The place of the row in the list, from zero.
 * @param references The references.
 * @param squadrons The squadrons of the formations of the fleet.
 * @param formations The formations of the fleet by id.
 * @param showFaults Whether the faults are shown.
 * @param moves How the row is moved.
 * @param onChange Takes the changed row.
 * @param onRemove Removes the row.
 */
export function RuleRow({
  rule,
  index,
  references,
  squadrons,
  formations,
  showFaults,
  moves,
  onChange,
  onRemove,
}: {
  rule: DraftRule;
  index: number;
  references: CombatReferences;
  squadrons: readonly SquadronChoice[];
  formations: ReadonlyMap<number, string>;
  showFaults: boolean;
  moves: RuleMoves;
  onChange: (rule: DraftRule) => void;
  onRemove: () => void;
}) {
  const { t, language } = useI18n();
  const { name } = useTexts();
  const number = index + 1;
  const id = `scenario-rule-${rule.key}`;
  const condition = conditionOf(references, rule.conditionCode);
  const action = actionOf(references, rule.actionCode);
  const faults = faultsOf(rule, references);
  const needs = action?.parameters ?? [];
  const faultText = (fault: RuleFault | undefined) =>
    fault === undefined || !showFaults
      ? null
      : t(`scenario.fault.${fault}` as MessageKey, { min: condition?.min ?? 0, max: condition?.max ?? 0 });
  const set = (patch: Partial<DraftRule>) => onChange({ ...rule, ...patch });
  const setParams = (patch: Partial<DraftRule['params']>) => onChange({ ...rule, params: { ...rule.params, ...patch } });

  const onHandleKey = (event: KeyboardEvent<HTMLButtonElement>) => {
    if (event.key === 'ArrowUp') {
      event.preventDefault();
      moves.onMove(-1);
    } else if (event.key === 'ArrowDown') {
      event.preventDefault();
      moves.onMove(1);
    }
  };

  const formationGroups = [...new Set(squadrons.map((squadron) => squadron.formationId))];
  const unit = condition === undefined ? '' : t(`scenario.unit.${condition.unit}` as MessageKey);

  return (
    <li
      aria-label={t('scenario.ruleN', { number })}
      className={`fl-rule${moves.dragging ? ' fl-rule--moving' : ''}`}
      data-testid="scenario-rule"
      onDragEnter={moves.onDragEnter}
    >
      <div className="fl-rule__head">
        <button
          aria-label={t('scenario.move', { number })}
          className="fl-iconbtn fl-rule__handle"
          draggable
          onDragEnd={moves.onDragEnd}
          onDragStart={moves.onDragStart}
          onKeyDown={onHandleKey}
          title={t('scenario.moveHint')}
          type="button"
        >
          <GameIcon name="more" />
        </button>
        <span aria-hidden="true" className="fl-rule__number">
          {number}
        </span>
        <span className="fl-rule__title">{moves.dragging ? t('scenario.moving') : t('scenario.ruleN', { number })}</span>
        {action?.phase === deployPhase ? <span className="fl-chip">{t('scenario.deployOnly')}</span> : null}
        <button aria-label={t('scenario.removeRule', { number })} className="btn fl-btn fl-btn--small fl-btn--danger" onClick={onRemove} title={t('scenario.remove')} type="button">
          <GameIcon name="trash" size={16} />
          {t('scenario.remove')}
        </button>
      </div>

      <div className="fl-rule__fields">
        <div className="fl-field">
          <label className="fl-label" htmlFor={`${id}-condition`}>
            {t('scenario.condition')}
          </label>
          <select
            className="fl-input"
            id={`${id}-condition`}
            onChange={(event) => onChange(withCondition(rule, references, event.target.value))}
            value={rule.conditionCode}
          >
            {references.scenarioConditions.map((option) => (
              <option key={option.code} value={option.code}>
                {name(option.nameKey, option.code)}
              </option>
            ))}
          </select>
        </div>

        <div className="fl-field">
          <label className="fl-label" htmlFor={`${id}-operator`}>
            {t('scenario.operator')}
          </label>
          <select className="fl-input fl-input--short" id={`${id}-operator`} onChange={(event) => set({ operator: event.target.value })} value={rule.operator}>
            {scenarioOperators.map((operator) => (
              <option key={operator} value={operator}>
                {operator}
              </option>
            ))}
          </select>
        </div>

        <div className="fl-field">
          <label className="fl-label" htmlFor={`${id}-value`}>
            {t('scenario.value', { unit })}
          </label>
          <input
            aria-invalid={faultText(faults.value) !== null}
            className="fl-input fl-input--short"
            id={`${id}-value`}
            inputMode="decimal"
            onChange={(event) => set({ valueText: event.target.value })}
            type="number"
            value={rule.valueText}
          />
          {faultText(faults.value) !== null ? <span className="fl-fault">{faultText(faults.value)}</span> : null}
        </div>

        <span aria-hidden="true" className="fl-rule__then">
          {t('scenario.then')}
        </span>

        <div className="fl-field">
          <label className="fl-label" htmlFor={`${id}-action`}>
            {t('scenario.action')}
          </label>
          <select className="fl-input" id={`${id}-action`} onChange={(event) => onChange(withAction(rule, references, event.target.value))} value={rule.actionCode}>
            {references.scenarioActions.map((option) => (
              <option key={option.code} value={option.code}>
                {name(option.nameKey, option.code)}
              </option>
            ))}
          </select>
        </div>

        {needs.includes('formation') ? (
          <div className="fl-field">
            <label className="fl-label" htmlFor={`${id}-formation`}>
              {t('scenario.param.formation')}
            </label>
            <select
              aria-invalid={faultText(faults.formation) !== null}
              className="fl-input"
              id={`${id}-formation`}
              onChange={(event) => setParams({ formationId: event.target.value === '' ? null : Number(event.target.value) })}
              value={rule.params.formationId ?? ''}
            >
              <option value="">{t('scenario.choose')}</option>
              {[...formations].map(([formationId, label]) => (
                <option key={formationId} value={formationId}>
                  {label}
                </option>
              ))}
            </select>
            {faultText(faults.formation) !== null ? <span className="fl-fault">{faultText(faults.formation)}</span> : null}
          </div>
        ) : null}

        {needs.includes('squadron') ? (
          <div className="fl-field">
            <label className="fl-label" htmlFor={`${id}-squadron`}>
              {t('scenario.param.squadron')}
            </label>
            <select
              aria-invalid={faultText(faults.squadron) !== null}
              className="fl-input"
              id={`${id}-squadron`}
              onChange={(event) => setParams({ squadronId: event.target.value === '' ? null : Number(event.target.value) })}
              value={rule.params.squadronId ?? ''}
            >
              <option value="">{condition?.aboutSquadron === true ? t('scenario.squadronAny') : t('scenario.choose')}</option>
              {formationGroups.map((formationId) => (
                <optgroup key={formationId} label={squadrons.find((entry) => entry.formationId === formationId)?.formationLabel}>
                  {squadrons
                    .filter((entry) => entry.formationId === formationId)
                    .map((entry) => (
                      <option key={entry.id} value={entry.id}>
                        {entry.label}
                      </option>
                    ))}
                </optgroup>
              ))}
            </select>
            {faultText(faults.squadron) !== null ? <span className="fl-fault">{faultText(faults.squadron)}</span> : null}
          </div>
        ) : null}

        {needs.includes('behavior') ? (
          <div className="fl-field">
            <label className="fl-label" htmlFor={`${id}-behavior`}>
              {t('scenario.param.behavior')}
            </label>
            <select
              aria-invalid={faultText(faults.behavior) !== null}
              className="fl-input"
              id={`${id}-behavior`}
              onChange={(event) => setParams({ behaviorCode: event.target.value === '' ? null : event.target.value })}
              value={rule.params.behaviorCode ?? ''}
            >
              <option value="">{t('scenario.choose')}</option>
              {references.behaviors.map((option) => (
                <option key={option.code} value={option.code}>
                  {name(option.nameKey, option.code)}
                </option>
              ))}
            </select>
            {faultText(faults.behavior) !== null ? <span className="fl-fault">{faultText(faults.behavior)}</span> : null}
          </div>
        ) : null}

        {needs.includes('target_rule') ? (
          <div className="fl-field">
            <label className="fl-label" htmlFor={`${id}-target-rule`}>
              {t('scenario.param.target_rule')}
            </label>
            <select
              aria-invalid={faultText(faults.target_rule) !== null}
              className="fl-input"
              id={`${id}-target-rule`}
              onChange={(event) => setParams({ targetRuleCode: event.target.value === '' ? null : event.target.value })}
              value={rule.params.targetRuleCode ?? ''}
            >
              <option value="">{t('scenario.choose')}</option>
              {references.targetRules.map((option) => (
                <option key={option.code} value={option.code}>
                  {name(option.nameKey, option.code)}
                </option>
              ))}
            </select>
            {faultText(faults.target_rule) !== null ? <span className="fl-fault">{faultText(faults.target_rule)}</span> : null}
          </div>
        ) : null}
      </div>

      <p className="fl-rule__sentence">{ruleSentence(rule, references, squadrons, formations, { t, name, language })}</p>
    </li>
  );
}
