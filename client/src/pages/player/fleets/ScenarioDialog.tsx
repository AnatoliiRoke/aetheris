import { lazy, Suspense, useCallback, useMemo, useState } from 'react';
import type { BattleFormationsView, Fleet } from '../../../api/fleetApi';
import { ApiError } from '../../../api/http';
import type { CombatReferences, Scenario } from '../../../api/scenarioApi';
import { useApi } from '../../../api/useApi';
import { Alert } from '../../../components/Alert';
import { useI18n } from '../../../i18n/useI18n';
import type { MessageKey } from '../../../i18n/uk';
import { useTexts } from '../../../texts/useTexts';
import { useRead } from '../market/useRead';
import { FleetDialog } from './FleetDialog';
import { CheckPanel } from './scenario/CheckPanel';
import { RuleList } from './scenario/RuleList';
import { ruleSentence } from './scenario/ruleSentence';
import {
  draftOf,
  faultCount,
  newRule,
  rulesOf,
  sameAsSaved,
  type DraftRule,
  type SquadronChoice,
} from './scenario/scenarioDraft';
import { TemplatePicker } from './scenario/TemplatePicker';

/** The window of the formations is loaded when a player opens it first. */
const FormationsDialog = lazy(() => import('./FormationsDialog'));

/** The codes of the refusals of the server that the window explains in its own words. */
const conflictCode = 'combat_scenario_conflict';
const invalidCode = 'combat_scenario_rule_invalid';
const limitCode = 'combat_scenario_rule_limit';
const templateCode = 'combat_scenario_template_unknown';

/**
 * The window of the scenario of a fleet (tasks 00067, 00070): the rules «if → then» the fleet fights by when its player is not in the
 * game, over the default formation. A rule is a row of the condition, the comparison, the value and the action with its parameters;
 * the order of the rows is the order of the checks. A save writes all the rules in one command and quotes the version the player read,
 * so a scenario changed elsewhere is never overwritten. The window reads the scenario, the references and the formations when it opens.
 *
 * @param fleet The fleet.
 * @param otherFleets The other fleets of the player, for the window of the formations this window may open.
 * @param onClose Closes the window.
 */
export default function ScenarioDialog({
  fleet,
  otherFleets,
  onClose,
}: {
  fleet: Fleet;
  otherFleets: readonly Fleet[];
  onClose: () => void;
}) {
  const { t, language } = useI18n();
  const { fleet: fleetApi, scenario: scenarioApi } = useApi();
  const { name } = useTexts();

  const loadReferences = useCallback(() => scenarioApi.combatReferences(), [scenarioApi]);
  const referencesRead = useRead<CombatReferences>(loadReferences, true, false);
  const loadScenario = useCallback(() => scenarioApi.scenario(fleet.id), [scenarioApi, fleet.id]);
  const scenarioRead = useRead<Scenario>(loadScenario, true, false);
  const loadFormations = useCallback(() => fleetApi.battleFormations(fleet.id), [fleetApi, fleet.id]);
  const formationsRead = useRead<BattleFormationsView>(loadFormations, true, false);

  const [fresh, setFresh] = useState<Scenario | null>(null);
  const [draft, setDraft] = useState<DraftRule[] | null>(null);
  const [loadedKey, setLoadedKey] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<MessageKey | null>(null);
  const [conflict, setConflict] = useState(false);
  const [picking, setPicking] = useState(false);
  const [formationsOpen, setFormationsOpen] = useState(false);
  const [nextKey, setNextKey] = useState(1);

  const scenario = fresh ?? scenarioRead.data;
  const references = referencesRead.data;
  const formationsView = formationsRead.data;

  // The rows are made again from the scenario whenever a read, a save or a template brings a new version.
  const scenarioKey = scenario === null ? null : `${scenario.version}:${scenario.templateCode ?? ''}`;

  if (scenario !== null && scenarioKey !== loadedKey) {
    const rows = draftOf(scenario.rules, nextKey);

    setNextKey(nextKey + rows.length);
    setLoadedKey(scenarioKey);
    setDraft(rows);
  }

  const formationLabel = useCallback((formationName: string) => (formationName.trim() === '' ? t('fleets.formationMain') : formationName), [t]);
  const formations = useMemo(
    () => new Map((formationsView?.formations ?? []).map((formation) => [formation.id, formationLabel(formation.name)])),
    [formationsView, formationLabel],
  );
  const squadrons = useMemo<SquadronChoice[]>(
    () =>
      (formationsView?.formations ?? []).flatMap((formation) =>
        formation.squadrons.map((squadron, index) => ({
          id: squadron.id,
          label: squadron.name.trim() === '' ? t('fleets.squadronN', { number: index + 1 }) : squadron.name,
          formationId: formation.id,
          formationLabel: formationLabel(formation.name),
        })),
      ),
    [formationsView, formationLabel, t],
  );
  const defaultFormation = formationsView?.formations.find((formation) => formation.isDefault);

  const apply = async (command: () => Promise<Scenario>) => {
    setBusy(true);
    setError(null);

    try {
      const next = await command();

      setFresh(next);
      setConflict(false);
      setPicking(false);
    } catch (failure) {
      if (failure instanceof ApiError && failure.code === conflictCode) {
        setConflict(true);
      } else {
        setError(
          failure instanceof ApiError && failure.code === invalidCode
            ? 'scenario.errorInvalid'
            : failure instanceof ApiError && failure.code === limitCode
              ? 'scenario.errorLimit'
              : failure instanceof ApiError && failure.code === templateCode
                ? 'scenario.errorTemplate'
                : 'scenario.errorFailed',
        );
      }
    } finally {
      setBusy(false);
    }
  };

  const reload = async () => {
    setBusy(true);

    try {
      const next = await scenarioApi.scenario(fleet.id);

      setFresh(next);
      setConflict(false);
      setError(null);
    } catch {
      setError('scenario.errorFailed');
    } finally {
      setBusy(false);
    }
  };

  const refreshAvailability = async () => {
    try {
      const next = await scenarioApi.scenario(fleet.id);

      // Only the moment of the next check is taken: the rows the player is editing stay as they are.
      setFresh((previous) => ({ ...(previous ?? scenario ?? next), checkAvailableAt: next.checkAvailableAt }));
    } catch {
      // The button stays as it was; the next check tells the player what happened.
    }
  };

  let body;

  if (referencesRead.failed || scenarioRead.failed) {
    body = <Alert kind="error">{t('scenario.loadFailed')}</Alert>;
  } else if (scenario === null || references === null || draft === null) {
    body = <p className="fl-note">{t('scenario.loading')}</p>;
  } else {
    const dirty = !sameAsSaved(draft, scenario.rules);
    const faults = faultCount(draft, references);
    const tooMany = draft.length > scenario.ruleMax;
    const room = scenario.ruleMax - draft.length;
    const templateName = scenario.templateCode === null
      ? t('scenario.templateOwn')
      : name(references.scenarioTemplates.find((template) => template.code === scenario.templateCode)?.nameKey, scenario.templateCode);
    const defaultTemplate = references.scenarioTemplates.find((template) => template.isDefault);
    const savedRows = draftOf(scenario.rules, 0);
    const describeRule = (position: number) => {
      const row = savedRows[position - 1];

      return row === undefined ? '' : ruleSentence(row, references, squadrons, formations, { t, name, language });
    };
    const saveTime = new Date(scenario.updatedAt).toLocaleTimeString(language, { hour: '2-digit', minute: '2-digit' });
    const blocked = busy || !dirty || faults > 0 || tooMany;

    body = (
      <>
        {conflict ? (
          <Alert kind="error" title={t('scenario.errorConflict')}>
            {t('scenario.errorConflictText')}{' '}
            <button className="btn fl-btn fl-btn--small" disabled={busy} onClick={() => void reload()} type="button">
              {t('scenario.reload')}
            </button>
          </Alert>
        ) : null}
        {error !== null ? <Alert kind="error">{t(error)}</Alert> : null}

        <p className="fl-note">{t('scenario.intro')}</p>
        <div className="fl-row fl-row--wrap">
          <span className="fl-chip" title={t('scenario.countTitle')}>
            {t('scenario.count', { used: draft.length, max: scenario.ruleMax })}
          </span>
          <span className="fl-chip">{t('scenario.template', { name: templateName })}</span>
          {dirty ? <span className="fl-chip fl-chip--warn">{t('scenario.unsaved')}</span> : null}
        </div>

        <section aria-labelledby="scenario-base-title" className="fl-section">
          <h3 className="fl-section__title" id="scenario-base-title">
            {t('scenario.baseTitle')}
          </h3>
          <p className="fl-note">{t('scenario.baseText')}</p>
          {defaultFormation !== undefined ? (
            <p className="fl-dialog__text">
              <strong>{formationLabel(defaultFormation.name)}</strong> ({t('scenario.baseDefault')}) ·{' '}
              {t('scenario.baseSummary', {
                squadrons: defaultFormation.squadrons.length,
                ships: defaultFormation.squadrons.reduce((sum, squadron) => sum + squadron.shipIds.length, 0),
              })}
            </p>
          ) : null}
          <div className="fl-panel__buttons">
            <button className="btn fl-btn fl-btn--small" onClick={() => setFormationsOpen(true)} type="button">
              {t('scenario.changeFormations')}
            </button>
          </div>
        </section>

        <section aria-labelledby="scenario-rules-title" className="fl-section">
          <div className="fl-row fl-row--wrap">
            <h3 className="fl-section__title" id="scenario-rules-title">
              {t('scenario.rules')} <span className="fl-note">{t('scenario.count', { used: draft.length, max: scenario.ruleMax })}</span>
            </h3>
            <button aria-haspopup="dialog" className="btn fl-btn fl-btn--small" disabled={busy} onClick={() => setPicking((open) => !open)} type="button">
              {t('scenario.templatePick')}
            </button>
          </div>
          <p className="fl-note">{t('scenario.hint')}</p>

          {picking ? (
            <TemplatePicker
              busy={busy}
              currentCode={scenario.templateCode}
              onApply={(code) => void apply(() => scenarioApi.applyScenarioTemplate({ fleetId: fleet.id, templateCode: code }))}
              onCancel={() => setPicking(false)}
              templates={references.scenarioTemplates}
            />
          ) : null}

          {tooMany ? (
            <Alert kind="error" title={t('scenario.tooMany', { used: draft.length, max: scenario.ruleMax })}>
              {t('scenario.tooManyHint')}
            </Alert>
          ) : null}

          {draft.length === 0 ? (
            <div className="fl-empty">
              <p className="fl-empty__title">{t('scenario.emptyTitle')}</p>
              <p className="fl-empty__text">{t('scenario.emptyText')}</p>
              <div className="fl-panel__buttons">
                <button className="btn fl-btn" onClick={() => setPicking(true)} type="button">
                  {t('scenario.emptyPick')}
                </button>
              </div>
              {defaultTemplate !== undefined ? (
                <p className="fl-note">{t('scenario.defaultNote', { name: name(defaultTemplate.nameKey, defaultTemplate.code) })}</p>
              ) : null}
            </div>
          ) : (
            <RuleList draft={draft} formations={formations} onChange={setDraft} references={references} showFaults={dirty} squadrons={squadrons} />
          )}

          <div className="fl-row fl-row--wrap">
            <button
              className="btn fl-btn"
              disabled={busy || room <= 0}
              onClick={() => {
                const rule = newRule(references, nextKey);

                if (rule !== null) {
                  setNextKey(nextKey + 1);
                  setDraft([...draft, rule]);
                }
              }}
              type="button"
            >
              {t('scenario.addRule')}
            </button>
            {room > 0 ? <span className="fl-note">{t('scenario.addRest', { count: room })}</span> : null}
          </div>
        </section>

        <CheckPanel
          availableAt={scenario.checkAvailableAt}
          describeRule={describeRule}
          dirty={dirty}
          fleetId={fleet.id}
          onRefresh={() => void refreshAvailability()}
        />

        <div className="fl-dialog__actions">
          <span className="fl-note" id="scenario-save-state">
            {dirty
              ? faults > 0
                ? t('scenario.faultsToSave', { count: faults })
                : t('scenario.unsaved')
              : t('scenario.saved', { time: saveTime })}
          </span>
          <button
            aria-describedby="scenario-save-state"
            className="btn btn--primary fl-btn fl-btn--go"
            disabled={blocked}
            onClick={() => void apply(() => scenarioApi.saveScenario({ fleetId: fleet.id, expectedVersion: scenario.version, rules: rulesOf(draft) }))}
            type="button"
          >
            {busy ? t('scenario.saving') : t('scenario.save')}
          </button>
        </div>
      </>
    );
  }

  return (
    <>
      <FleetDialog lead={t('scenario.lead', { fleet: fleet.name })} onClose={onClose} title={t('scenario.title')} wide>
        {body}
      </FleetDialog>
      {formationsOpen ? (
        <Suspense fallback={null}>
          <FormationsDialog
            fleet={fleet}
            onClose={() => {
              setFormationsOpen(false);
              void formationsRead.reload();
            }}
            otherFleets={otherFleets}
          />
        </Suspense>
      ) : null}
    </>
  );
}
