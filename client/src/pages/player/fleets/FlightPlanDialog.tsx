import { useCallback, useMemo, useState } from 'react';
import type { FlightPlan, FlightPlanOrder, FlightPlanOrderInput, Fleet } from '../../../api/fleetApi';
import { useApi } from '../../../api/useApi';
import { Alert } from '../../../components/Alert';
import { GameIcon } from '../../../components/GameIcon';
import { useI18n } from '../../../i18n/useI18n';
import type { MessageKey } from '../../../i18n/uk';
import { useDebounced } from '../market/useDebounced';
import { useRead } from '../market/useRead';
import { useBodies } from '../useBodies';
import { FleetDialog } from './FleetDialog';
import { FlightMineTime } from './FlightMineTime';
import { FlightPlanTime } from './FlightPlanTime';
import { FlightTargetFields } from './FlightTargetFields';
import { FlightCargoFields } from './FlightCargoFields';
import { planMapViews } from './planMapViews';
import { fleetExtracts, fleetOpenedOrders, fleetScanCapabilities } from './fleetExtraction';
import { formatDuration } from '../planetText';
import { cargoItemsValid, holdBefore, holdContentOf, readCargoItems, resourceWeightsOf, unloadDefaults } from './flightPlanCargo';
import { estimateTargetOf, readAttackTarget, readAxes, toOrderInputs, type DraftOrder, type TargetKind } from './flightPlanParts';

/**
 * The types of an order of a flight plan, as the client sends them (task 00050). Only the type of
 * an order decides what the player has to fill in: the flights name a target and last a while,
 * and the return names the home body of the fleet and lasts a while. The order of extraction names
 * no target (task 00054): it has the time only and takes from the place where the fleet stands.
 *
 * The order of extraction is offered only to a fleet that may extract: one of its ships has a
 * module of extraction.
 */
const orderTypes: readonly { code: string; label: MessageKey; fields: OrderFields }[] = [
  { code: 'fly', label: 'plan.order.fly', fields: { target: true, duration: true } },
  { code: 'attack', label: 'plan.order.attack', fields: { attack: true } },
  { code: 'hyperfly', label: 'plan.order.hyperfly', fields: { target: true, duration: true } },
  { code: 'jump', label: 'plan.order.jump', fields: { target: true, duration: true } },
  { code: 'mine', label: 'plan.order.mine', fields: { duration: true } },
  { code: 'scan', label: 'plan.order.scan', fields: {} },
  { code: 'load', label: 'plan.order.load', fields: { cargo: true } },
  { code: 'unload', label: 'plan.order.unload', fields: { cargo: true } },
  { code: 'wait', label: 'plan.order.wait', fields: {} },
  { code: 'return', label: 'plan.order.return', fields: { duration: true } },
  { code: 'colonize', label: 'plan.order.colonize', fields: { target: false } },
];

/**
 * The orders that a module of the fleet opens: the fleet is offered them only when it has the module (task 00058).
 */
const moduleOrders: readonly string[] = ['hyperfly', 'jump', 'scan'];

/**
 * How long the orders of the window must stay the same before the server is asked for the times of the flights
 * and the forecast of the extraction, in milliseconds: a field the player types in does not send a read for
 * every letter.
 */
const draftEstimateDelayMs = 400;

/**
 * The orders whose time the window shows: the flights and the return.
 */
const timedOrders: readonly string[] = ['fly', 'hyperfly', 'jump', 'return'];

/**
 * The state of a plan that is carried out to its end: a new target of the map starts a new plan for such a
 * fleet, every other plan of the fleet is extended with it.
 */
const finishedPlanState = 'completed';

/**
 * What the player has to fill in for an order (task 00050): a field that is not named is not shown.
 */
interface OrderFields {
  /** Whether the order names a target. */
  target?: boolean;
  /** Whether the order lasts a while. */
  duration?: boolean;
  /** Whether the order carries a list of what to load or to put out (task 00057). */
  cargo?: boolean;
  /** Whether the order names a foreign fleet (task 00064). */
  attack?: boolean;
}

/**
 * The target the map gave to the window of the flight plan (task 00050).
 */
export interface FlightPlanSeed {
  /** The kind of the target the map gave: `point`, `planet` or `object`. */
  targetKind?: TargetKind;
  /** The sector of the target, when the map gave one. */
  targetSectorId?: number;
  /** The system of the target, when the map gave one. */
  targetSystemId?: number;
  /** The object of the target, when the map gave one. */
  targetObjectId?: number;
  /** The first axis of the target, when the map gave a point. */
  targetX?: number;
  /** The second axis of the target, when the map gave a point. */
  targetY?: number;
  /** The third axis of the target, when the map gave a point. */
  targetZ?: number;
  /** Whether the fleet mines at the target after the flight (the button «Видобувати» of the map). */
  mine?: boolean;
}

/**
 * The window that writes the flight plan of a fleet (task 00050): the fleet the plan is made for,
 * the orders of the plan with their type, their target and how long they last. The window is
 * opened from the screen of the fleets and from the card of the map, and it is the same window in
 * both places.
 *
 * A target the map gives extends the plan the chosen fleet already has: the orders of that plan stay, and the
 * flight to the target (with the extraction there, when the map asked for it) comes after them. Only a plan
 * that was carried out to its end is replaced. So a long route of extraction over several places is written
 * from the map one place after another.
 *
 * @param fleets The fleets of the player; the plan is made for one of them.
 * @param sectorId The sector the fleets stand in; the places of the sector may be named as targets.
 * @param plan The plan that is being changed, or `null` when a new one is written.
 * @param initialFleetId The fleet selected on the fleets screen, if any.
 * @param seed The target the map gave, or `null`.
 * @param busy Whether a command is under way.
 * @param error The refusal of the last attempt, or `null`.
 * @param onSave Writes the plan.
 * @param onExecute Puts the plan under way.
 * @param onClose Closes the window.
 */
export function FlightPlanDialog({
  fleets,
  sectorId,
  plan,
  initialFleetId,
  seed,
  busy,
  error,
  onSave,
  onExecute,
  onClose,
}: {
  fleets: readonly Fleet[];
  sectorId: number | null;
  plan: FlightPlan | null;
  initialFleetId?: number | null;
  seed: FlightPlanSeed | null;
  busy: boolean;
  error: string | null;
  onSave: (fleetId: number, orders: FlightPlanOrderInput[], intercept: boolean) => void;
  onExecute: (fleetId: number, orders: FlightPlanOrderInput[], intercept: boolean) => void;
  onClose: () => void;
}) {
  const { t, language } = useI18n();
  const { map, fleet: fleetApi } = useApi();
  const { bodies } = useBodies();
  const [fleetId, setFleetId] = useState<number | null>(() => plan?.fleetId ?? initialFleetId ?? (fleets.length === 1 ? fleets[0]?.id ?? null : null));
  const [coordinatesBad, setCoordinatesBad] = useState(false);
  const [targetBad, setTargetBad] = useState(false);
  const [cargoBad, setCargoBad] = useState(false);
  const [attackBad, setAttackBad] = useState(false);
  const [intercept, setIntercept] = useState(() => plan?.intercept === true);

  // The plans of the fleets, read once when the map gives a target: the target extends the plan the chosen
  // fleet already has instead of replacing it.
  const extendsPlan = plan === null && seed !== null;
  const loadPlans = useCallback(() => fleetApi.flightPlans(), [fleetApi]);
  const plansRead = useRead(loadPlans, extendsPlan, false);

  // The sectors of the galaxy, so the player may choose the sector of the target. The list of the
  // sectors does not change, so the tab of the browser does not read it again.
  const loadGalaxy = useCallback(() => map.galaxy(), [map]);
  const galaxyRead = useRead(loadGalaxy, true, false);

  // Foreign fleets the player sees on the map: an attack names one of them (task 00064).
  const loadVisible = useCallback(() => fleetApi.fleetsInFlight(), [fleetApi]);
  const visibleRead = useRead(loadVisible, true, false);

  // The fleet the plan is made for: its ships give the speed of the flight.
  const chosenFleet = useMemo(() => fleets.find((entry) => entry.id === fleetId) ?? null, [fleets, fleetId]);

  // The projects of the ships of the fleet: they give the mass and the push of every ship, and so
  // the speed of the fleet. The list of the projects does not change, so the tab of the browser does
  // not read it again.
  const loadDesigns = useCallback(() => fleetApi.designs(), [fleetApi]);
  const designsRead = useRead(loadDesigns, chosenFleet !== null, false);

  // The catalog of the ships: it names the group of every module, and so it tells whether a ship
  // of the fleet carries a module of extraction. The catalog does not change, so the tab of the
  // browser does not read it again.
  const loadCatalog = useCallback(
    () => (chosenFleet === null ? Promise.resolve(null) : fleetApi.shipCatalog(chosenFleet.homePlanetId)),
    [fleetApi, chosenFleet],
  );
  const catalogRead = useRead(loadCatalog, chosenFleet !== null, false);

  // What the holds of the fleet carry now: an unload starts with it, and a load is checked against its room.
  // The hold is read once, when the fleet is chosen (task 00057).
  const loadHold = useCallback(() => (fleetId === null ? Promise.resolve(null) : fleetApi.fleetHold(fleetId)), [fleetApi, fleetId]);
  const holdRead = useRead(loadHold, fleetId !== null, false);
  const baseHold = useMemo(() => holdContentOf(holdRead.data), [holdRead.data]);
  const resourceWeights = useMemo(() => resourceWeightsOf(holdRead.data), [holdRead.data]);

  // The names and the weights of the modules, from the catalog, for the lists of the load and of the unload.
  const partNames = useMemo(() => new Map((catalogRead.data?.modules ?? []).map((module) => [module.id, module.nameKey])), [catalogRead.data]);
  const partWeights = useMemo(() => new Map((catalogRead.data?.modules ?? []).map((module) => [module.id, module.weight])), [catalogRead.data]);
  const holdCapacity = holdRead.data?.capacity ?? chosenFleet?.holdCapacity ?? null;

  // Whether the fleet may extract: one of its ships has a module of extraction. The order of
  // extraction is offered only then.
  const mayExtract = useMemo(
    () => fleetExtracts(chosenFleet, designsRead.data ?? [], catalogRead.data),
    [chosenFleet, designsRead.data, catalogRead.data],
  );
  const scanCapabilities = useMemo(() => fleetScanCapabilities(chosenFleet, designsRead.data ?? [], catalogRead.data), [chosenFleet, designsRead.data, catalogRead.data]);

  // The sector the fleet stands in: it is the sector of the target of every new order.
  const fleetSectorId = useMemo(() => chosenFleet?.sectorId ?? sectorId, [chosenFleet, sectorId]);

  const [orders, setOrders] = useState<DraftOrder[]>(() => draftOf(plan, seed, fleetSectorId));

  // The plan the target of the map extends: the plan of the chosen fleet that is not carried out to its end.
  // When the plans come or the player chooses another fleet, the window starts with the orders of that plan
  // and the orders of the target after them (the pattern of a state that follows a prop, without an effect).
  const extendKey = extendsPlan && plansRead.data !== null ? fleetId : undefined;
  const [appliedKey, setAppliedKey] = useState<number | null | undefined>(undefined);
  const [extended, setExtended] = useState<FlightPlan | null>(null);

  if (extendKey !== appliedKey) {
    const existing = extendKey === undefined || extendKey === null
      ? null
      : plansRead.data?.find((entry) => entry.fleetId === extendKey && entry.stateCode !== finishedPlanState) ?? null;

    setAppliedKey(extendKey);

    if (extendKey !== undefined) {
      setExtended(existing);
      setIntercept(existing?.intercept === true);
      setOrders([...draftOf(existing, null, fleetSectorId), ...draftOf(null, seed, fleetSectorId)]);
    }
  }

  // The times of the flights and the forecast of the extraction (what the holds carry after every order of
  // extraction) are counted by the server in one request for the whole plan, over the orders of the window as
  // they are now, a moment after the player stops changing them. A long plan asks once, not once an order.
  const draftKey = useMemo(
    () =>
      fleetId !== null && orders.some((order) => order.typeCode === 'mine' || timedOrders.includes(order.typeCode))
        ? JSON.stringify([fleetId, toOrderInputs(orders)])
        : null,
    [fleetId, orders],
  );
  const settledDraftKey = useDebounced(draftKey, draftEstimateDelayMs);
  const loadDraft = useCallback(async () => {
    if (settledDraftKey === null) {
      return null;
    }

    const [estimateFleetId, inputs] = JSON.parse(settledDraftKey) as [number, FlightPlanOrderInput[]];

    return { key: settledDraftKey, estimate: await fleetApi.draftEstimate(estimateFleetId, inputs) };
  }, [fleetApi, settledDraftKey]);
  const draftRead = useRead(loadDraft, settledDraftKey !== null, false);

  // The answer belongs to the orders it was counted for: while the player changes them, the old answer is not
  // shown under orders it does not describe.
  const draftCurrent = draftRead.data !== null && draftRead.data.key === draftKey;
  const mineByPosition = useMemo(
    () => new Map(draftCurrent ? (draftRead.data?.estimate.mines ?? []).map((entry) => [entry.position, entry] as const) : []),
    [draftCurrent, draftRead.data],
  );
  const timeByPosition = useMemo(
    () => new Map(draftCurrent ? (draftRead.data?.estimate.times ?? []).map((entry) => [entry.position, entry] as const) : []),
    [draftCurrent, draftRead.data],
  );
  const draftFailed = draftRead.failed && settledDraftKey === draftKey;

  // The maps of the sectors and of the systems the orders name, read once for all the orders of the window.
  const views = useMemo(() => planMapViews(map), [map]);
  const editing = plan !== null || extended !== null;

  // The orders the modules of the fleet open: the hyperflight, the jump and the scan are offered only to a fleet that
  // has the module (task 00058).
  const openedOrders = useMemo(
    () => fleetOpenedOrders(chosenFleet, designsRead.data ?? [], catalogRead.data),
    [chosenFleet, designsRead.data, catalogRead.data],
  );

  // The types of the orders the player may choose: the order of extraction is hidden from a fleet that may not
  // extract, and an order a module opens is hidden from a fleet without the module. A plan that is being changed
  // keeps the type of an order it holds, so a type stays in the list as long as the plan holds an order of it.
  const offeredTypes = useMemo(
    () =>
      orderTypes.filter((type) => {
        if (orders.some((order) => order.typeCode === type.code)) {
          return true;
        }

        if (type.code === 'mine') {
          return mayExtract;
        }

        // The colonization is opened by the colony module in the hold of the fleet (task 00073);
        // the server says which orders the fleet may be given.
        if (type.code === 'colonize') {
          return holdRead.data?.availableOrders?.includes('colonize') === true;
        }

        return !moduleOrders.includes(type.code) || openedOrders.has(type.code);
      }),
    [holdRead.data, mayExtract, openedOrders, orders],
  );

  // The home body of the fleet: the return of the fleet goes back to it.
  const homeName = useMemo(() => {
    const entry = fleets.find((item) => item.id === fleetId);
    const home = entry === undefined ? undefined : bodies.find((item) => item.planetId === entry.homePlanetId);

    return home?.name?.trim() || (entry === undefined ? null : String(entry.homePlanetId));
  }, [bodies, fleetId, fleets]);

  const attackTargets = useMemo(() => {
    const seen = visibleRead.data;
    const foreign = [...(seen?.visibleFleets ?? []), ...(seen?.visibleStationed ?? [])];
    const named: { fleetId: number; name: string; ownerPlayerId: string }[] = [];

    for (const entry of foreign) {
      if (!entry.ownerPlayerId || named.some((known) => known.fleetId === entry.fleetId)) {
        continue;
      }

      named.push({ fleetId: entry.fleetId, name: entry.name, ownerPlayerId: entry.ownerPlayerId });
    }

    return named;
  }, [visibleRead.data]);

  const needsFleet = fleetId === null;
  const ready = fleetId !== null && orders.length > 0;

  const addOrder = () => {
    setOrders((current) => [
      ...current,
      {
        typeCode: 'fly',
        targetKind: 'point',
        // The sector of the fleet is the sector of the target by default.
        targetSectorId: fleetSectorId,
        targetSystemId: null,
        targetObjectId: null,
        target: '',
        durationMinutes: '',
        items: [],
      },
    ]);
  };

  const changeOrder = (index: number, patch: Partial<DraftOrder>) => {
    setOrders((current) => {
      // A changed hyperflight or jump of a saved group drops the flights to and from the edges that go
      // with it: the server spreads the changed command over its legs again (task 00072).
      const changed = current[index];
      const group = changed?.leg === 'ftl' ? changed.groupKey ?? null : null;
      const updated = current.map((order, place) => {
        if (place !== index) {
          return order;
        }

        const next = { ...order, ...patch };
        const fields = orderTypes.find((type) => type.code === next.typeCode)?.fields;

        // A command of a saved group that the player changes is a command of its own from now on
        // (task 00072): the server spreads a changed hyperflight or jump over its legs again.
        if (order.groupKey) {
          next.groupKey = null;
          next.leg = null;
        }

        // A new type of a load or an unload starts its list anew: an unload with everything the holds carry (or are
        // meant to carry after the loads before it), a load with nothing, and any other type with no list (task 00057).
        if (patch.typeCode !== undefined && patch.typeCode !== order.typeCode) {
          next.items = patch.typeCode === 'unload' ? unloadDefaults(holdBefore(current, index, baseHold)) : [];
        }

        // The fields of the type that are gone carry nothing: an order of a type without a target
        // names no target, and an order that does not last has no duration.
        if (fields && !fields.target) {
          next.targetKind = 'point';
          next.target = '';
          next.targetSectorId = null;
          next.targetSystemId = null;
          next.targetObjectId = null;
        }

        if (fields && !fields.duration) {
          next.durationMinutes = '';
        }

        if (fields && !fields.cargo) {
          next.items = [];
        }

        return next;
      });

      return group === null ? updated : updated.filter((order, place) => place === index || order.groupKey !== group);
    });
  };

  // Removing the hyperflight or the jump of a saved group removes the flights to and from the edges
  // that go with it (task 00072); any other command is removed alone.
  const removeOrder = (index: number) => {
    setOrders((current) => {
      const removed = current[index];
      const group = removed?.leg === 'ftl' ? removed.groupKey ?? null : null;

      return current.filter((order, place) => place !== index && (group === null || order.groupKey !== group));
    });
  };

  const moveOrder = (index: number, step: number) => {
    setOrders((current) => {
      const next = [...current];
      const to = index + step;

      if (to < 0 || to >= next.length) {
        return current;
      }

      const moved = next[index]!;

      next[index] = next[to]!;
      next[to] = moved;

      return next;
    });
  };

  const write = (done: (fleetId: number, orders: FlightPlanOrderInput[], intercept: boolean) => void) => {
    if (fleetId === null) {
      return;
    }

    // Only the type of an order decides what is checked: a type without a target names none.
    const needsTarget = (order: DraftOrder): boolean => {
      const type = orderTypes.find((entry) => entry.code === order.typeCode);

      return type === undefined || type.fields.target === true;
    };

    // A point of the space is written as three numbers, so the text is read before the plan is sent.
    const bad = orders.some(
      (order) => needsTarget(order) && order.targetKind === 'point' && order.target !== '' && readAxes(order.target) === null,
    );

    // A target of a place names the place: a planet needs a sector, a system and a body, and an
    // object needs a sector and a body.
    const unknown = orders.some((order) => {
      if (!needsTarget(order) || order.targetKind === 'point') {
        return false;
      }

      // The edge of a system is named by its sector and its system (task 00072).
      if (order.targetKind === 'system') {
        return order.targetSectorId === null || order.targetSystemId === null;
      }

      if (order.targetKind === 'planet') {
        return order.targetSectorId === null || order.targetSystemId === null || order.targetObjectId === null;
      }

      return order.targetSectorId === null || order.targetObjectId === null;
    });

    // An order of a load and of an unload needs its list whole: every item names a thing and an amount (task 00057).
    const cargoOrders = orders.filter((order) => order.typeCode === 'load' || order.typeCode === 'unload');
    const cargoWrong = cargoOrders.some((order) => !cargoItemsValid(order.items));

    // An attack names a foreign fleet the player sees (task 00064).
    const attackWrong = orders.some((order) => {
      if (order.typeCode !== 'attack') {
        return false;
      }

      const fleetNumber = Number(order.targetFleetId);

      return !Number.isFinite(fleetNumber) || fleetNumber <= 0 || (order.targetPlayerId ?? '') === '';
    });

    // A load heavier than the room left in the holds does not stop the plan: the fleet loads what the
    // stock has and the holds take (author's rule, 14.11.2026), so the fields of the order only warn.
    setCoordinatesBad(bad);
    setTargetBad(unknown);
    setCargoBad(cargoWrong);
    setAttackBad(attackWrong);

    if (!bad && !unknown && !cargoWrong && !attackWrong) {
      done(fleetId, toOrderInputs(orders), intercept);
    }
  };

  const orderRows = useMemo(
    () =>
      orders.map((order, index) => {
        // The fields of the type of the order are looked up in the whole list of the types, not in
        // the offered ones: a plan that is being changed may hold an order of extraction even when
        // the fleet may not extract now.
        const type = orderTypes.find((entry) => entry.code === order.typeCode);

        return {
          order,
          index,
          fields: type?.fields ?? { target: true },
        };
      }),
    [orders],
  );

  return (
    <FleetDialog
      actions={
        <>
          <button className="btn fl-btn" onClick={onClose} type="button">
            {t('fleets.cancel')}
          </button>
          <button className="btn btn--secondary" disabled={busy || !ready} onClick={() => write(onExecute)} title={ready ? undefined : t('plan.executeNeedsOrders')} type="button">
            {t('plan.execute')}
          </button>
          <button className="btn btn--primary" disabled={busy || !ready} onClick={() => write(onSave)} type="button">
            {editing ? t('plan.edit') : t('plan.save')}
          </button>
        </>
      }
      onClose={onClose}
      title={editing ? t('plan.editTitle') : t('plan.createTitle')}
    >
      <div className="fl-field fl-field--row">
        <label className="fl-label" htmlFor="plan-fleet">
          {t('plan.chooseFleet')}
        </label>
        {fleets.length === 0 ? (
          <p className="fl-note">{t('plan.noFleets')}</p>
        ) : (
          <select
            className="fl-input"
            id="plan-fleet"
            onChange={(event) => setFleetId(Number(event.target.value))}
            value={fleetId ?? ''}
          >
            {fleetId === null ? <option disabled value="">{t('plan.chooseFleet')}</option> : null}
            {fleets.map((fleet) => (
              <option key={fleet.id} value={fleet.id}>
                {fleet.name} · {t('fleets.shipsCount', { count: fleet.ships.length })}
              </option>
            ))}
          </select>
        )}
      </div>

      <div className="fl-field fl-field--row">
        <label className="fl-label" htmlFor="plan-intercept">
          <input
            checked={intercept}
            id="plan-intercept"
            onChange={(event) => setIntercept(event.target.checked)}
            type="checkbox"
          />
          {t('plan.intercept')}
        </label>
      </div>

      <div className="fl-field">
        <span className="fl-label">{t('plan.orders')}</span>
        {orders.length === 0 ? (
          <p className="fl-note">{t('plan.noOrders')}</p>
        ) : (
          <ul className="pl-orders">
            {orderRows.map(({ order, index, fields }) => (
              <li className="pl-order" key={index}>
                <div className="pl-order__fields">
                  <div className="pl-order__row">
                    <label className="fl-label" htmlFor={`plan-order-type-${index}`}>
                      {t('plan.orderType')}
                    </label>
                    <select
                      className="fl-input"
                      id={`plan-order-type-${index}`}
                      onChange={(event) => changeOrder(index, { typeCode: event.target.value })}
                      value={order.typeCode}
                    >
                      {offeredTypes.map((type) => (
                        <option key={type.code} value={type.code}>
                          {t(type.label)}
                        </option>
                      ))}
                    </select>
                  </div>

                  {order.typeCode === 'return' ? (
                    <div className="pl-order__row">
                      <label className="fl-label" htmlFor={`plan-order-home-${index}`}>
                        {t('plan.home')}
                      </label>
                      <input
                        className="fl-input"
                        id={`plan-order-home-${index}`}
                        readOnly
                        value={homeName ?? ''}
                      />
                    </div>
                  ) : null}

                  {order.typeCode === 'return' ? (
                    <FlightPlanTime estimate={timeByPosition.get(index + 1) ?? null} failed={draftFailed} />
                  ) : null}

                  {order.typeCode === 'mine' ? (
                    <FlightMineTime
                      durationMinutes={order.durationMinutes}
                      estimate={mineByPosition.get(index + 1) ?? null}
                      estimateFailed={draftFailed}
                      id={String(index)}
                      onChange={(durationMinutes) => changeOrder(index, { durationMinutes })}
                    />
                  ) : null}
                  {order.typeCode === 'scan' && scanCapabilities ? <p className="fl-note">{t('plan.scanDetails', { radius: scanCapabilities.radius, duration: formatDuration(language, scanCapabilities.duration) })}</p> : null}
                  {order.typeCode === 'colonize' ? (
                    <>
                      <p className="fl-note">{t('plan.colonize.hint')}</p>
                      {holdRead.data?.planetLimit ? (
                        <p className="fl-note">{t('plan.colonize.planets', { owned: holdRead.data.ownedPlanets ?? 0, allowed: holdRead.data.planetLimit })}</p>
                      ) : null}
                    </>
                  ) : null}

                  {fields.cargo && (order.typeCode === 'load' || order.typeCode === 'unload') ? (
                    <FlightCargoFields
                      capacity={holdCapacity}
                      content={holdBefore(orders, index, baseHold)}
                      id={String(index)}
                      items={order.items}
                      onChange={(items) => changeOrder(index, { items })}
                      partNames={partNames}
                      partWeights={partWeights}
                      resourceWeights={resourceWeights}
                      planetId={planetBefore(orders, index, chosenFleet, bodies)}
                      typeCode={order.typeCode}
                    />
                  ) : null}

                  {fields.attack ? (
                    <div className="fl-field">
                      <label className="fl-label" htmlFor={`plan-order-attack-${index}`}>
                        {t('plan.attack.target')}
                      </label>
                      {attackTargets.length === 0 && (order.targetFleetId ?? '') === '' ? (
                        <p className="fl-note">{t('plan.attack.none')}</p>
                      ) : (
                        <select
                          className="fl-input"
                          id={`plan-order-attack-${index}`}
                          onChange={(event) => {
                            const chosen = attackTargets.find((target) => String(target.fleetId) === event.target.value);

                            changeOrder(index, {
                              targetFleetId: event.target.value,
                              targetPlayerId: chosen?.ownerPlayerId ?? order.targetPlayerId ?? '',
                            });
                          }}
                          value={order.targetFleetId ?? ''}
                        >
                          <option value="">{t('plan.attack.target')}</option>
                          {(order.targetFleetId ?? '') !== '' && !attackTargets.some((target) => String(target.fleetId) === order.targetFleetId) ? (
                            <option value={order.targetFleetId}>{order.targetFleetId}</option>
                          ) : null}
                          {attackTargets.map((target) => (
                            <option key={target.fleetId} value={target.fleetId}>
                              {`${target.name} · ${target.fleetId}`}
                            </option>
                          ))}
                        </select>
                      )}
                    </div>
                  ) : null}

                  {fields.target ? (
                    <FlightTargetFields
                      id={String(index)}
                      onChange={(patch) => changeOrder(index, patch)}
                      sectors={galaxyRead.data?.sectors ?? []}
                      time={estimateTargetOf({ kind: order.targetKind, sectorId: order.targetSectorId, objectId: order.targetObjectId, point: order.target, systemId: order.targetSystemId }) === null ? null : timeByPosition.get(index + 1) ?? null}
                      timeFailed={draftFailed}
                      views={views}
                      value={{
                        targetKind: order.targetKind,
                        targetSectorId: order.targetSectorId,
                        targetSystemId: order.targetSystemId,
                        targetObjectId: order.targetObjectId,
                        target: order.target,
                      }}
                    />
                  ) : null}
                </div>

                <div className="pl-order__tools">
                  <button
                    aria-label={t('plan.moveUp')}
                    className="btn fl-btn fl-btn--small pl-tool"
                    disabled={index === 0}
                    onClick={() => moveOrder(index, -1)}
                    type="button"
                  >
                    <GameIcon name="arrowUp" size={14} />
                  </button>
                  <button
                    aria-label={t('plan.moveDown')}
                    className="btn fl-btn fl-btn--small pl-tool"
                    disabled={index === orders.length - 1}
                    onClick={() => moveOrder(index, 1)}
                    type="button"
                  >
                    <GameIcon name="arrowDown" size={14} />
                  </button>
                  <button
                    aria-label={t('plan.removeOrder')}
                    className="btn fl-btn fl-btn--small pl-tool fl-btn--danger-solid"
                    onClick={() => removeOrder(index)}
                    type="button"
                  >
                    <GameIcon name="close" size={14} />
                  </button>
                </div>
              </li>
            ))}
          </ul>
        )}
        <button className="btn fl-btn fl-btn--small" onClick={addOrder} type="button">
          <GameIcon name="mapPlus" size={16} />
          {t('plan.addOrder')}
        </button>
        {coordinatesBad ? <p className="pl-error">{t('plan.coordinatesBad')}</p> : null}
        {targetBad ? <p className="pl-error">{t('plan.targetUnknown')}</p> : null}
        {cargoBad ? <p className="pl-error">{t('plan.cargo.itemsRequired')}</p> : null}
        {attackBad ? <p className="pl-error">{t('plan.attack.required')}</p> : null}
      </div>

      {needsFleet ? <p className="fl-note">{t('plan.fleetRequired')}</p> : null}
      {error ? <Alert kind="error">{error}</Alert> : null}
    </FleetDialog>
  );
}

/**
 * The body the fleet stands on when an order begins, as far as the orders before it tell (task 00057): the home
 * body after a return, a body of the player the last flight goes to, and the body the fleet stands on now when no
 * order before moves it. A flight to a point or to a free object, or to a body that is not the player's, leaves the
 * body unknown: a fleet there cannot load, and the window shows the whole list of resources.
 *
 * @param orders The orders of the window.
 * @param index The position of the order.
 * @param fleet The fleet the plan is made for.
 * @param bodies The bodies of the player.
 * @returns The body, or `null` when the window does not know it.
 */
function planetBefore(
  orders: readonly DraftOrder[],
  index: number,
  fleet: Fleet | null,
  bodies: readonly { planetId: number }[],
): number | null {
  for (let place = index - 1; place >= 0; place -= 1) {
    const order = orders[place]!;

    if (order.typeCode === 'return') {
      return fleet?.homePlanetId ?? null;
    }

    if (order.typeCode === 'attack') {
      return null;
    }

    if (order.typeCode === 'fly' || order.typeCode === 'hyperfly' || order.typeCode === 'jump') {
      return order.targetKind === 'planet' && order.targetObjectId !== null && bodies.some((body) => body.planetId === order.targetObjectId)
        ? order.targetObjectId
        : null;
    }
  }

  return fleet !== null && fleet.planetId > 0 ? fleet.planetId : null;
}

/**
 * The orders the window starts with: the orders of the plan that is being changed, or the one
 * order the map gave.
 *
 * @param plan The plan that is being changed, or `null`.
 * @param seed The target the map gave, or `null`.
 * @param sectorId The sector the fleets stand in; it is the sector of the target by default.
 * @returns The orders the window holds.
 */
function draftOf(plan: FlightPlan | null, seed: FlightPlanSeed | null, sectorId: number | null): DraftOrder[] {
  if (plan) {
    // A saved hyperflight or jump is a set of real commands (task 00072): the flight to the edge of
    // the system, the hyperflight or the jump, and the flight to the target. Every one names its own
    // end, so the window shows them as they are, and they remember the group they belong to.
    return plan.orders.map((order: FlightPlanOrder) => ({
      typeCode: order.typeCode,
      groupKey: order.groupKey ?? null,
      leg: order.leg ?? null,
      ...(order.typeCode === 'attack' ? readAttackTarget(order.parameters) : {}),
      targetKind: order.targetKind === 'point' ? 'point' : order.targetKind === 'planet' ? 'planet' : order.targetKind === 'system' ? 'system' : 'object',
      targetSectorId: order.targetSectorId > 0 ? order.targetSectorId : sectorId,
      targetSystemId: order.targetSystemId > 0 ? order.targetSystemId : null,
      targetObjectId: order.targetObjectId > 0 ? order.targetObjectId : null,
      target: order.targetKind === 'point' ? `${order.targetX}, ${order.targetY}, ${order.targetZ}` : '',
      durationMinutes: order.durationSeconds > 0 ? String(Math.round(order.durationSeconds / 60)) : '',
      items: order.typeCode === 'load' || order.typeCode === 'unload' ? readCargoItems(order.parameters) : [],
    }));
  }

  if (seed) {
    const isPoint = seed.targetObjectId === undefined && seed.targetSystemId === undefined;
    const kind: TargetKind = seed.targetKind ?? (isPoint ? 'point' : seed.targetSystemId === undefined ? 'object' : 'planet');

    const flight: DraftOrder = {
      typeCode: 'fly',
      targetKind: kind,
      targetSectorId: seed.targetSectorId ?? sectorId,
      targetSystemId: seed.targetSystemId ?? null,
      targetObjectId: seed.targetObjectId ?? null,
      target: isPoint ? `${seed.targetX ?? 0}, ${seed.targetY ?? 0}, ${seed.targetZ ?? 0}` : '',
      durationMinutes: '',
      items: [],
    };

    // The extraction names no target: it works where the flight before it brings the fleet, and without a time it
    // lasts while the holds have room and the place has something to give.
    const mining: DraftOrder[] = seed.mine === true
      ? [{ typeCode: 'mine', targetKind: 'point', targetSectorId: null, targetSystemId: null, targetObjectId: null, target: '', durationMinutes: '', items: [] }]
      : [];

    return [flight, ...mining];
  }

  return [];
}
