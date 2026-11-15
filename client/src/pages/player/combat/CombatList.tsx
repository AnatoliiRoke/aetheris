import { useCallback, useEffect } from 'react';
import type { ActiveBattle } from '../../../api/combatApi';
import { battlePhases } from '../../../api/combatApi';
import { useApi } from '../../../api/useApi';
import { Alert } from '../../../components/Alert';
import { useDocumentTitle } from '../../../components/useDocumentTitle';
import { useI18n } from '../../../i18n/useI18n';
import { routes } from '../../../router/context';
import { Link } from '../../../router/Router';
import { useRouter } from '../../../router/useRouter';
import { useRead } from '../market/useRead';
import { ScreenHead } from '../ScreenHead';
import { battleAddress } from './model/address';

/**
 * The battles the player takes part in. One battle opens at once: a player who has a single battle came for it.
 */
export function CombatList() {
  const { t } = useI18n();
  const { combat } = useApi();
  const { navigate } = useRouter();
  const load = useCallback(() => combat.activeBattles(), [combat]);
  const read = useRead<ActiveBattle[]>(load);
  const battles = read.data;

  useDocumentTitle(t('combat.listTitle'));

  useEffect(() => {
    if (battles?.length === 1) {
      navigate(battleAddress(battles[0].battleId), { replace: true });
    }
  }, [battles, navigate]);

  return (
    <div className="cb">
      <ScreenHead title={t('combat.listTitle')} />
      {read.failed ? <Alert kind="error">{t('combat.loadFailed')}</Alert> : null}
      {battles === null ? <p className="lead">{t('common.loading')}</p> : null}
      {battles?.length === 0 ? (
        <p className="fl-note">
          {t('combat.listEmpty')} <Link to={routes.fleets}>{t('combat.toFleets')}</Link>
        </p>
      ) : null}
      <ul className="cb-list">
        {(battles ?? []).map((battle) => (
          <li key={battle.battleId}>
            <Link className="cb-enemy" to={battleAddress(battle.battleId)}>
              <span className="cb-enemy__name">{t('combat.battleN', { id: battle.battleId })}</span>
              <span className="cb-enemy__sub">
                {battle.phase === battlePhases.deploy || battle.phase === battlePhases.orders
                  ? t('combat.listPhase', { phase: t(`combat.phase.${battle.phase}` as 'combat.phase.deploy'), cycle: battle.cycle + 1 })
                  : t('combat.phase.finished')}
              </span>
            </Link>
          </li>
        ))}
      </ul>
    </div>
  );
}
