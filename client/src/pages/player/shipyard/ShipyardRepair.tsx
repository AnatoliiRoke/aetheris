import type { FinishedShip } from '../../../api/fleetApi';
import { useI18n } from '../../../i18n/useI18n';
import { useTexts } from '../../../texts/useTexts';
import { formatDuration, formatNumber, reasonText } from '../planetText';

/**
 * The damaged ships of the body with what their repair takes (task 00066): the hull left, the cost, the time and the
 * whole parts the storage must give. A repair is a record of the shipyard queue, so the button only queues it.
 *
 * @param ships The finished ships of the body.
 * @param busy Whether a command is under way.
 * @param hasYard Whether the body has a shipyard.
 * @param multiplier The multiplier of the game clock, so the time is the time the player waits.
 * @param onRepair Queues the repair of a ship.
 */
export function ShipyardRepair({
  ships,
  busy,
  hasYard,
  multiplier,
  onRepair,
}: {
  ships: readonly FinishedShip[];
  busy: boolean;
  hasYard: boolean;
  multiplier: number;
  onRepair: (shipId: number) => void;
}) {
  const { t, language } = useI18n();
  const { text, name } = useTexts();
  const damaged = ships.filter((ship) => ship.damaged === true);

  if (damaged.length === 0) {
    return null;
  }

  return (
    <section aria-labelledby="shipyard-repair" className="panel">
      <div className="panel__head">
        <h2 className="panel__title" id="shipyard-repair">
          {t('shipyard.repairTitle')}
        </h2>
      </div>
      <p className="sh-note">{t('shipyard.repairLead')}</p>
      <ul className="sh-projects">
        {damaged.map((ship) => {
          const estimate = ship.repairEstimate ?? null;
          const inFleet = (ship.fleetId ?? null) !== null;
          const reason = ship.underRepair === true ? null : inFleet ? t('shipyard.inFleet') : estimate?.canRepair === false && estimate.reasonCode ? reasonText(language, estimate.reasonCode) : null;

          return (
            <li className="sh-project" key={ship.id}>
              <span className="sh-project__text">
                <span className="sh-project__name">{ship.name}</span>
                <span className="sh-project__sub">{text(ship.hullNameKey) ?? ship.hullNameKey}</span>
              </span>
              {estimate !== null ? (
                <span className="sh-project__facts">
                  <span>{t('shipyard.repairTime', { time: formatDuration(language, estimate.durationSeconds / multiplier) })}</span>
                  <span>
                    {t('shipyard.repairCosts', {
                      costs: estimate.costs.map((cost) => `${name(cost.nameKey)} ${formatNumber(cost.amount, language)}`).join(', ') || '—',
                    })}
                  </span>
                  {estimate.parts.length > 0 ? (
                    <span>
                      {t('shipyard.repairParts', {
                        parts: estimate.parts.map((part) => `${name(part.nameKey)} ${formatNumber(part.available, language)}/${formatNumber(part.quantity, language)}`).join(', '),
                      })}
                    </span>
                  ) : null}
                </span>
              ) : null}
              <span className="sh-project__actions">
                {ship.underRepair === true ? (
                  <span className="sh-note">{t('shipyard.repairing')}</span>
                ) : (
                  <button
                    aria-label={t('shipyard.repairLabel', { name: ship.name })}
                    className="btn btn--ghost"
                    disabled={busy || !hasYard || inFleet || estimate === null || !estimate.canRepair}
                    onClick={() => onRepair(ship.id)}
                    title={reason ?? undefined}
                    type="button"
                  >
                    {t('shipyard.repair')}
                  </button>
                )}
              </span>
            </li>
          );
        })}
      </ul>
    </section>
  );
}
