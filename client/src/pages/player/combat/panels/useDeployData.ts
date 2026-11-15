import { useCallback, useMemo } from 'react';
import type { FleetsView, ShipCatalog } from '../../../../api/fleetApi';
import { useApi } from '../../../../api/useApi';
import { useTexts } from '../../../../texts/useTexts';
import { useRead } from '../../market/useRead';

/**
 * The names the deployment panels need: the fleets, their ships and the kinds of rounds and drones.
 */
export interface DeployData {
  fleetNames: ReadonlyMap<number, string>;
  shipNames: ReadonlyMap<number, string>;
  /** The names of the parts the holds carry, by part. */
  partNames: ReadonlyMap<number, string>;
  /** Whether a part is a round or a drone. */
  partKinds: ReadonlyMap<number, 'ammo' | 'drone'>;
}

/**
 * Reads the fleets of the player and the catalog of the first of their home planets once, for the panels of the deployment.
 * Nothing is read in another phase.
 *
 * @param enabled Whether the deployment panels are shown.
 * @param fleetIds The fleets of the player in the battle.
 */
export function useDeployData(enabled: boolean, fleetIds: readonly number[]): DeployData {
  const { fleet: fleetApi } = useApi();
  const { name } = useTexts();
  const loadFleets = useCallback(() => fleetApi.fleets(), [fleetApi]);
  const fleets = useRead<FleetsView>(loadFleets, enabled, false);
  // The fleets of a training battle are in no list of the fleets: the names of the parts are read from the catalog of any fleet of the player.
  const homePlanetId = (fleets.data?.fleets.find((entry) => fleetIds.includes(entry.id)) ?? fleets.data?.fleets[0])?.homePlanetId;
  const loadCatalog = useCallback(() => fleetApi.shipCatalog(homePlanetId ?? 0), [fleetApi, homePlanetId]);
  const catalog = useRead<ShipCatalog>(loadCatalog, enabled && homePlanetId !== undefined, false);

  return useMemo(() => {
    const mine = (fleets.data?.fleets ?? []).filter((entry) => fleetIds.includes(entry.id));
    const partNames = new Map<number, string>();
    const partKinds = new Map<number, 'ammo' | 'drone'>();

    const rounds = new Set((catalog.data?.ammunition ?? []).map((round) => round.id));

    // The name of a round is the name of the module of the same part.
    for (const module of catalog.data?.modules ?? []) {
      if (rounds.has(module.id)) {
        partNames.set(module.id, name(module.nameKey, String(module.id)));
        partKinds.set(module.id, 'ammo');
      } else if ((module.droneSpeed ?? 0) > 0) {
        partNames.set(module.id, name(module.nameKey, String(module.id)));
        partKinds.set(module.id, 'drone');
      }
    }

    return {
      fleetNames: new Map(mine.map((entry) => [entry.id, entry.name])),
      shipNames: new Map(mine.flatMap((entry) => entry.ships.map((ship) => [ship.id, ship.name] as const))),
      partNames,
      partKinds,
    };
  }, [fleets.data, catalog.data, fleetIds, name]);
}
