import { useMemo, useState } from 'react';
import type { BattleSquadron, ShipHoldInput } from '../../../../api/combatApi';
import { useI18n } from '../../../../i18n/useI18n';

type Counts = Record<number, Record<number, number>>;

/**
 * A kind of stock the holds of a fleet carry: a round or a drone, of one part.
 */
interface Kind {
  partTypeId: number;
  kind: 'ammo' | 'drone';
}

function countsOf(ships: readonly { id: number; ammo: Record<string, number>; drones: Record<string, number> }[], kind: 'ammo' | 'drone'): Counts {
  return Object.fromEntries(
    ships.map((ship) => [ship.id, Object.fromEntries(Object.entries(kind === 'ammo' ? ship.ammo : ship.drones).map(([part, count]) => [Number(part), count]))]),
  );
}

/**
 * The division of the rounds and the drones of one fleet between its ships, in the deployment (task 00069). The fleet carries
 * a stock of every kind; a ship gets a share, and no kind may be given out more than the fleet carries. The server checks the
 * room of every hold and answers with the reason when a ship cannot take its share.
 *
 * @param fleetId The fleet.
 * @param fleetName The name of the fleet.
 * @param squadrons The squadrons of the fleet.
 * @param shipNames The names of the ships.
 * @param partNames The names of the parts.
 * @param partKinds Whether a part is a round or a drone.
 * @param disabled Whether the hold may not be divided now.
 * @param busy Whether a command is on its way.
 * @param refusal The text of the reason the server refused the last division with, or `null`.
 * @param onApply Called with the shares of the ships.
 * @param onAuto Called when the player asks for the division the formation plans.
 */
export function HoldPanel({
  fleetId,
  fleetName,
  squadrons,
  shipNames,
  partNames,
  partKinds,
  disabled,
  busy,
  refusal,
  onApply,
  onAuto,
}: {
  fleetId: number;
  fleetName: string;
  squadrons: readonly BattleSquadron[];
  shipNames: ReadonlyMap<number, string>;
  partNames: ReadonlyMap<number, string>;
  partKinds: ReadonlyMap<number, 'ammo' | 'drone'>;
  disabled: boolean;
  busy: boolean;
  refusal: string | null;
  onApply: (fleetId: number, ships: ShipHoldInput[]) => void;
  onAuto: (fleetId: number) => void;
}) {
  const { t } = useI18n();
  const ships = useMemo(() => squadrons.filter((entry) => entry.fleetId === fleetId).flatMap((entry) => entry.ships).filter((ship) => !ship.destroyed && !ship.left), [squadrons, fleetId]);
  const held = useMemo(() => JSON.stringify(ships.map((ship) => [ship.id, ship.ammo, ship.drones])), [ships]);
  const [draft, setDraft] = useState<{ held: string; ammo: Counts; drones: Counts }>({ held, ammo: countsOf(ships, 'ammo'), drones: countsOf(ships, 'drone') });

  // What the server holds is newer than the draft: a new answer replaces it.
  if (draft.held !== held) {
    setDraft({ held, ammo: countsOf(ships, 'ammo'), drones: countsOf(ships, 'drone') });
  }

  const kinds: Kind[] = useMemo(() => {
    const parts = new Set<number>();

    for (const ship of ships) {
      for (const part of [...Object.keys(ship.ammo), ...Object.keys(ship.drones)]) {
        parts.add(Number(part));
      }
    }

    return [...parts].sort((a, b) => a - b).map((partTypeId) => ({ partTypeId, kind: partKinds.get(partTypeId) ?? 'ammo' }));
  }, [ships, partKinds]);

  const source = (kind: Kind['kind']) => (kind === 'ammo' ? draft.ammo : draft.drones);
  const totalOf = (kind: Kind, counts: Counts) => ships.reduce((total, ship) => total + (counts[ship.id]?.[kind.partTypeId] ?? 0), 0);
  const carried = (kind: Kind) => totalOf(kind, countsOf(ships, kind.kind));
  const given = (kind: Kind) => totalOf(kind, source(kind.kind));
  const over = kinds.some((kind) => given(kind) > carried(kind));

  const write = (shipId: number, kind: Kind, value: number) => {
    const key = kind.kind === 'ammo' ? 'ammo' : 'drones';
    const counts = draft[key];

    setDraft({ ...draft, [key]: { ...counts, [shipId]: { ...counts[shipId], [kind.partTypeId]: Math.max(0, Number.isFinite(value) ? Math.floor(value) : 0) } } });
  };

  const apply = () =>
    onApply(
      fleetId,
      ships.map((ship) => ({
        shipId: ship.id,
        ammo: kinds.filter((kind) => kind.kind === 'ammo').map((kind) => ({ partTypeId: kind.partTypeId, quantity: draft.ammo[ship.id]?.[kind.partTypeId] ?? 0 })),
        drones: kinds.filter((kind) => kind.kind === 'drone').map((kind) => ({ partTypeId: kind.partTypeId, quantity: draft.drones[ship.id]?.[kind.partTypeId] ?? 0 })),
      })),
    );

  return (
    <section aria-label={t('combat.hold', { fleet: fleetName })} className="cb-card">
      <h2 className="cb-card__title">{t('combat.hold', { fleet: fleetName })}</h2>
      {kinds.length === 0 ? (
        <p className="fl-note">{t('combat.holdEmpty')}</p>
      ) : (
        <div className="cb-table-wrap">
          <table className="cb-table">
            <thead>
              <tr>
                <th scope="col">{t('combat.holdShip')}</th>
                {kinds.map((kind) => (
                  <th key={kind.partTypeId} scope="col">
                    {partNames.get(kind.partTypeId) ?? String(kind.partTypeId)}
                  </th>
                ))}
              </tr>
            </thead>
            <tbody>
              {ships.map((ship) => (
                <tr key={ship.id}>
                  <th scope="row">{shipNames.get(ship.id) ?? t('combat.ship', { id: ship.id })}</th>
                  {kinds.map((kind) => {
                    const droneOnPlain = kind.kind === 'drone' && !ship.isCarrier;

                    return (
                      <td key={kind.partTypeId}>
                        <input
                          aria-label={`${shipNames.get(ship.id) ?? ship.id}: ${partNames.get(kind.partTypeId) ?? kind.partTypeId}`}
                          className="cb-number"
                          disabled={disabled || busy || droneOnPlain}
                          min={0}
                          onChange={(event) => write(ship.id, kind, Number(event.target.value))}
                          type="number"
                          value={source(kind.kind)[ship.id]?.[kind.partTypeId] ?? 0}
                        />
                      </td>
                    );
                  })}
                </tr>
              ))}
            </tbody>
            <tfoot>
              <tr>
                <th scope="row">{t('combat.holdTotal')}</th>
                {kinds.map((kind) => (
                  <td className={given(kind) > carried(kind) ? 'cb-over' : undefined} key={kind.partTypeId}>
                    {given(kind)} / {carried(kind)}
                  </td>
                ))}
              </tr>
            </tfoot>
          </table>
        </div>
      )}
      {over ? (
        <p className="cb-error" role="alert">
          {t('combat.holdOver')}
        </p>
      ) : null}
      {refusal === null ? null : (
        <p className="cb-error" role="alert">
          {refusal}
        </p>
      )}
      <div className="cb-row">
        <button className="btn btn--primary fl-btn--small" disabled={disabled || busy || over || kinds.length === 0} onClick={apply} type="button">
          {t('combat.holdApply')}
        </button>
        <button className="btn fl-btn fl-btn--small" disabled={disabled || busy} onClick={() => onAuto(fleetId)} type="button">
          {t('combat.holdAuto')}
        </button>
      </div>
    </section>
  );
}
