import type { MapApi, MapSectorView, MapSystemView } from '../../../api/mapApi';

/**
 * The maps of the sectors and of the systems the orders of the window of a plan name as their targets.
 *
 * Many orders of a long plan name the same sector or the same system, so the window reads every map once and
 * gives the same answer to every order: the server is not asked again for what the window already has.
 */
export interface PlanMapViews {
  sector(sectorId: number): Promise<MapSectorView>;
  system(systemId: number): Promise<MapSystemView>;
}

/**
 * Makes the shared reads of the maps for one window of a plan. A read that failed is forgotten, so the next
 * order that needs it asks again.
 *
 * @param map The map API.
 * @returns The shared reads.
 */
export function planMapViews(map: MapApi): PlanMapViews {
  const sectors = new Map<number, Promise<MapSectorView>>();
  const systems = new Map<number, Promise<MapSystemView>>();

  const shared = <T>(cache: Map<number, Promise<T>>, id: number, read: () => Promise<T>): Promise<T> => {
    const known = cache.get(id);

    if (known !== undefined) {
      return known;
    }

    const answer = read();

    cache.set(id, answer);
    answer.catch(() => cache.delete(id));

    return answer;
  };

  return {
    sector: (sectorId) => shared(sectors, sectorId, () => map.sector(sectorId, null)),
    system: (systemId) => shared(systems, systemId, () => map.system(systemId, null)),
  };
}
