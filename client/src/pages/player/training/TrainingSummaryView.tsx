import type { TrainingSummary, TrainingSummaryLine } from '../../../api/trainingApi';
import { useI18n } from '../../../i18n/useI18n';
import type { MessageKey } from '../../../i18n/uk';
import { useTexts } from '../../../texts/useTexts';

/**
 * The tables of the ships of one side: the design, the class, how many ships there were and what became of them.
 */
function SideTable({ title, lines }: { title: string; lines: readonly TrainingSummaryLine[] }) {
  const { t } = useI18n();
  const { name } = useTexts();
  const sum = (pick: (line: TrainingSummaryLine) => number) => lines.reduce((total, line) => total + pick(line), 0);

  return (
    <section aria-label={title}>
      <h3 className="fl-section__title">{title}</h3>
      <table className="mail-combat__table">
        <thead>
          <tr>
            <th scope="col">{t('combatReport.design')}</th>
            <th scope="col">{t('combatReport.class')}</th>
            <th scope="col">{t('training.total')}</th>
            <th scope="col">{t('combatReport.lost')}</th>
            <th scope="col">{t('training.left')}</th>
            <th scope="col">{t('training.damaged')}</th>
          </tr>
        </thead>
        <tbody>
          {lines.map((line) => (
            <tr key={line.designId}>
              <th scope="row">{line.name}</th>
              <td>{name(line.classNameKey)}</td>
              <td>{line.total}</td>
              <td>{line.lost}</td>
              <td>{line.left}</td>
              <td>{line.damaged}</td>
            </tr>
          ))}
        </tbody>
        <tfoot>
          <tr>
            <th scope="row">{t('combatReport.total')}</th>
            <td />
            <td>{sum((line) => line.total)}</td>
            <td>{sum((line) => line.lost)}</td>
            <td>{sum((line) => line.left)}</td>
            <td>{sum((line) => line.damaged)}</td>
          </tr>
        </tfoot>
      </table>
    </section>
  );
}

/**
 * The summary of a finished training battle: the result, the cycles and the ships of both sides. It is the only trace of the battle.
 *
 * @param summary The summary.
 */
export function TrainingSummaryView({ summary }: { summary: TrainingSummary }) {
  const { t } = useI18n();

  return (
    <div className="mail-combat">
      <section aria-labelledby="training-result">
        <p className={`mail-combat__result mail-combat__result--${summary.result}`} id="training-result">
          {t(`combatReport.result.${summary.result}` as MessageKey)}
        </p>
        <p>{t('combatReport.cycles', { cycles: summary.cycles, max: summary.maxCycles })}</p>
      </section>
      <SideTable lines={summary.player} title={t('training.playerShips')} />
      <SideTable lines={summary.enemy} title={t('training.enemyShips')} />
      <p className="mail-combat__note">{t('training.summaryNote')}</p>
    </div>
  );
}
