import { useState } from 'react';
import { battlePhases, droneCommands, type BattleSquadron, type SquadronOrder } from '../../../../api/combatApi';
import type { CombatReference } from '../../../../api/scenarioApi';
import { useI18n } from '../../../../i18n/useI18n';
import { useTexts } from '../../../../texts/useTexts';

/**
 * What the player may do with the chosen squadron.
 */
export interface SquadronActions {
  onBehavior: (code: string) => void;
  onTargetRule: (code: string) => void;
  onClearFocus: () => void;
  onDrone: (command: string) => void;
  onRetreat: (retreat: boolean) => void;
  onClearRoute: () => void;
  onSplit: (shipIds: number[]) => void;
  onMerge: (targetSquadronId: number) => void;
}

/**
 * The orders of the chosen squadron: the behavior, the rule of the targets, the target of the focus, the drones, the retreat,
 * the route, and the split and the join of the squadrons. Every change is a draft that goes to the server after a pause.
 *
 * @param squadron The squadron.
 * @param label Its name.
 * @param order Its orders now, with the draft.
 * @param behaviors The behaviors of the references.
 * @param targetRules The rules of the targets of the references.
 * @param mates The other squadrons of the same fleet, the squadron may join.
 * @param labels The names of the squadrons.
 * @param hasCarrier Whether a ship of the squadron carries drones.
 * @param phase The phase of the battle.
 * @param disabled Whether the player may not give orders now.
 * @param busy Whether a command is on its way.
 * @param actions What the buttons do.
 */
export function SquadronPanel({
  squadron,
  label,
  order,
  behaviors,
  targetRules,
  mates,
  labels,
  hasCarrier,
  phase,
  disabled,
  busy,
  actions,
}: {
  squadron: BattleSquadron;
  label: string;
  order: SquadronOrder;
  behaviors: readonly CombatReference[];
  targetRules: readonly CombatReference[];
  mates: readonly BattleSquadron[];
  labels: ReadonlyMap<number, string>;
  hasCarrier: boolean;
  phase: string;
  disabled: boolean;
  busy: boolean;
  actions: SquadronActions;
}) {
  const { t } = useI18n();
  const { name } = useTexts();
  const [splitting, setSplitting] = useState<Set<number> | null>(null);
  const alive = squadron.ships.filter((ship) => !ship.destroyed && !ship.left);
  const canChangeSquadrons = !disabled && (phase === battlePhases.deploy || phase === battlePhases.orders);

  return (
    <section aria-label={t('combat.ordersOf', { name: label })} className="cb-card cb-orders">
      <h2 className="cb-card__title">{t('combat.ordersOf', { name: label })}</h2>

      <fieldset className="cb-group" disabled={disabled}>
        <legend className="cb-group__legend">{t('combat.behavior')}</legend>
        <div className="cb-choices">
          {behaviors.map((behavior) => (
            <button
              aria-pressed={order.behaviorCode === behavior.code}
              className="fl-filter"
              key={behavior.code}
              onClick={() => actions.onBehavior(behavior.code)}
              type="button"
            >
              {name(behavior.nameKey, behavior.code)}
            </button>
          ))}
        </div>
      </fieldset>

      <label className="cb-group">
        <span className="cb-group__legend">{t('combat.targetRule')}</span>
        <select className="cb-select" disabled={disabled} onChange={(event) => actions.onTargetRule(event.target.value)} value={order.targetRuleCode ?? ''}>
          {targetRules.map((rule) => (
            <option key={rule.code} value={rule.code}>
              {name(rule.nameKey, rule.code)}
            </option>
          ))}
        </select>
      </label>

      <div className="cb-group">
        <span className="cb-group__legend">{t('combat.focus')}</span>
        <div className="cb-row">
          <span className="cb-row__text">{order.focusShipId === null ? t('combat.focusNone') : t('combat.enemyShip', { id: order.focusShipId })}</span>
          {order.focusShipId === null ? null : (
            <button className="btn fl-btn fl-btn--small" disabled={disabled} onClick={actions.onClearFocus} type="button">
              {t('combat.focusClear')}
            </button>
          )}
        </div>
        <p className="fl-note">{t('combat.focusHint')}</p>
      </div>

      <div className="cb-group">
        <span className="cb-group__legend">{t('combat.drones')}</span>
        <div className="cb-row">
          <button
            aria-pressed={order.droneCommand === droneCommands.launch}
            className="fl-filter"
            disabled={disabled || !hasCarrier}
            onClick={() => actions.onDrone(droneCommands.launch)}
            type="button"
          >
            {t('combat.droneLaunch')}
          </button>
          <button
            aria-pressed={order.droneCommand === droneCommands.recall}
            className="fl-filter"
            disabled={disabled || !hasCarrier}
            onClick={() => actions.onDrone(droneCommands.recall)}
            type="button"
          >
            {t('combat.droneRecall')}
          </button>
        </div>
        {hasCarrier ? null : <p className="fl-note">{t('combat.droneCarriersOnly')}</p>}
      </div>

      <div className="cb-row cb-row--wrap">
        <button
          aria-pressed={order.retreat}
          className={order.retreat ? 'btn fl-btn fl-btn--small fl-btn--danger' : 'btn fl-btn fl-btn--small'}
          disabled={disabled}
          onClick={() => actions.onRetreat(!order.retreat)}
          type="button"
        >
          {t('combat.retreat')}
        </button>
        <button className="btn fl-btn fl-btn--small" disabled={disabled || (order.route ?? []).length === 0} onClick={actions.onClearRoute} type="button">
          {t('combat.routeClear')}
        </button>
        <button className="btn fl-btn fl-btn--small" disabled={!canChangeSquadrons || busy || alive.length < 2} onClick={() => setSplitting(splitting === null ? new Set() : null)} type="button">
          {t('combat.split')}
        </button>
      </div>

      {splitting === null ? null : (
        <fieldset className="cb-group">
          <legend className="cb-group__legend">{t('combat.splitPick')}</legend>
          <div className="cb-choices">
            {alive.map((ship) => (
              <label className="cb-layers__item" key={ship.id}>
                <input
                  checked={splitting.has(ship.id)}
                  onChange={(event) => {
                    const next = new Set(splitting);

                    if (event.target.checked) {
                      next.add(ship.id);
                    } else {
                      next.delete(ship.id);
                    }

                    setSplitting(next);
                  }}
                  type="checkbox"
                />
                {t('combat.ship', { id: ship.id })}
              </label>
            ))}
          </div>
          <button
            className="btn btn--primary fl-btn--small"
            disabled={busy || splitting.size === 0 || splitting.size >= alive.length}
            onClick={() => {
              actions.onSplit([...splitting]);
              setSplitting(null);
            }}
            type="button"
          >
            {t('combat.splitConfirm')}
          </button>
        </fieldset>
      )}

      {mates.length > 0 ? (
        <label className="cb-group">
          <span className="cb-group__legend">{t('combat.merge')}</span>
          <select
            className="cb-select"
            disabled={!canChangeSquadrons || busy}
            onChange={(event) => {
              if (event.target.value !== '') {
                actions.onMerge(Number(event.target.value));
              }
            }}
            value=""
          >
            <option value="">{t('combat.mergePick')}</option>
            {mates.map((mate) => (
              <option key={mate.id} value={mate.id}>
                {labels.get(mate.id)}
              </option>
            ))}
          </select>
        </label>
      ) : null}

      <p className="fl-note">{t('combat.ordersKept')}</p>
    </section>
  );
}
