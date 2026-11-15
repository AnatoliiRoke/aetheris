import { useCallback, useMemo } from 'react';
import { useApi } from '../../../api/useApi';
import { useI18n } from '../../../i18n/useI18n';
import type { MessageKey } from '../../../i18n/uk';
import { routes } from '../../../router/context';
import { Link } from '../../../router/Router';
import { useTexts } from '../../../texts/useTexts';
import { useRead } from '../market/useRead';
import { formatNumber } from '../planetText';
import { battleViewPath, type CombatReport } from './combatReport';

/**
 * The body of the letter of the report of a battle (task 00070, mock-up `aetheris-battle-formations-scenario-report-html/report`): who won,
 * the losses of the player by project and the crews, the ships that survived with damage, the debris the collectors took, the enemy losses
 * of what the side saw, and what is left of the fleets. The letter holds everything it shows, so it reads the same after the ships are gone;
 * only the names of the resources are read from the reference of the world.
 *
 * @param report The report.
 */
export function CombatReportMail({ report }: { report: CombatReport }) {
  const { t, language } = useI18n();
  const { name } = useTexts();
  const { world } = useApi();
  const loadReference = useCallback(() => world.reference(), [world]);
  const reference = useRead(loadReference, report.debris.length > 0, false);
  const resourceNames = useMemo(() => new Map((reference.data?.resources ?? []).map((resource) => [resource.id, resource.nameKey])), [reference.data]);
  const number = (value: number) => formatNumber(value, language);
  const classText = (key: string | null) => (key === null ? t('combatReport.unknownClass') : name(key));
  const lostShips = report.losses.reduce((sum, line) => sum + line.count, 0);
  const lostCrew = report.losses.reduce((sum, line) => sum + line.crew, 0);
  const opponents = report.opponents.join(', ');
  const outcomeKey = `combatReport.result.${report.result}` as MessageKey;

  return (
    <div className="mail-combat">
      <section aria-labelledby="combat-report-result">
        <p className={`mail-combat__result mail-combat__result--${report.result}`} id="combat-report-result">
          {t(outcomeKey)}
        </p>
        <p>
          {opponents === ''
            ? t('combatReport.fought', { role: t(`combatReport.role.${report.role}` as MessageKey) })
            : t('combatReport.versus', { role: t(`combatReport.role.${report.role}` as MessageKey), opponents })}
        </p>
        <p>
          {t('combatReport.place', { sector: report.sector_id })} · {t('combatReport.cycles', { cycles: report.cycles, max: report.max_cycles })} ·{' '}
          {t('combatReport.lostShips', { count: lostShips })}
        </p>
      </section>

      <section aria-labelledby="combat-report-losses">
        <h3 id="combat-report-losses">{t('combatReport.losses')}</h3>
        {report.losses.length === 0 ? (
          <p>{t('combatReport.noLosses')}</p>
        ) : (
          <table className="mail-combat__table">
            <thead>
              <tr>
                <th scope="col">{t('combatReport.design')}</th>
                <th scope="col">{t('combatReport.class')}</th>
                <th scope="col">{t('combatReport.lost')}</th>
                <th scope="col">{t('combatReport.crew')}</th>
              </tr>
            </thead>
            <tbody>
              {report.losses.map((line) => (
                <tr key={line.design_id}>
                  <th scope="row">{line.design_name === '' ? t('combatReport.designGone') : line.design_name}</th>
                  <td>{classText(line.class_name_key)}</td>
                  <td>−{number(line.count)}</td>
                  <td>{number(line.crew)}</td>
                </tr>
              ))}
            </tbody>
            <tfoot>
              <tr>
                <th scope="row">{t('combatReport.total')}</th>
                <td />
                <td>−{number(lostShips)}</td>
                <td>{number(lostCrew)}</td>
              </tr>
            </tfoot>
          </table>
        )}
        <p className="mail-combat__note">{t('combatReport.lossesNote')}</p>
      </section>

      <section aria-labelledby="combat-report-damaged">
        <h3 id="combat-report-damaged">{t('combatReport.damaged')}</h3>
        {report.damaged.length === 0 ? (
          <p>{t('combatReport.noDamaged')}</p>
        ) : (
          <>
            <ul className="mail-combat__list">
              {report.damaged.map((ship) => (
                <li key={ship.ship_id}>
                  <strong>{ship.design_name === '' ? t('combatReport.designGone') : ship.design_name}</strong> · {classText(ship.class_name_key)} ·{' '}
                  {t('combatReport.hull', { percent: ship.hull_percent })} · {t('combatReport.modulesDestroyed', { count: ship.modules_destroyed })}
                </li>
              ))}
            </ul>
            <p>
              <Link className="btn btn--secondary" to={routes.shipyard}>
                {t('combatReport.repair')}
              </Link>
            </p>
            <p className="mail-combat__note">{t('combatReport.repairNote')}</p>
          </>
        )}
      </section>

      <section aria-labelledby="combat-report-debris">
        <h3 id="combat-report-debris">{t('combatReport.debris')}</h3>
        <p className="mail-combat__note">{t('combatReport.debrisNote')}</p>
        {report.debris.length === 0 ? (
          <p>{t('combatReport.noDebris')}</p>
        ) : (
          <ul className="mail-combat__list">
            {report.debris.map((line) => (
              <li key={line.resource_type_id}>
                {name(resourceNames.get(line.resource_type_id), String(line.resource_type_id))} +{number(line.amount)}
              </li>
            ))}
          </ul>
        )}
        <p className="mail-combat__note">{t('combatReport.debrisGone')}</p>
      </section>

      <section aria-labelledby="combat-report-enemy">
        <h3 id="combat-report-enemy">{t('combatReport.enemyLosses')}</h3>
        {report.enemy_losses.length === 0 ? (
          <p>{t('combatReport.noEnemySeen')}</p>
        ) : (
          <ul className="mail-combat__list">
            {report.enemy_losses.map((line) => (
              <li key={line.hull_group_id}>
                {classText(line.class_name_key)}: {t('combatReport.enemyLine', { lost: number(line.count), seen: number(line.seen) })}
              </li>
            ))}
          </ul>
        )}
        <p className="mail-combat__note">{t('combatReport.enemyNote')}</p>
      </section>

      <section aria-labelledby="combat-report-fleets">
        <h3 id="combat-report-fleets">{t('combatReport.fleets')}</h3>
        <ul className="mail-combat__list">
          {report.fleets.map((fleet) => (
            <li key={fleet.fleet_id}>
              <strong>{fleet.name === '' ? t('combatReport.fleetN', { id: fleet.fleet_id }) : fleet.name}</strong> ·{' '}
              {t('combatReport.fleetShips', { after: number(fleet.ships_after), before: number(fleet.ships_before) })}
              {report.fleets_lost.includes(fleet.fleet_id) ? ` · ${t('combatReport.fleetLost')}` : ''}
            </li>
          ))}
        </ul>
      </section>

      <p className="mail-combat__actions">
        <Link className="btn btn--primary" to={battleViewPath(report.battle_id)}>
          {t('combatReport.view')}
        </Link>{' '}
        <Link className="btn btn--secondary" to={routes.fleets}>
          {t('combatReport.openFleets')}
        </Link>
      </p>
    </div>
  );
}
