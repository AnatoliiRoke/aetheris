import { lazy, Suspense, useState } from 'react';
import type { Fleet } from '../../../api/fleetApi';
import { useI18n } from '../../../i18n/useI18n';

/** The window of the scenario is loaded when a player opens it first: the screen does not carry it. */
const ScenarioDialog = lazy(() => import('./ScenarioDialog'));

/**
 * The button «Battle scenario» of a fleet with the window it opens (task 00070). The window reads the scenario when it opens; the screen
 * reads nothing until the player asks to look, and opening or closing the window draws this part and nothing else.
 *
 * @param fleet The fleet.
 * @param otherFleets The other fleets of the player, for the window of the formations the scenario window may open.
 */
export function FleetScenarioButton({ fleet, otherFleets }: { fleet: Fleet; otherFleets: readonly Fleet[] }) {
  const { t } = useI18n();
  const [open, setOpen] = useState(false);

  return (
    <>
      <button className="btn fl-btn fl-btn--block" onClick={() => setOpen(true)} type="button">
        {t('scenario.button')}
      </button>
      {open ? (
        <Suspense fallback={null}>
          <ScenarioDialog fleet={fleet} onClose={() => setOpen(false)} otherFleets={otherFleets} />
        </Suspense>
      ) : null}
    </>
  );
}
