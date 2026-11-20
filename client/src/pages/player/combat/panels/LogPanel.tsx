import type { MessageKey } from '../../../../i18n/uk';
import { useI18n } from '../../../../i18n/useI18n';
import { useTexts } from '../../../../texts/useTexts';
import type { LogEntry } from '../model/log';
import { shipText, squadronText, type ActorWords } from '../model/logActor';

/**
 * The log of the cycle that is shown: a line for every event the side saw.
 *
 * @param entries The lines.
 * @param cycle The cycle the log belongs to, from one, or `null` when no cycle is counted yet.
 * @param losses How many own ships the cycle cost.
 */
export function LogPanel({ entries, cycle, losses }: { entries: readonly LogEntry[]; cycle: number | null; losses: number }) {
  const { t } = useI18n();
  const { name } = useTexts();
  const words: ActorWords = {
    name,
    ownSquadron: (number) => t('fleets.squadronN', { number }),
    enemySquadron: (number) => t('combat.log.enemySquadron', { number }),
    enemyShip: (className) => (className === null ? t('combat.log.enemyShip') : t('combat.log.enemyShipOf', { class: className })),
    unknownShip: (shipId) => t('combat.log.shipNumber', { ship: shipId }),
    unknownSquadron: () => t('combat.log.someSquadron'),
    join: (ship, squadron) => t('combat.log.join', { ship, squadron }),
  };

  return (
    <section aria-label={t('combat.log')} className="cb-card">
      <h2 className="cb-card__title">
        {t('combat.log')}{' '}
        <span className="cb-card__count">{cycle === null ? t('combat.logEmpty') : t('combat.logSummary', { cycle, events: entries.length, lost: losses })}</span>
      </h2>
      {entries.length === 0 ? null : (
        <ol className="cb-log">
          {entries.map((entry, index) => (
            <li className="cb-log__line" key={`${entry.tick}-${entry.shipId}-${index}`}>
              <span className="cb-log__tick">{t('combat.logTick', { tick: entry.tick })}</span>
              <span>
                {t(entry.key as MessageKey, {
                  who: shipText(entry.ship, entry.shipId, words),
                  from: squadronText(entry.from, words),
                  to: squadronText(entry.to, words),
                  module: entry.moduleNameKey === null ? t('combat.log.someModule') : name(entry.moduleNameKey),
                  shots: entry.shots,
                  hits: entry.hits,
                })}
              </span>
            </li>
          ))}
        </ol>
      )}
    </section>
  );
}
