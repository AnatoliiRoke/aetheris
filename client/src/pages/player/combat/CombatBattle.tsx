import { useCallback, useEffect, useMemo, useState, type ReactNode } from 'react';
import { battlePhases, type BattleView, type ShipHoldInput, type SquadronChange } from '../../../api/combatApi';
import type { CombatReferences } from '../../../api/scenarioApi';
import { useApi } from '../../../api/useApi';
import { Alert } from '../../../components/Alert';
import { useDocumentTitle } from '../../../components/useDocumentTitle';
import { combatConfig } from '../../../config/combat';
import { useI18n } from '../../../i18n/useI18n';
import { routes } from '../../../router/context';
import { Link } from '../../../router/Router';
import { useRouter } from '../../../router/useRouter';
import { useRead } from '../market/useRead';
import { reportRender } from '../renderProbe';
import { CombatField } from './CombatField';
import { orderOf } from './model/draft';
import { errorCode, errorKey } from './model/errors';
import { squadronLabels } from './model/labels';
import { buildLog, lossesIn } from './model/log';
import { buildSceneModel } from './model/scene';
import { zoneShares } from './model/zone';
import { CycleBrowser } from './panels/CycleBrowser';
import { EnemyList } from './panels/EnemyList';
import { FormationSwitcher } from './panels/FormationSwitcher';
import { HoldPanel } from './panels/HoldPanel';
import { LayerToggles } from './panels/LayerToggles';
import { LogPanel } from './panels/LogPanel';
import { PhaseBar } from './panels/PhaseBar';
import { SquadronList } from './panels/SquadronList';
import { SquadronPanel } from './panels/SquadronPanel';
import { useDeployData } from './panels/useDeployData';
import { FpsMeter } from './scene/FpsMeter';
import type { SceneCallbacks, SceneLayers } from './scene/types';
import { useBattleRead } from './useBattleRead';
import { useMediaQuery } from './useMediaQuery';
import { useOrderDrafts } from './useOrderDrafts';
import { FpsOverlay } from './FpsOverlay';
import { ghostsOf } from './model/lastKnown';

const defaultLayers: SceneLayers = { routes: true, myTracks: true, enemyTracks: false, ranges: true, fog: true, lastKnown: true };

type Tab = 'orders' | 'formations' | 'hold' | 'log';

/**
 * The battle screen (task 00069): the bar of the phase, the cards of the squadrons and of the enemies on both sides of the
 * field, the orders under it and, in the deployment, the formations and the division of the hold. In the mode of looking
 * (`view=1`, task 00070) there is no clock, no button and no order: the cycles are only read.
 *
 * Every state after the first comes from an event of the server; nothing is read on a timer. The orders the player writes
 * go to the server as one request after a pause.
 *
 * @param battleId The battle.
 * @param looking Whether the battle is only looked at.
 * @param perf Whether the frame rate meter is shown.
 */
export function CombatBattle({ battleId, looking, perf }: { battleId: number; looking: boolean; perf: boolean }) {
  reportRender('CombatBattle');

  const { t } = useI18n();
  const { combat, scenario, training } = useApi();
  const { navigate } = useRouter();
  const read = useBattleRead(combat, battleId, true);
  const { view } = read;
  const loadReferences = useCallback(() => scenario.combatReferences(), [scenario]);
  const references = useRead<CombatReferences>(loadReferences, true, false);
  const mobile = useMediaQuery(`(max-width: ${combatConfig.mobileMaxWidth}px)`);
  const meter = useMemo(() => (perf ? new FpsMeter() : undefined), [perf]);

  const [selectedId, setSelectedId] = useState<number | null>(null);
  const [layers, setLayers] = useState<SceneLayers>(defaultLayers);
  const [shown, setShown] = useState<number | null>(null);
  const [busy, setBusy] = useState(false);
  const [notice, setNotice] = useState<string | null>(null);
  const [holdRefusal, setHoldRefusal] = useState<string | null>(null);
  const [formationOf, setFormationOf] = useState<ReadonlyMap<number, number>>(new Map());
  const [tab, setTab] = useState<Tab>('orders');

  useDocumentTitle(t('combat.title'));

  const phase = view?.phase ?? battlePhases.finished;
  const current = view?.cycle ?? 0;
  const live = shown === null || shown >= current;
  // A battle that is only looked at opens on the last cycle that is counted.
  const shownCycle = shown ?? (looking && current > 0 ? current - 1 : current);
  const historical = shownCycle < current;
  const segmentCycle = historical ? shownCycle : current > 0 ? current - 1 : null;
  const segment = segmentCycle === null ? null : read.segments.get(segmentCycle) ?? null;
  const playing = view !== null && !looking && live && (phase === battlePhases.deploy || phase === battlePhases.orders);

  useEffect(() => {
    read.wantSegment(segmentCycle);
  }, [read, segmentCycle]);

  const sendOrders = useCallback((orders: Parameters<typeof combat.giveOrders>[1]) => read.receive(combat.giveOrders(battleId, orders)), [read, combat, battleId]);
  const orders = useOrderDrafts(view, playing, sendOrders);

  const squadronOf = (id: number) => view?.mySquadrons.find((entry) => entry.id === id);
  const labels = useMemo(() => (view === null ? new Map<number, string>() : squadronLabels(view, (number) => t('fleets.squadronN', { number }))), [view, t]);
  const fleetIds = useMemo(() => view?.formations.map((entry) => entry.fleetId) ?? [], [view]);
  const deploying = view !== null && phase === battlePhases.deploy && live;
  const deploy = useDeployData(deploying, fleetIds);

  const model = useMemo(
    () => (view === null ? null : buildSceneModel({ view, segment, historical, canOrder: playing, drafts: orders.drafts, lastKnown: read.lastKnown, selectedId, layers })),
    [view, segment, historical, playing, orders.drafts, read.lastKnown, selectedId, layers],
  );

  const run = useCallback(
    async (action: () => Promise<BattleView>): Promise<boolean> => {
      setBusy(true);
      setNotice(null);

      try {
        await read.receive(action());

        return true;
      } catch (error) {
        setNotice(t(errorKey(errorCode(error))));

        return false;
      } finally {
        setBusy(false);
      }
    },
    [read, t],
  );

  const callbacks = useMemo<SceneCallbacks>(
    () => ({
      onSelect: setSelectedId,
      onAddPoint: (id, point) => {
        const squadron = view?.mySquadrons.find((entry) => entry.id === id);

        if (squadron !== undefined) {
          orders.addPoint(squadron, point);
        }
      },
      onMovePoint: (id, index, point) => {
        const squadron = view?.mySquadrons.find((entry) => entry.id === id);

        if (squadron !== undefined) {
          orders.movePoint(squadron, index, point);
        }
      },
      onRemovePoint: (id, index) => {
        const squadron = view?.mySquadrons.find((entry) => entry.id === id);

        if (squadron !== undefined) {
          orders.removePoint(squadron, index);
        }
      },
      onFocus: (shipId) => {
        const squadron = view?.mySquadrons.find((entry) => entry.id === selectedId);

        if (squadron !== undefined) {
          orders.setFocus(squadron, shipId);
        }
      },
      onPlace: (id, point) => {
        const squadron = view?.mySquadrons.find((entry) => entry.id === id);

        if (squadron !== undefined && view !== null) {
          const shares = zoneShares(view.myZone, point);

          orders.place(squadron, shares.along, shares.depth);
        }
      },
    }),
    [view, orders, selectedId],
  );

  if (view === null || model === null) {
    return (
      <p className="lead" role={read.failed ? 'alert' : 'status'}>
        {read.failed ? t('combat.loadFailed') : t('common.loading')}
      </p>
    );
  }

  const selected = squadronOf(selectedId ?? -1);
  const selectedMarker = model.squadrons.find((entry) => entry.id === selected?.id);
  const selectedOrder = selected === undefined ? null : orderOf(selected, orders.drafts, phase);
  const behaviors = references.data?.behaviors ?? [];
  const targetRules = references.data?.targetRules ?? [];
  const ghosts = live ? ghostsOf(read.lastKnown, view) : [];
  const log = buildLog(segment, combatConfig.logLines);
  const showFormations = deploying && !looking;
  const tabs: Tab[] = showFormations ? ['orders', 'formations', 'hold', 'log'] : ['orders', 'log'];
  const refusalText = orders.refusal === null ? null : t(errorKey(orders.refusal));

  const panels: Record<Tab, ReactNode> = {
    orders:
      selected === undefined || selectedOrder === null ? (
        <p className="fl-note">{t('combat.pickSquadron')}</p>
      ) : (
        <SquadronPanel
          actions={{
            onBehavior: (code) => orders.setBehavior(selected, code),
            onTargetRule: (code) => orders.setTargetRule(selected, code),
            onClearFocus: () => orders.setFocus(selected, null),
            onDrone: (command) => orders.toggleDrone(selected, command),
            onRetreat: (retreat) => orders.setRetreat(selected, retreat),
            onClearRoute: () => orders.clearRoute(selected),
            onSplit: (shipIds) => void run(() => combat.changeSquadrons(battleId, { action: 'split', squadronId: selected.id, shipIds } satisfies SquadronChange)),
            onMerge: (target) => void run(() => combat.changeSquadrons(battleId, { action: 'merge', squadronId: selected.id, targetSquadronId: target } satisfies SquadronChange)),
          }}
          behaviors={behaviors}
          busy={busy}
          disabled={!playing}
          hasCarrier={selectedMarker?.stats.hasCarrier ?? false}
          label={labels.get(selected.id) ?? ''}
          labels={labels}
          mates={view.mySquadrons.filter((entry) => entry.fleetId === selected.fleetId && entry.id !== selected.id)}
          order={selectedOrder}
          phase={phase}
          squadron={selected}
          targetRules={targetRules}
        />
      ),
    formations: showFormations ? (
      <FormationSwitcher
        busy={busy}
        disabled={!playing}
        fleetNames={deploy.fleetNames}
        formations={view.formations}
        onSave={(fleetId, formationId) => void run(() => combat.saveFormation({ battleId, fleetId, formationId }))}
        onSwitch={(fleetId, formationId) => {
          setSelectedId(null);
          void run(() => combat.switchFormation({ battleId, fleetId, formationId })).then((done) => {
            if (done) {
              setFormationOf((known) => new Map(known).set(fleetId, formationId));
            }
          });
        }}
        selected={formationOf}
      />
    ) : null,
    hold: showFormations ? (
      <div className="cb-stack">
        {view.formations.map((fleet) => (
          <HoldPanel
            busy={busy}
            disabled={!playing}
            fleetId={fleet.fleetId}
            fleetName={deploy.fleetNames.get(fleet.fleetId) ?? t('combat.fleetN', { id: fleet.fleetId })}
            key={fleet.fleetId}
            onApply={(fleetId, ships: ShipHoldInput[]) => {
              setHoldRefusal(null);
              void run(() => combat.splitHold({ battleId, fleetId, ships })).then((done) => {
                if (!done) {
                  setHoldRefusal(t('combat.error.combat_hold_over_capacity'));
                }
              });
            }}
            onAuto={(fleetId) => {
              const items = view.formations.find((entry) => entry.fleetId === fleetId)?.items ?? [];
              const formationId = formationOf.get(fleetId) ?? items.find((item) => item.isDefault)?.id ?? items[0]?.id;

              if (formationId !== undefined) {
                void run(() => combat.switchFormation({ battleId, fleetId, formationId }));
              }
            }}
            partKinds={deploy.partKinds}
            partNames={deploy.partNames}
            refusal={holdRefusal}
            shipNames={deploy.shipNames}
            squadrons={view.mySquadrons}
          />
        ))}
      </div>
    ) : null,
    log: <LogPanel cycle={segmentCycle === null ? null : segmentCycle + 1} entries={log} losses={lossesIn(segment)} />,
  };

  return (
    <div className="cb">
      <header className="cb-head">
        <PhaseBar
          busy={busy}
          looking={looking || !live}
          onExpired={() => void read.reload()}
          // The orders go first, and the answer of «ready» is stamped after them, so it is the newest state.
          onReady={(ready) => void orders.flush().then(() => run(() => combat.setReady(battleId, ready)))}
          view={view}
        />
        {current > 0 || looking ? <CycleBrowser current={current} max={view.maxCycles} onShow={setShown} shown={shownCycle} /> : null}
        {view.isTraining === true && phase !== battlePhases.finished && !looking ? (
          <button
            className="btn fl-btn fl-btn--danger"
            disabled={busy}
            onClick={() => {
              setBusy(true);
              // The training battle and everything of it is removed; the player goes back to the set-up.
              void training
                .abort(battleId)
                .then(() => navigate(routes.training))
                .catch(() => setNotice(t('training.error.failed')))
                .finally(() => setBusy(false));
            }}
            type="button"
          >
            {t('training.abortBattle')}
          </button>
        ) : null}
        <Link className="btn fl-btn" to={view.isTraining === true ? routes.training : routes.fleets}>
          {view.isTraining === true ? t('civ.nav.training') : t('combat.toFleets')}
        </Link>
      </header>

      {notice === null && refusalText === null ? null : <Alert kind="error">{notice ?? refusalText}</Alert>}
      {looking ? <p className="fl-note">{t('combat.lookingNote')}</p> : null}
      {phase === battlePhases.finished ? (
        <section aria-label={t('combat.finishedTitle')} className="cb-card cb-finished">
          <h2 className="cb-card__title">{t('combat.finishedTitle')}</h2>
          <p className="fl-note">{t('combat.finishedNote')}</p>
          <div className="cb-row">
            <Link className="btn btn--primary fl-btn--small" to={view.isTraining === true ? routes.training : routes.mail}>
              {view.isTraining === true ? t('training.finishedSummary') : t('combat.finishedReport')}
            </Link>
          </div>
        </section>
      ) : null}

      <div className="cb-grid">
        <aside className="cb-side cb-side--left">
          <SquadronList
            behaviorOf={(squadron) => orderOf(squadron, orders.drafts, phase).behaviorCode ?? squadron.behaviorCode}
            behaviors={behaviors}
            labels={labels}
            onSelect={setSelectedId}
            selectedId={model.selectedId}
            sources={view.mySquadrons}
            squadrons={model.squadrons}
          />
        </aside>

        <div className="cb-center">
          <CombatField callbacks={callbacks} meter={meter} model={model} />
          {perf ? <FpsOverlay meter={meter} /> : null}
          <LayerToggles layers={layers} onToggle={(layer, on) => setLayers((known) => ({ ...known, [layer]: on }))} />
          {mobile ? (
            <>
              <div aria-label={t('combat.panels')} className="cb-tabs" role="tablist">
                {tabs.map((id) => (
                  <button aria-selected={tab === id} className="fl-filter" key={id} onClick={() => setTab(id)} role="tab" type="button">
                    {t(`combat.tab.${id}` as 'combat.tab.orders')}
                  </button>
                ))}
              </div>
              <div role="tabpanel">{panels[tabs.includes(tab) ? tab : 'orders']}</div>
              <EnemyList canFocus={playing && selected !== undefined && !deploying} enemies={model.enemies} focusShipId={model.focusShipId} ghosts={ghosts} onFocus={(shipId) => selected !== undefined && orders.setFocus(selected, shipId)} />
            </>
          ) : (
            <div className="cb-panels">
              {tabs.map((id) => (
                <div key={id}>{panels[id]}</div>
              ))}
            </div>
          )}
        </div>

        {mobile ? null : (
          <aside className="cb-side cb-side--right">
            <EnemyList canFocus={playing && selected !== undefined && !deploying} enemies={model.enemies} focusShipId={model.focusShipId} ghosts={ghosts} onFocus={(shipId) => selected !== undefined && orders.setFocus(selected, shipId)} />
          </aside>
        )}
      </div>
    </div>
  );
}
