import type { BattleFleetFormations } from '../../../../api/combatApi';
import { useI18n } from '../../../../i18n/useI18n';

/**
 * The formations of every fleet of the player in the deployment (task 00069): a click puts a formation on the fleet, and the
 * squadrons the formation names take the place of the ones the fleet had. The formation is the work of task 00071 and is
 * edited there; here it is only chosen, or the present squadrons are saved into it.
 *
 * @param formations The formations of every fleet.
 * @param fleetNames The names of the fleets.
 * @param selected The formation each fleet has now, by fleet.
 * @param disabled Whether a formation may not be put on now.
 * @param busy Whether a command is on its way.
 * @param onSwitch Called with the fleet and the formation chosen.
 * @param onSave Called with the fleet and the formation the squadrons are saved into.
 */
export function FormationSwitcher({
  formations,
  fleetNames,
  selected,
  disabled,
  busy,
  onSwitch,
  onSave,
}: {
  formations: readonly BattleFleetFormations[];
  fleetNames: ReadonlyMap<number, string>;
  selected: ReadonlyMap<number, number>;
  disabled: boolean;
  busy: boolean;
  onSwitch: (fleetId: number, formationId: number) => void;
  onSave: (fleetId: number, formationId: number) => void;
}) {
  const { t } = useI18n();

  return (
    <section aria-label={t('combat.formations')} className="cb-card">
      <h2 className="cb-card__title">{t('combat.formations')}</h2>
      {formations.map((fleet) => {
        const current = selected.get(fleet.fleetId) ?? fleet.items.find((item) => item.isDefault)?.id ?? fleet.items[0]?.id;

        return (
          <div className="cb-group" key={fleet.fleetId}>
            <span className="cb-group__legend">{fleetNames.get(fleet.fleetId) ?? t('combat.fleetN', { id: fleet.fleetId })}</span>
            <div className="cb-choices">
              {fleet.items.map((item) => (
                <button
                  aria-pressed={item.id === current}
                  className="fl-filter"
                  disabled={disabled || busy}
                  key={item.id}
                  onClick={() => onSwitch(fleet.fleetId, item.id)}
                  type="button"
                >
                  {item.name.trim() === '' ? t('fleets.formationMain') : item.name}
                  {item.isDefault ? <span className="cb-chip cb-chip--accent">{t('combat.formationDefault')}</span> : null}
                </button>
              ))}
            </div>
            {current === undefined ? null : (
              <button className="btn fl-btn fl-btn--small" disabled={disabled || busy} onClick={() => onSave(fleet.fleetId, current)} type="button">
                {t('combat.formationSave')}
              </button>
            )}
          </div>
        );
      })}
    </section>
  );
}
