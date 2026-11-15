import { lazy, Suspense, useState } from 'react';
import type { Fleet } from '../../../api/fleetApi';
import { useI18n } from '../../../i18n/useI18n';

/** The window of the formations is loaded when a player opens it first: the screen does not carry it. */
const FormationsDialog = lazy(() => import('./FormationsDialog'));

/**
 * The button «Formations» of a fleet with the window it opens (task 00071). The window reads the
 * formations when it opens; the screen reads nothing until the player asks to look, and opening or
 * closing the window draws this part and nothing else.
 *
 * @param fleet The fleet.
 * @param otherFleets The other fleets of the player, for the copy of a formation.
 */
export function FleetFormationsButton({ fleet, otherFleets }: { fleet: Fleet; otherFleets: readonly Fleet[] }) {
  const { t } = useI18n();
  const [open, setOpen] = useState(false);

  return (
    <>
      <button className="btn fl-btn fl-btn--block" onClick={() => setOpen(true)} type="button">
        {t('fleets.formations')}
      </button>
      {open ? (
        <Suspense fallback={null}>
          <FormationsDialog fleet={fleet} onClose={() => setOpen(false)} otherFleets={otherFleets} />
        </Suspense>
      ) : null}
    </>
  );
}
