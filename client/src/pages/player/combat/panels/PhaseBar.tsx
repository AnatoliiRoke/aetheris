import { battlePhases, type BattleView } from '../../../../api/combatApi';
import { useI18n } from '../../../../i18n/useI18n';
import { reportRender } from '../../renderProbe';
import { formatClock } from '../model/phase';
import { useCountdown } from './useCountdown';

/**
 * The bar above the field: the phase, the cycle, the time that is left and the button «ready».
 *
 * @param view The battle.
 * @param looking Whether the battle is only looked at: no clock, no button.
 * @param busy Whether a command is on its way.
 * @param onReady Called with the new state of the flag «ready».
 * @param onExpired Called once when the time of the phase has run out.
 */
export function PhaseBar({
  view,
  looking,
  busy,
  onReady,
  onExpired,
}: {
  view: BattleView;
  looking: boolean;
  busy: boolean;
  onReady: (ready: boolean) => void;
  onExpired: () => void;
}) {
  reportRender('CombatPhaseBar');

  const { t } = useI18n();
  const finished = view.phase === battlePhases.finished;
  const timed = !looking && !finished;
  const seconds = useCountdown(view.phaseEndsAt, timed, onExpired);
  const playing = !looking && !finished && (view.phase === battlePhases.deploy || view.phase === battlePhases.orders);

  return (
    <div className="cb-phase">
      <h1 className="cb-phase__title">{finished ? t('combat.phase.finished') : t(`combat.phase.${view.phase}` as 'combat.phase.deploy')}</h1>
      {view.isTraining === true ? <span className="fl-chip">{t('training.badge')}</span> : null}
      <span className="cb-phase__cycle">{t('combat.cycleOf', { cycle: Math.min(view.cycle + 1, view.maxCycles), max: view.maxCycles })}</span>
      {timed ? (
        <span aria-label={t('combat.timeLeft')} className="cb-phase__clock" role="timer">
          {formatClock(seconds)}
        </span>
      ) : null}
      {playing ? (
        <button
          aria-pressed={view.ready}
          className={view.ready ? 'btn fl-btn cb-phase__ready cb-phase__ready--on' : 'btn btn--primary cb-phase__ready'}
          disabled={busy}
          onClick={() => onReady(!view.ready)}
          type="button"
        >
          {view.ready ? t('combat.notReady') : t('combat.ready')}
        </button>
      ) : null}
    </div>
  );
}
