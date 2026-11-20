import { useCallback, useState } from 'react';
import { ApiError } from '../../api/http';
import type { CombatReferences } from '../../api/scenarioApi';
import type { TrainingOverview, TrainingSession } from '../../api/trainingApi';
import { useApi } from '../../api/useApi';
import { Alert } from '../../components/Alert';
import { useDocumentTitle } from '../../components/useDocumentTitle';
import { useI18n } from '../../i18n/useI18n';
import { useTexts } from '../../texts/useTexts';
import type { MessageKey } from '../../i18n/uk';
import { routes } from '../../router/context';
import { Link } from '../../router/Router';
import { useRouter } from '../../router/useRouter';
import { battleAddress } from './combat/model/address';
import { useRead } from './market/useRead';
import { reportRender } from './renderProbe';
import { ScreenHead } from './ScreenHead';
import { DesignRows } from './training/DesignRows';
import { HoldTable } from './training/HoldTable';
import { SquadronEditor } from './training/SquadronEditor';
import { TrainingSummaryView } from './training/TrainingSummaryView';
import {
  addSquadron,
  faultsOf,
  stocksOf,
  fitSquadrons,
  newSeed,
  removeSquadron,
  restoredDraft,
  emptyDraft,
  setupOf,
  totalOf,
  type TrainingDraft,
  type TrainingFault,
} from './training/trainingDraft';

/** The refusals of the server the screen explains in its own words. */
const knownErrors: ReadonlySet<string> = new Set([
  'combat_training_empty',
  'combat_training_ship_limit',
  'combat_training_design_unknown',
  'combat_training_hold_invalid',
  'combat_training_squadron_invalid',
  'combat_training_session_unknown',
]);

type View = 'auto' | 'setup' | 'summary';

/**
 * The text of a refusal of the server.
 */
function errorKeyOf(error: unknown): MessageKey {
  return error instanceof ApiError && knownErrors.has(error.code) ? (`training.error.${error.code}` as MessageKey) : 'training.error.failed';
}

/**
 * The card of the last training battle of the player: its result, or the buttons of a battle that is still going.
 */
function LastBattle({
  session,
  busy,
  onSummary,
  onRepeat,
  onAbort,
}: {
  session: TrainingSession;
  busy: boolean;
  onSummary: () => void;
  onRepeat: () => void;
  onAbort: () => void;
}) {
  const { t } = useI18n();

  return (
    <section aria-label={t('training.lastTitle')} className="fl-section tr-last">
      {session.state === 'active' ? (
        <>
          <h2 className="fl-section__title">{t('training.activeTitle')}</h2>
          <div className="fl-row fl-row--wrap">
            {session.battleId === null ? null : (
              <Link className="btn btn--primary fl-btn--small" to={battleAddress(session.battleId)}>
                {t('training.continue')}
              </Link>
            )}
            <button className="btn fl-btn fl-btn--small fl-btn--danger" disabled={busy} onClick={onAbort} type="button">
              {t('training.abort')}
            </button>
          </div>
        </>
      ) : (
        <>
          <h2 className="fl-section__title">
            {t('training.lastTitle')}
            {session.summary === null ? null : (
              <>
                {': '}
                <span className={`mail-combat__result--${session.summary.result}`}>{t(`combatReport.result.${session.summary.result}` as MessageKey)}</span>
                {' · '}
                {t('combatReport.cycles', { cycles: session.summary.cycles, max: session.summary.maxCycles })}
              </>
            )}
          </h2>
          <div className="fl-row fl-row--wrap">
            {session.summary === null ? null : (
              <button className="btn fl-btn fl-btn--small" onClick={onSummary} type="button">
                {t('training.viewSummary')}
              </button>
            )}
            <button className="btn fl-btn fl-btn--small" disabled={busy} onClick={onRepeat} type="button">
              {t('training.repeat')}
            </button>
          </div>
        </>
      )}
    </section>
  );
}

/**
 * The screen of the training battle (task 00074, built from the screens of the formations, the scenario, the battle and the report): the
 * player sets up his own side, how many ships the enemy has, and starts a battle with imaginary fleets built from his own designs. The battle
 * is fought on the battle screen; nothing of it reaches the game, so the end of it is the summary here.
 *
 * The screen reads the designs, the stock and the last session once, and the behaviors once; after that it reads only when the player asks.
 */
export function TrainingPage() {
  reportRender('TrainingPage');

  const { t } = useI18n();
  const { training, scenario } = useApi();
  const { name } = useTexts();
  const { navigate } = useRouter();
  const load = useCallback(() => training.overview(), [training]);
  const read = useRead<TrainingOverview>(load, true, false);
  const loadReferences = useCallback(() => scenario.combatReferences(), [scenario]);
  const references = useRead<CombatReferences>(loadReferences, true, false);
  const [fresh, setFresh] = useState<TrainingOverview | null>(null);
  const [draft, setDraft] = useState<TrainingDraft | null>(null);
  const [view, setView] = useState<View>('auto');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<MessageKey | null>(null);

  useDocumentTitle(t('training.title'));

  const overview = fresh ?? read.data;
  const session = overview?.session ?? null;

  // The form starts from the last battle, so a change of it starts from what was fought.
  if (overview !== null && draft === null) {
    setDraft(session === null ? emptyDraft(newSeed()) : restoredDraft(session.setup, session.seed, overview.designs));
  }

  const run = async (action: () => Promise<void>) => {
    setBusy(true);
    setError(null);

    try {
      await action();
    } catch (failure) {
      setError(errorKeyOf(failure));
    } finally {
      setBusy(false);
    }
  };

  const reload = async () => setFresh(await training.overview());

  const head = (
    <ScreenHead
      breadcrumbs={[{ label: t('civ.nav.overview'), to: routes.game }, { label: t('civ.nav.training') }]}
      subtitle={t('training.lead')}
      title={t('training.title')}
    />
  );

  if (read.failed && overview === null) {
    return (
      <div className="civ-main__in">
        {head}
        <Alert kind="error">{t('training.loadFailed')}</Alert>
      </div>
    );
  }

  if (overview === null || draft === null) {
    return (
      <div className="civ-main__in">
        {head}
        <p className="lead" role="status">
          {t('common.loading')}
        </p>
      </div>
    );
  }

  const shownView: View = view === 'auto' ? (session?.state === 'finished' && session.summary !== null ? 'summary' : 'setup') : view;
  const repeat = (battleId: number) => run(async () => navigate(battleAddress((await training.repeat(battleId)).battleId)));

  const summarized = session !== null && session.summary !== null ? { battleId: session.battleId, summary: session.summary } : null;

  if (shownView === 'summary' && summarized !== null) {
    return (
      <div className="civ-main__in tr">
        {head}
        {error === null ? null : <Alert kind="error">{t(error)}</Alert>}
        <TrainingSummaryView summary={summarized.summary} />
        <div className="fl-row fl-row--wrap">
          {summarized.battleId === null ? null : (
            <button className="btn btn--primary" disabled={busy} onClick={() => void repeat(summarized.battleId ?? 0)} type="button">
              {t('training.repeat')}
            </button>
          )}
          <button className="btn fl-btn" onClick={() => setView('setup')} type="button">
            {t('training.newSetup')}
          </button>
          {summarized.battleId === null ? null : (
            <Link className="btn fl-btn" to={battleAddress(summarized.battleId, true)}>
              {t('combatReport.view')}
            </Link>
          )}
          <Link className="btn fl-btn" to={routes.shipyard}>
            {t('training.openShipyard')}
          </Link>
        </div>
      </div>
    );
  }

  if (overview.designs.length === 0) {
    return (
      <div className="civ-main__in tr">
        {head}
        <section className="fl-empty">
          <p className="fl-empty__title">{t('training.emptyTitle')}</p>
          <p className="fl-empty__text">{t('training.emptyText')}</p>
          <Link className="btn btn--primary" to={routes.shipyard}>
            {t('training.openShipyard')}
          </Link>
        </section>
      </div>
    );
  }

  const faults = faultsOf(draft, overview);
  const own = totalOf(draft.player);
  const enemyTotal = draft.mirror ? own : totalOf(draft.enemy);
  const overLimit = (total: number) => total > overview.shipMax;
  const behaviors = references.data?.behaviors ?? [];
  const targetRules = references.data?.targetRules ?? [];
  const nextKey = Math.max(0, ...(draft.squadrons ?? []).map((squadron) => squadron.key)) + 1;
  const faultText = (fault: TrainingFault) => t(`training.fault.${fault}` as MessageKey, { max: overview.shipMax });
  const locked = busy || session?.state === 'active';
  const partNames = new Map([...overview.ammunition, ...overview.drones].map((part) => [part.partTypeId, name(part.nameKey, String(part.partTypeId))]));
  const stocks = stocksOf(draft, overview).map((stock) => ({ ...stock, label: partNames.get(stock.partTypeId) ?? String(stock.partTypeId) }));

  return (
    <div className="civ-main__in tr">
      {head}
      <span className="fl-chip">{t('training.noConsequences')}</span>
      {error === null ? null : <Alert kind="error">{t(error)}</Alert>}

      {session === null ? null : (
        <LastBattle
          busy={busy}
          onAbort={() =>
            void run(async () => {
              await training.abort(session.battleId ?? 0);
              await reload();
              setView('setup');
            })
          }
          onRepeat={() => void repeat(session.battleId ?? 0)}
          onSummary={() => setView('summary')}
          session={session}
        />
      )}

      <div className="tr-columns">
        <section aria-labelledby="tr-own" className="fl-section">
          <h2 className="fl-section__title" id="tr-own">
            {t('training.ownSide')}
          </h2>

          <h3 className="fl-section__title">{t('training.ships')}</h3>
          <DesignRows
            counts={draft.player}
            designs={overview.designs}
            disabled={locked}
            idPrefix="tr-own-ship"
            onChange={(player) => setDraft({ ...draft, player, squadrons: draft.squadrons === null ? null : fitSquadrons(draft.squadrons, player) })}
          />
          <p className={overLimit(own) ? 'tr-over' : 'fl-note'}>{t('training.shipsTotal', { used: own, max: overview.shipMax })}</p>

          <h3 className="fl-section__title">{t('training.hold')}</h3>
          <HoldTable
            ammo={draft.ammo}
            ammunition={overview.ammunition}
            counts={draft.player}
            designs={overview.designs}
            drones={overview.drones}
            held={draft.drones}
            onAmmo={(ammo) => setDraft({ ...draft, ammo })}
            onDrones={(drones) => setDraft({ ...draft, drones })}
          />

          <h3 className="fl-section__title">{t('training.formation')}</h3>
          <SquadronEditor
            behaviors={behaviors}
            designs={overview.designs}
            onAdd={() => {
              const behavior = behaviors[0]?.code;
              const rule = targetRules[0]?.code;

              if (behavior !== undefined && rule !== undefined) {
                setDraft({ ...draft, squadrons: fitSquadrons(addSquadron(draft.squadrons ?? [], nextKey, behavior, rule), draft.player) });
              }
            }}
            onChange={(squadrons) => setDraft({ ...draft, squadrons })}
            onRemove={(key) => setDraft({ ...draft, squadrons: draft.squadrons === null ? null : removeSquadron(draft.squadrons, key, draft.player) })}
            squadronMax={overview.squadronMax}
            squadrons={draft.squadrons}
            stocks={stocks}
            targetRules={targetRules}
            totals={draft.player}
          />
        </section>

        <section aria-labelledby="tr-enemy" className="fl-section">
          <h2 className="fl-section__title" id="tr-enemy">
            {t('training.enemy')}
          </h2>
          <div aria-label={t('training.enemyMode')} className="fl-filters" role="group">
            <button aria-pressed={draft.mirror} className="fl-filter" onClick={() => setDraft({ ...draft, mirror: true })} type="button">
              {t('training.enemyMirror')}
            </button>
            <button aria-pressed={!draft.mirror} className="fl-filter" onClick={() => setDraft({ ...draft, mirror: false })} type="button">
              {t('training.enemyChoose')}
            </button>
          </div>
          {draft.mirror ? null : (
            <>
              <DesignRows
                counts={draft.enemy}
                designs={overview.designs}
                disabled={locked}
                idPrefix="tr-enemy-ship"
                onChange={(enemy) => setDraft({ ...draft, enemy })}
              />
              <p className={overLimit(enemyTotal) ? 'tr-over' : 'fl-note'}>{t('training.shipsTotal', { used: enemyTotal, max: overview.shipMax })}</p>
            </>
          )}
          <p className="fl-note">{t('training.enemyChance')}</p>
          <div className="fl-row fl-row--wrap">
            <span className="fl-chip">{t('training.seed', { seed: draft.seed })}</span>
            <button className="btn fl-btn fl-btn--small" onClick={() => setDraft({ ...draft, seed: newSeed() })} type="button">
              {t('training.newSeed')}
            </button>
          </div>
        </section>
      </div>

      <div className="tr-actions">
        {faults.length === 0 ? null : (
          <ul aria-label={t('training.faults')} className="tr-faults">
            {faults.map((fault) => (
              <li key={fault}>{faultText(fault)}</li>
            ))}
          </ul>
        )}
        <div className="fl-row fl-row--wrap">
          <button
            className="btn btn--primary"
            disabled={locked || faults.length > 0}
            onClick={() =>
              void run(async () => {
                const started = await training.start(setupOf(draft, overview));

                navigate(battleAddress(started.battleId));
              })
            }
            type="button"
          >
            {busy ? t('training.starting') : t('training.start')}
          </button>
          <button
            className="btn fl-btn"
            disabled={locked || session === null || session.state !== 'finished' || session.battleId === null}
            onClick={() => void repeat(session?.battleId ?? 0)}
            type="button"
          >
            {t('training.repeatLast')}
          </button>
        </div>
      </div>
    </div>
  );
}
