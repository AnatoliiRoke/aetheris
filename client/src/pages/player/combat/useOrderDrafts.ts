import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import type { BattleSquadron, BattleView, RoutePoint, SquadronOrder } from '../../../api/combatApi';
import { combatConfig } from '../../../config/combat';
import { ApiError } from '../../../api/http';
import {
  pendingOrders,
  settleDrafts,
  updateOrder,
  withBehavior,
  withDroneCommand,
  withFocus,
  withMovedPoint,
  withPlace,
  withPoint,
  withRetreat,
  withTargetRule,
  withoutPoint,
  withoutRoute,
  type Drafts,
} from './model/draft';

const orderTooSoon = 'combat_order_too_soon';

/**
 * The orders the player is writing (task 00069): the changes are kept as drafts and sent as one request after a pause,
 * or at once when the player says «ready». The drafts are the player's until the server holds the same.
 */
export interface OrderDrafts {
  drafts: Drafts;
  /** The code of the refusal of the last send, or `null`. */
  refusal: string | null;
  /** Whether a send is on its way. */
  sending: boolean;
  /** Puts a change of one squadron into the drafts. */
  edit: (squadron: BattleSquadron, update: (order: SquadronOrder) => SquadronOrder) => void;
  addPoint: (squadron: BattleSquadron, point: RoutePoint) => void;
  movePoint: (squadron: BattleSquadron, index: number, point: RoutePoint) => void;
  removePoint: (squadron: BattleSquadron, index: number) => void;
  clearRoute: (squadron: BattleSquadron) => void;
  setBehavior: (squadron: BattleSquadron, code: string) => void;
  setTargetRule: (squadron: BattleSquadron, code: string) => void;
  setFocus: (squadron: BattleSquadron, shipId: number | null) => void;
  toggleDrone: (squadron: BattleSquadron, command: string) => void;
  setRetreat: (squadron: BattleSquadron, retreat: boolean) => void;
  place: (squadron: BattleSquadron, deployX: number, deployY: number) => void;
  /** Sends the drafts now; resolves when the server has answered. */
  flush: () => Promise<void>;
}

/**
 * Keeps the orders a player writes and sends them.
 *
 * @param view The battle as the server holds it.
 * @param enabled Whether the player may give orders now.
 * @param send Sends the orders and gives the answer to the screen as the newest state.
 */
export function useOrderDrafts(view: BattleView | null, enabled: boolean, send: (orders: SquadronOrder[]) => Promise<BattleView>): OrderDrafts {
  const [stored, setDrafts] = useState<Drafts>({});
  const [refusal, setRefusal] = useState<string | null>(null);
  const [sending, setSending] = useState(false);
  const timer = useRef<ReturnType<typeof setTimeout> | null>(null);
  const retries = useRef(0);
  const inFlight = useRef<Promise<void> | null>(null);
  const again = useRef<() => void>(() => undefined);

  // The state of the server is newer than the drafts that say the same: they are dropped when read.
  const drafts = useMemo(() => (view === null ? stored : settleDrafts(stored, view)), [stored, view]);
  const latest = useRef({ drafts, view, send });

  useEffect(() => {
    latest.current = { drafts, view, send };
  }, [drafts, view, send]);

  const run = useCallback(async (): Promise<void> => {
    const { drafts: current, view: held, send: post } = latest.current;

    if (held === null) {
      return;
    }

    const orders = pendingOrders(current, held);

    if (orders.length === 0) {
      return;
    }

    setSending(true);

    try {
      const next = await post(orders);

      retries.current = 0;
      setRefusal(null);
      setDrafts((now) => settleDrafts(now, next));
    } catch (error) {
      const code = error instanceof ApiError ? error.code : error instanceof Error ? error.message : 'unknown';

      // The orders came faster than the rules allow: they stay in the drafts and go again after a pause.
      if (code === orderTooSoon && retries.current < combatConfig.autosaveRetryLimit) {
        retries.current += 1;
        timer.current = setTimeout(() => again.current(), combatConfig.autosaveDelayMs);
      } else {
        setRefusal(code);
        retries.current = 0;
      }
    } finally {
      setSending(false);
    }
  }, []);

  useEffect(() => {
    again.current = () => void run();
  }, [run]);

  const flush = useCallback(async (): Promise<void> => {
    if (timer.current !== null) {
      clearTimeout(timer.current);
      timer.current = null;
    }

    // A send in progress is awaited, so the drafts written after it go in the next one.
    await inFlight.current;
    inFlight.current = run();
    await inFlight.current;
    inFlight.current = null;
  }, [run]);

  // Every change of the drafts restarts the pause before the send.
  useEffect(() => {
    if (!enabled || view === null || pendingOrders(drafts, view).length === 0) {
      return undefined;
    }

    timer.current = setTimeout(() => {
      timer.current = null;
      void flush();
    }, combatConfig.autosaveDelayMs);

    return () => {
      if (timer.current !== null) {
        clearTimeout(timer.current);
        timer.current = null;
      }
    };
  }, [drafts, enabled, view, flush]);

  const edit = useCallback(
    (squadron: BattleSquadron, update: (order: SquadronOrder) => SquadronOrder) => {
      if (!enabled || view === null) {
        return;
      }

      const phase = view.phase;

      setRefusal(null);
      setDrafts((current) => updateOrder(current, squadron, phase, update));
    },
    [enabled, view],
  );

  return {
    drafts,
    refusal,
    sending,
    edit,
    addPoint: (squadron, point) => edit(squadron, (order) => withPoint(order, point)),
    movePoint: (squadron, index, point) => edit(squadron, (order) => withMovedPoint(order, index, point)),
    removePoint: (squadron, index) => edit(squadron, (order) => withoutPoint(order, index)),
    clearRoute: (squadron) => edit(squadron, withoutRoute),
    setBehavior: (squadron, code) => edit(squadron, (order) => withBehavior(order, code)),
    setTargetRule: (squadron, code) => edit(squadron, (order) => withTargetRule(order, code)),
    setFocus: (squadron, shipId) => edit(squadron, (order) => withFocus(order, shipId)),
    toggleDrone: (squadron, command) => edit(squadron, (order) => withDroneCommand(order, command)),
    setRetreat: (squadron, retreat) => edit(squadron, (order) => withRetreat(order, retreat)),
    place: (squadron, deployX, deployY) => edit(squadron, (order) => withPlace(order, deployX, deployY)),
    flush,
  };
}
