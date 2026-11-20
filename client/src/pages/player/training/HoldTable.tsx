import type { TrainingDesign, TrainingPart } from '../../../api/trainingApi';
import { useI18n } from '../../../i18n/useI18n';
import { useTexts } from '../../../texts/useTexts';
import { droneLoad, magazineNeed, usableAmmunition, weaponsOf, type ShipCounts } from './trainingDraft';

/**
 * The stock put into the common hold of the fleet: the rounds the weapons of the chosen ships take and the drones, a quantity for each.
 * The drones take room, so the table says how much of the room of the holds they take.
 *
 * @param designs The designs of the player.
 * @param counts The ships of the player by design.
 * @param ammunition The rounds of the catalog.
 * @param drones The drones of the catalog.
 * @param ammo The rounds in the hold, by round.
 * @param held The drones in the hold, by drone.
 * @param onAmmo Called with the new rounds.
 * @param onDrones Called with the new drones.
 */
export function HoldTable({
  designs,
  counts,
  ammunition,
  drones,
  ammo,
  held,
  onAmmo,
  onDrones,
}: {
  designs: readonly TrainingDesign[];
  counts: ShipCounts;
  ammunition: readonly TrainingPart[];
  drones: readonly TrainingPart[];
  ammo: Readonly<Record<number, number>>;
  held: Readonly<Record<number, number>>;
  onAmmo: (ammo: Readonly<Record<number, number>>) => void;
  onDrones: (drones: Readonly<Record<number, number>>) => void;
}) {
  const { t } = useI18n();
  const { name } = useTexts();
  const usable = new Set(usableAmmunition(designs, counts));
  const rounds = ammunition.filter((part) => usable.has(part.partTypeId));
  const weapons = weaponsOf(designs, counts);
  const need = magazineNeed(weapons);
  const roundNames = new Map(ammunition.map((part) => [part.partTypeId, name(part.nameKey, String(part.partTypeId))]));
  const load = droneLoad(designs, counts, drones, held);
  const set = (current: Readonly<Record<number, number>>, id: number, value: string) => {
    const next = { ...current };
    const quantity = Math.max(0, Math.floor(Number(value)));

    if (Number.isFinite(quantity) && quantity > 0) {
      next[id] = quantity;
    } else {
      delete next[id];
    }

    return next;
  };

  if (rounds.length === 0 && drones.length === 0) {
    return <p className="fl-note">{t('training.holdNothing')}</p>;
  }

  return (
    <>
      {weapons.length > 0 ? (
        <section aria-label={t('training.weapons')} className="tr-weapons">
          <h4 className="fl-section__title">{t('training.weapons')}</h4>
          <ul className="mail-combat__list">
            {weapons.map((weapon) => (
              <li key={weapon.partTypeId}>
                <strong>{name(weapon.nameKey, String(weapon.partTypeId))}</strong> ×{weapon.count} · {t('training.weaponMagazine', { rounds: weapon.magazine })} ·{' '}
                {t('training.weaponFits', { rounds: weapon.ammunitionIds.map((id) => roundNames.get(id) ?? String(id)).join(', ') })}
              </li>
            ))}
          </ul>
          <button className="btn fl-btn fl-btn--small" onClick={() => onAmmo(need)} type="button">
            {t('training.autoFill')}
          </button>
          <p className="fl-note">{t('training.autoFillNote')}</p>
        </section>
      ) : null}
    <table className="mail-combat__table tr-hold">
      <thead>
        <tr>
          <th scope="col">{t('training.holdStock')}</th>
          <th scope="col">{t('training.holdQuantity')}</th>
        </tr>
      </thead>
      <tbody>
        {rounds.map((part) => (
          <tr key={`ammo-${part.partTypeId}`}>
            <th scope="row">
              <label htmlFor={`tr-ammo-${part.partTypeId}`}>{name(part.nameKey, String(part.partTypeId))}</label>
              <span className="fl-note"> {t('training.roundNeed', { rounds: need[part.partTypeId] ?? 0 })}</span>
            </th>
            <td>
              <input
                className="fl-input fl-input--short"
                id={`tr-ammo-${part.partTypeId}`}
                inputMode="numeric"
                min={0}
                onChange={(event) => onAmmo(set(ammo, part.partTypeId, event.target.value))}
                type="number"
                value={ammo[part.partTypeId] ?? 0}
              />
            </td>
          </tr>
        ))}
        {drones.map((part) => (
          <tr key={`drone-${part.partTypeId}`}>
            <th scope="row">
              <label htmlFor={`tr-drone-${part.partTypeId}`}>{name(part.nameKey, String(part.partTypeId))}</label>
              <span className="fl-note"> {t('training.droneWeight', { tonnes: part.weight })}</span>
            </th>
            <td>
              <input
                className="fl-input fl-input--short"
                id={`tr-drone-${part.partTypeId}`}
                inputMode="numeric"
                min={0}
                onChange={(event) => onDrones(set(held, part.partTypeId, event.target.value))}
                type="number"
                value={held[part.partTypeId] ?? 0}
              />
            </td>
          </tr>
        ))}
      </tbody>
      {drones.length > 0 ? (
        <tfoot>
          <tr>
            <th scope="row">{t('training.droneLoad')}</th>
            <td className={load.mass > load.capacity ? 'tr-over' : undefined}>{t('training.droneLoadOf', { mass: load.mass, capacity: load.capacity })}</td>
          </tr>
        </tfoot>
      ) : null}
    </table>
    </>
  );
}
