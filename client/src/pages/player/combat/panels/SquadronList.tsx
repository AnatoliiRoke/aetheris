import type { BattleSquadron } from '../../../../api/combatApi';
import { useI18n } from '../../../../i18n/useI18n';
import { useTexts } from '../../../../texts/useTexts';
import { reportRender } from '../../renderProbe';
import type { CombatReference } from '../../../../api/scenarioApi';
import { percent } from '../model/labels';
import type { SquadronMarker } from '../model/squadrons';

function Meter({ label, share, tone }: { label: string; share: number; tone: string }) {
  return (
    <>
      <span className="cb-meter__label">{label}</span>
      <span aria-hidden="true" className="cb-meter__track">
        <span className={`cb-meter__fill cb-meter__fill--${tone}`} style={{ width: `${percent(share)}%` }} />
      </span>
      <span className="cb-meter__value">{percent(share)}%</span>
    </>
  );
}

/**
 * The cards of the squadrons of the player: how many ships are left, what is left of the shield, the armor and the hull,
 * the rounds and the drones, and the behavior.
 *
 * @param squadrons The squadrons as the scene shows them.
 * @param sources The squadrons as the server holds them.
 * @param labels The names of the squadrons.
 * @param behaviors The behaviors of the references.
 * @param behaviorOf The code of the behavior of a squadron now, with the draft.
 * @param selectedId The chosen squadron.
 * @param onSelect Called with the squadron that was chosen.
 */
export function SquadronList({
  squadrons,
  sources,
  labels,
  behaviors,
  behaviorOf,
  selectedId,
  onSelect,
}: {
  squadrons: readonly SquadronMarker[];
  sources: readonly BattleSquadron[];
  labels: ReadonlyMap<number, string>;
  behaviors: readonly CombatReference[];
  behaviorOf: (squadron: BattleSquadron) => string;
  selectedId: number | null;
  onSelect: (id: number) => void;
}) {
  reportRender('CombatSquadronList');

  const { t } = useI18n();
  const { name } = useTexts();
  const ships = squadrons.reduce((total, squadron) => total + squadron.stats.alive, 0);

  return (
    <section aria-label={t('combat.mySquadrons')} className="cb-card">
      <h2 className="cb-card__title">
        {t('combat.mySquadrons')} <span className="cb-card__count">{t('combat.shipsCount', { count: ships })}</span>
      </h2>
      <ul className="cb-list">
        {squadrons.map((squadron) => {
          const source = sources.find((entry) => entry.id === squadron.id);
          const behavior = source === undefined ? undefined : behaviors.find((entry) => entry.code === behaviorOf(source));

          return (
            <li key={squadron.id}>
              <button aria-pressed={squadron.id === selectedId} className="cb-squadron" onClick={() => onSelect(squadron.id)} type="button">
                <span className="cb-squadron__name">{labels.get(squadron.id)}</span>
                <span className="cb-squadron__sub">{t('combat.shipsCount', { count: squadron.stats.alive })}</span>
                <span className="cb-meter">
                  <Meter label={t('combat.shield')} share={squadron.stats.shield} tone="shield" />
                  <Meter label={t('combat.armor')} share={squadron.stats.armor} tone="armor" />
                  <Meter label={t('combat.hull')} share={squadron.stats.hull} tone="hull" />
                </span>
                <span className="cb-squadron__chips">
                  <span className="cb-chip">{t('combat.rounds', { count: squadron.stats.rounds })}</span>
                  {squadron.stats.hasCarrier ? <span className="cb-chip">{t('combat.dronesCount', { count: squadron.stats.drones })}</span> : null}
                  {behavior === undefined ? null : <span className="cb-chip cb-chip--accent">{name(behavior.nameKey, behavior.code)}</span>}
                </span>
              </button>
            </li>
          );
        })}
      </ul>
    </section>
  );
}
