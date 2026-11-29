import type { OrderTimeEstimate } from '../../../api/fleetApi';
import { useI18n } from '../../../i18n/useI18n';
import { formatDuration } from '../planetText';

/**
 * The time of the flight of a fleet to the target of an order (task 00053): the time with an empty
 * hold and the time with a full one, and the time with the cargo the fleet carries when it differs.
 *
 * The time is counted by the server: the distance comes from the world and the speed from the ships
 * of the fleet, so the window shows the same time the fleet will take. The window of the plan asks for
 * the times of all its flights in one request and gives every order its own answer; this block only
 * shows it.
 *
 * @param estimate The time of the flight, or `null` while it is counted or when the target is not named whole.
 * @param failed Whether the server could not count the times of the plan.
 */
export function FlightPlanTime({ estimate, failed = false }: { estimate: OrderTimeEstimate | null; failed?: boolean }) {
  const { t, language } = useI18n();

  // The window never hides the time without a word: when the server did not answer, it says so.
  if (estimate === null) {
    return failed ? <p className="fl-note">{t('plan.flightTimeFailed')}</p> : null;
  }

  if (!estimate.canFly) {
    return <p className="fl-note">{t('plan.noDrive')}</p>;
  }

  return (
    <>
      <div className="pl-order__row">
        <span className="fl-label">{t('plan.flightTime')}</span>
        <span className="pl-order__time">
          {t('plan.flightTimeRange', {
            from: formatDuration(language, estimate.emptySeconds),
            to: formatDuration(language, estimate.fullSeconds),
          })}
        </span>
      </div>
      {estimate.currentSeconds !== estimate.emptySeconds ? (
        <div className="pl-order__row">
          <span className="fl-label">{t('plan.flightTimeCurrent')}</span>
          <span className="pl-order__time">{formatDuration(language, estimate.currentSeconds)}</span>
        </div>
      ) : null}
    </>
  );
}
