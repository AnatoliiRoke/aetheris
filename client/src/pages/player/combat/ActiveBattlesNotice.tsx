import { useCallback } from 'react';
import type { ActiveBattle } from '../../../api/combatApi';
import { useApi } from '../../../api/useApi';
import { useI18n } from '../../../i18n/useI18n';
import { Link } from '../../../router/Router';
import { useRead } from '../market/useRead';
import { battleAddress } from './model/address';

/**
 * A line on the screen of the fleets that leads to the battles the player takes part in (task 00069). The screen shows it only
 * when a fleet is in a battle, so the read of the battles is made only then.
 */
export function ActiveBattlesNotice() {
  const { t } = useI18n();
  const { combat } = useApi();
  const load = useCallback(() => combat.activeBattles(), [combat]);
  const read = useRead<ActiveBattle[]>(load, true, false);
  const battles = read.data ?? [];

  if (battles.length === 0) {
    return null;
  }

  return (
    <div className="cb-notice" role="status">
      <span>{t('combat.noticeInBattle')}</span>
      {battles.map((battle) => (
        <Link className="btn btn--primary fl-btn--small" key={battle.battleId} to={battleAddress(battle.battleId)}>
          {t('combat.noticeOpen', { id: battle.battleId })}
        </Link>
      ))}
    </div>
  );
}
