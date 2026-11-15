import type { MessageKey } from '../../../../i18n/uk';
import { useI18n } from '../../../../i18n/useI18n';
import type { LogEntry } from '../model/log';

/**
 * The log of the cycle that is shown: a line for every event the side saw.
 *
 * @param entries The lines.
 * @param cycle The cycle the log belongs to, from one, or `null` when no cycle is counted yet.
 * @param losses How many own ships the cycle cost.
 */
export function LogPanel({ entries, cycle, losses }: { entries: readonly LogEntry[]; cycle: number | null; losses: number }) {
  const { t } = useI18n();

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
              <span>{t(entry.key as MessageKey, { ship: entry.shipId, shots: entry.shots, hits: entry.hits })}</span>
            </li>
          ))}
        </ol>
      )}
    </section>
  );
}
