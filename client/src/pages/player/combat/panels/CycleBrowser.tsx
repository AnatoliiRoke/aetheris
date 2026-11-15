import { useI18n } from '../../../../i18n/useI18n';

/**
 * The buttons that go back and forth through the cycles that are counted (task 00069). A cycle other than the current one is
 * only looked at: the field shows where the ships stood at its end, and no order is given.
 *
 * @param shown The cycle that is shown, from zero.
 * @param current The cycle the battle is in now.
 * @param max The number of the cycles of the battle.
 * @param onShow Called with the cycle the player asks for.
 */
export function CycleBrowser({ shown, current, max, onShow }: { shown: number; current: number; max: number; onShow: (cycle: number) => void }) {
  const { t } = useI18n();
  const last = Math.min(current, max);

  return (
    <div aria-label={t('combat.cycles')} className="cb-cycles" role="group">
      <button aria-label={t('combat.cyclePrevious')} className="fl-iconbtn" disabled={shown <= 0} onClick={() => onShow(shown - 1)} type="button">
        ◀
      </button>
      <span aria-live="polite" className="cb-cycles__label">
        {shown >= current ? t('combat.cycleNow', { cycle: shown + 1, max }) : t('combat.cycleResult', { cycle: shown + 1, max })}
      </span>
      <button aria-label={t('combat.cycleNext')} className="fl-iconbtn" disabled={shown >= last} onClick={() => onShow(shown + 1)} type="button">
        ▶
      </button>
    </div>
  );
}
