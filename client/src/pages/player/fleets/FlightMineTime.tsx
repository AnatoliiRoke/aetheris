import type { MineOrderEstimate } from '../../../api/fleetApi';
import { useI18n } from '../../../i18n/useI18n';
import { formatNumber } from '../planetText';

/**
 * The time of the extraction of a fleet (task 00054).
 *
 * The order of extraction names no place: the player gives only the time the fleet works for, and the
 * fleet takes from the place where it stands when the order begins. The one-line hint under the
 * field says so.
 *
 * @param id The identifier of the order; the fields of the order are named after it.
 * @param durationMinutes The time the player asked for, in minutes.
 * @param onChange Answers the new time of the order.
 * @param estimate What the server foresees the holds carry when the order is over, or `null` while it is counted.
 * @param estimateFailed Whether the server could not count the forecast.
 */
export function FlightMineTime({
  id,
  durationMinutes,
  onChange,
  estimate = null,
  estimateFailed = false,
}: {
  id: string;
  durationMinutes: string;
  onChange: (durationMinutes: string) => void;
  estimate?: MineOrderEstimate | null;
  estimateFailed?: boolean;
}) {
  const { t, language } = useI18n();

  return (
    <>
      <div className="pl-order__row">
        <label className="fl-label" htmlFor={`plan-order-mine-duration-${id}`}>
          {t('plan.mineDuration')}
        </label>
        <input
          autoComplete="off"
          className="fl-input"
          id={`plan-order-mine-duration-${id}`}
          inputMode="numeric"
          min={0}
          onChange={(event) => onChange(event.target.value)}
          type="number"
          value={durationMinutes}
        />
      </div>

      <p className="fl-note">{t('plan.mineHint')}</p>

      {estimate !== null && estimate.noteCode === null ? (
        <div className="pl-order__row" title={t('plan.mineExpectedHint')}>
          <span className="fl-label">{t('plan.mineExpected')}</span>
          <span className="pl-order__time num">{`~${formatNumber(estimate.resourcesInHold, language)}`}</span>
        </div>
      ) : null}
      {estimate !== null && estimate.noteCode === null && estimate.holdFull ? <p className="fl-note">{t('plan.mineHoldFull')}</p> : null}
      {estimate !== null && estimate.noteCode !== null ? <p className="fl-note">{t(`plan.mineNote.${estimate.noteCode}` as never)}</p> : null}
      {estimate === null && estimateFailed ? <p className="fl-note">{t('plan.mineEstimateFailed')}</p> : null}
    </>
  );
}
