import { useCallback, useEffect, useRef, useState } from 'react';
import { battlePhases, combatEventTypes, type BattleSegment, type BattleView, type CombatApi } from '../../../api/combatApi';
import { combatConfig } from '../../../config/combat';
import { useReloadOnVisible } from '../tabVisibility';
import { rememberEnemies, type LastKnownEnemy } from './model/lastKnown';

/**
 * What the screen knows of a battle from the server.
 */
export interface BattleRead {
  /** The battle as the side of the player sees it now, or `null` before the first answer. */
  view: BattleView | null;
  /** Whether the first read failed. */
  failed: boolean;
  /** The code the server refused with, when the first read failed. */
  failure: string | null;
  /** Takes the answer of a command as the newest state, so a read that was still on its way does not overwrite it. */
  receive: (promise: Promise<BattleView>) => Promise<BattleView>;
  /** Reads the battle again. */
  reload: () => Promise<void>;
  /** The cycles that are counted, by number. */
  segments: ReadonlyMap<number, BattleSegment>;
  /** Asks for the segment of a cycle, once. */
  wantSegment: (cycle: number | null) => void;
  /** What the side has seen of the enemy so far. */
  lastKnown: ReadonlyMap<number, LastKnownEnemy>;
}

/**
 * Reads a battle and keeps it up to date (task 00069). The first state is one read; the next ones come only after an event
 * of the server (a phase changed, a cycle is counted, the battle is over), as one read of the battle, and the segment of a
 * cycle is read once when the screen asks for it. Nothing is read on a timer.
 *
 * @param api The battle interface.
 * @param battleId The battle.
 * @param listen Whether to listen to the events; a battle that is over has no more, so it is never listened to.
 */
export function useBattleRead(api: CombatApi, battleId: number, listen: boolean): BattleRead {
  const [view, setView] = useState<BattleView | null>(null);
  const [failure, setFailure] = useState<string | null>(null);
  const [segments, setSegments] = useState<ReadonlyMap<number, BattleSegment>>(new Map());
  const [lastKnown, setLastKnown] = useState<ReadonlyMap<number, LastKnownEnemy>>(new Map());
  const stamp = useRef(0);
  const applied = useRef(0);
  const asked = useRef(new Set<number>());
  const timer = useRef<ReturnType<typeof setTimeout> | null>(null);

  const apply = useCallback((mine: number, next: BattleView) => {
    if (mine < applied.current) {
      return;
    }

    applied.current = mine;
    setView(next);
    setFailure(null);
    setLastKnown((known) => rememberEnemies(known, next));
  }, []);

  const receive = useCallback(
    (promise: Promise<BattleView>) => {
      const mine = ++stamp.current;

      return promise.then((next) => {
        apply(mine, next);

        return next;
      });
    },
    [apply],
  );

  const reload = useCallback(async () => {
    const mine = ++stamp.current;

    try {
      apply(mine, await api.battle(battleId));
    } catch (error) {
      if (mine >= applied.current) {
        setFailure(error instanceof Error ? error.message : 'unknown');
      }
    }
  }, [api, battleId, apply]);

  useEffect(() => {
    void reload();

    return () => {
      stamp.current += 1;
    };
  }, [reload]);

  useReloadOnVisible(reload);

  const over = view?.phase === battlePhases.finished;

  useEffect(() => {
    if (!listen || over) {
      return undefined;
    }

    const stop = api.subscribe((event) => {
      if (event.type !== combatEventTypes.reconnected && event.battleId !== battleId) {
        return;
      }

      // A burst of events is one read.
      if (timer.current !== null) {
        clearTimeout(timer.current);
      }

      timer.current = setTimeout(() => {
        timer.current = null;
        void reload();
      }, combatConfig.eventReadDelayMs);
    });

    return () => {
      stop();

      if (timer.current !== null) {
        clearTimeout(timer.current);
        timer.current = null;
      }
    };
  }, [api, battleId, listen, over, reload]);

  const wantSegment = useCallback(
    (cycle: number | null) => {
      if (cycle === null || cycle < 0 || asked.current.has(cycle)) {
        return;
      }

      asked.current.add(cycle);
      api.segment(battleId, cycle).then(
        (segment) => setSegments((known) => new Map(known).set(cycle, segment)),
        () => asked.current.delete(cycle),
      );
    },
    [api, battleId],
  );

  return { view, failed: view === null && failure !== null, failure, receive, reload, segments, wantSegment, lastKnown };
}
