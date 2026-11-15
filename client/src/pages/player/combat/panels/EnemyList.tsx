import type { VisibleEnemy } from '../../../../api/combatApi';
import { useI18n } from '../../../../i18n/useI18n';
import type { LastKnownEnemy } from '../model/lastKnown';

/**
 * The enemy ships the side sees now and the ones it saw before.
 *
 * @param enemies The enemies in sight.
 * @param ghosts The enemies seen before.
 * @param focusShipId The ship the chosen squadron is ordered to fire at first.
 * @param canFocus Whether a click names the focus.
 * @param onFocus Called with the ship that was chosen.
 */
export function EnemyList({
  enemies,
  ghosts,
  focusShipId,
  canFocus,
  onFocus,
}: {
  enemies: readonly VisibleEnemy[];
  ghosts: readonly LastKnownEnemy[];
  focusShipId: number | null;
  canFocus: boolean;
  onFocus: (shipId: number) => void;
}) {
  const { t } = useI18n();

  return (
    <section aria-label={t('combat.visibleEnemies')} className="cb-card">
      <h2 className="cb-card__title">
        {t('combat.visibleEnemies')} <span className="cb-card__count">{t('combat.seenOf', { seen: enemies.length, known: enemies.length + ghosts.length })}</span>
      </h2>
      {enemies.length + ghosts.length === 0 ? (
        <p className="fl-note">{t('combat.noEnemies')}</p>
      ) : (
        <ul className="cb-list">
          {enemies.map((enemy) => (
            <li key={enemy.shipId}>
              <button aria-pressed={enemy.shipId === focusShipId} className="cb-enemy" disabled={!canFocus} onClick={() => onFocus(enemy.shipId)} type="button">
                <span className="cb-enemy__name">{t('combat.enemyShip', { id: enemy.shipId })}</span>
                <span className="cb-enemy__sub">{t('combat.enemyPlace', { x: Math.round(enemy.x), y: Math.round(enemy.y) })}</span>
                <span className="cb-chip cb-chip--accent">{t('combat.seenNow')}</span>
              </button>
            </li>
          ))}
          {ghosts.map((ghost) => (
            <li key={ghost.shipId}>
              <div className="cb-enemy cb-enemy--ghost">
                <span className="cb-enemy__name">{t('combat.enemyShip', { id: ghost.shipId })}</span>
                <span className="cb-enemy__sub">{t('combat.enemyPlace', { x: Math.round(ghost.x), y: Math.round(ghost.y) })}</span>
                <span className="cb-chip">{t('combat.seenInCycle', { cycle: ghost.lastSeenCycle + 1 })}</span>
              </div>
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}
