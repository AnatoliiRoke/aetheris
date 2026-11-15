import { useRouter } from '../../../router/useRouter';
import { CombatBattle } from './CombatBattle';
import { CombatList } from './CombatList';
import { CombatPerf } from './CombatPerf';

/**
 * The screen of the battles (task 00069). The address names the battle in `?battle=`; without it the screen is the list of
 * the battles of the player. `?view=1` only looks at the battle (task 00070); `?perf=1` shows the frame rate meter, and
 * without a battle it draws a synthetic scene of the size the screen must carry.
 */
export function CombatPage() {
  const { query } = useRouter();
  const battle = Number(query.get('battle'));
  const perf = query.get('perf') === '1';

  if (Number.isInteger(battle) && battle > 0) {
    return <CombatBattle battleId={battle} looking={query.get('view') === '1'} perf={perf} />;
  }

  return perf ? <CombatPerf /> : <CombatList />;
}
