import { trainingConfig } from '../../../config/training';
import type { CombatReference } from '../../../api/scenarioApi';
import type { TrainingDesign } from '../../../api/trainingApi';
import { useI18n } from '../../../i18n/useI18n';
import { useTexts } from '../../../texts/useTexts';
import { DeploymentMap } from '../fleets/DeploymentMap';
import type { DraftSquadron } from '../fleets/formationDraft';
import { setSquadronShips, shareStocks, totalOf, withShare, type HoldStock, type ShipCounts, type SquadronDraft } from './trainingDraft';

/**
 * The formation of the player: the squadrons with their name, behavior, rule of the targets, place in the zone and the number of ships
 * of every design. With no squadrons made by the player all the ships stand in one squadron.
 *
 * @param squadrons The squadrons the player made, or `null` for one squadron.
 * @param designs The designs of the ships the player has chosen.
 * @param totals The ships of the player by design.
 * @param behaviors The behaviors.
 * @param targetRules The rules of the targets.
 * @param squadronMax The most squadrons a formation may have.
 * @param stocks The stocks of the common hold that can be shared out, with their names.
 * @param onChange Called with the new squadrons, or `null` to go back to one squadron.
 * @param onAdd Called to make one more squadron.
 * @param onRemove Called with the key of a squadron to remove.
 */
export function SquadronEditor({
  squadrons,
  designs,
  totals,
  behaviors,
  targetRules,
  squadronMax,
  stocks,
  onChange,
  onAdd,
  onRemove,
}: {
  squadrons: readonly SquadronDraft[] | null;
  designs: readonly TrainingDesign[];
  totals: ShipCounts;
  behaviors: readonly CombatReference[];
  targetRules: readonly CombatReference[];
  squadronMax: number;
  stocks: readonly (HoldStock & { label: string })[];
  onChange: (squadrons: readonly SquadronDraft[] | null) => void;
  onAdd: () => void;
  onRemove: (key: number) => void;
}) {
  const { t } = useI18n();
  const { name } = useTexts();
  const chosen = designs.filter((design) => (totals[design.designId] ?? 0) > 0);

  if (squadrons === null) {
    return (
      <div className="tr-squadrons">
        <p className="fl-note">{t('training.squadronsDefault')}</p>
        <button className="btn fl-btn fl-btn--small" disabled={totalOf(totals) === 0} onClick={onAdd} type="button">
          {t('training.squadronsSplit')}
        </button>
      </div>
    );
  }

  const patch = (key: number, change: Partial<SquadronDraft>) =>
    onChange(squadrons.map((squadron) => (squadron.key === key ? { ...squadron, ...change } : squadron)));
  // The map of the fleets screen draws squadrons by their places; the ships are not drawn on it.
  const places: DraftSquadron[] = squadrons.map((squadron) => ({
    key: squadron.key,
    name: squadron.name,
    behaviorCode: squadron.behaviorCode,
    targetRuleCode: squadron.targetRuleCode,
    deployX: squadron.deployX,
    deployY: squadron.deployY,
    shipIds: [],
    holdShares: [],
  }));
  const percent = trainingConfig.percentScale;
  const unit = (value: string) => Math.min(1, Math.max(0, Number.isFinite(Number(value)) ? Number(value) : 0));

  return (
    <div className="tr-squadrons">
      <DeploymentMap onPlace={(key, deployX, deployY) => patch(key, { deployX: unit(String(deployX)), deployY: unit(String(deployY)) })} squadrons={places} />
      <p className="fl-note">{t('training.squadronsHint')}</p>

      {squadrons.map((squadron, index) => (
        <fieldset className="fl-squadron" key={squadron.key}>
          <legend>{t('fleets.squadronN', { number: index + 1 })}</legend>

          <div className="fl-field">
            <label className="fl-label" htmlFor={`tr-squadron-name-${squadron.key}`}>
              {t('fleets.squadronName')}
            </label>
            <input
              autoComplete="off"
              className="fl-input"
              id={`tr-squadron-name-${squadron.key}`}
              maxLength={trainingConfig.nameMax}
              onChange={(event) => patch(squadron.key, { name: event.target.value })}
              placeholder={t('fleets.squadronN', { number: index + 1 })}
              value={squadron.name}
            />
          </div>

          <div className="fl-field">
            <label className="fl-label" htmlFor={`tr-squadron-behavior-${squadron.key}`}>
              {t('fleets.squadronBehavior')}
            </label>
            <select
              className="fl-input"
              id={`tr-squadron-behavior-${squadron.key}`}
              onChange={(event) => patch(squadron.key, { behaviorCode: event.target.value })}
              value={squadron.behaviorCode}
            >
              {behaviors.map((option) => (
                <option key={option.code} value={option.code}>
                  {name(option.nameKey, option.code)}
                </option>
              ))}
            </select>
          </div>

          <div className="fl-field">
            <label className="fl-label" htmlFor={`tr-squadron-rule-${squadron.key}`}>
              {t('fleets.squadronRule')}
            </label>
            <select
              className="fl-input"
              id={`tr-squadron-rule-${squadron.key}`}
              onChange={(event) => patch(squadron.key, { targetRuleCode: event.target.value })}
              value={squadron.targetRuleCode}
            >
              {targetRules.map((option) => (
                <option key={option.code} value={option.code}>
                  {name(option.nameKey, option.code)}
                </option>
              ))}
            </select>
          </div>

          <div className="fl-row fl-row--wrap">
            <label className="fl-label" htmlFor={`tr-squadron-x-${squadron.key}`}>
              {t('fleets.squadronDeployX')}
            </label>
            <input
              className="fl-input fl-input--short"
              id={`tr-squadron-x-${squadron.key}`}
              max={1}
              min={0}
              onChange={(event) => patch(squadron.key, { deployX: unit(event.target.value) })}
              step={trainingConfig.placeStep}
              type="number"
              value={squadron.deployX}
            />
            <label className="fl-label" htmlFor={`tr-squadron-y-${squadron.key}`}>
              {t('fleets.squadronDeployY')}
            </label>
            <input
              className="fl-input fl-input--short"
              id={`tr-squadron-y-${squadron.key}`}
              max={1}
              min={0}
              onChange={(event) => patch(squadron.key, { deployY: unit(event.target.value) })}
              step={trainingConfig.placeStep}
              type="number"
              value={squadron.deployY}
            />
          </div>

          <ul aria-label={t('fleets.squadronShips')} className="tr-designs">
            {chosen.map((design) => (
              <li className="tr-design" key={design.designId}>
                <label className="tr-design__name" htmlFor={`tr-squadron-${squadron.key}-${design.designId}`}>
                  {design.name}
                </label>
                <span className="fl-note">{t('training.ofTotal', { total: totals[design.designId] ?? 0 })}</span>
                <input
                  className="fl-input fl-input--short"
                  id={`tr-squadron-${squadron.key}-${design.designId}`}
                  inputMode="numeric"
                  max={totals[design.designId] ?? 0}
                  min={0}
                  onChange={(event) => onChange(setSquadronShips(squadrons, design.designId, squadron.key, Number(event.target.value), totals))}
                  type="number"
                  value={squadron.ships[design.designId] ?? 0}
                />
              </li>
            ))}
          </ul>

          {stocks.length > 0 ? (
            <div className="fl-field">
              <span className="fl-label">{t('fleets.squadronHold')}</span>
              {stocks.map((stock) => (
                <div className="fl-row fl-row--wrap" key={`${stock.kind}:${stock.partTypeId}`}>
                  <label className="fl-label" htmlFor={`tr-share-${squadron.key}-${stock.kind}-${stock.partTypeId}`}>
                    {stock.label}
                  </label>
                  <input
                    className="fl-input fl-input--short"
                    id={`tr-share-${squadron.key}-${stock.kind}-${stock.partTypeId}`}
                    max={percent}
                    min={0}
                    onChange={(event) => onChange(withShare(squadrons, squadron.key, stock, unit(String(Number(event.target.value) / percent))))}
                    step={trainingConfig.shareStep}
                    type="number"
                    value={Math.round((squadron.holdShares.find((share) => share.kind === stock.kind && share.partTypeId === stock.partTypeId)?.share ?? 0) * percent)}
                  />
                  <span>%</span>
                </div>
              ))}
            </div>
          ) : null}

          <div className="fl-row fl-row--wrap">
            <button
              aria-label={t('training.squadronRemove', { number: index + 1 })}
              className="btn fl-btn fl-btn--small fl-btn--danger"
              disabled={squadrons.length === 0}
              onClick={() => onRemove(squadron.key)}
              type="button"
            >
              {t('training.squadronRemoveShort')}
            </button>
          </div>
        </fieldset>
      ))}

      {stocks.length > 0 ? (
        <div className="fl-field">
          <p className="fl-note">{t('training.shareHint')}</p>
          <button className="btn fl-btn fl-btn--small" onClick={() => onChange(shareStocks(squadrons, designs, stocks))} type="button">
            {t('training.shareAuto')}
          </button>
        </div>
      ) : null}

      <div className="fl-row fl-row--wrap">
        <button className="btn fl-btn fl-btn--small" disabled={squadrons.length >= squadronMax} onClick={onAdd} type="button">
          {t('fleets.squadronAdd')}
        </button>
        <button className="btn fl-btn fl-btn--small" onClick={() => onChange(null)} type="button">
          {t('training.squadronsOne')}
        </button>
      </div>
    </div>
  );
}
