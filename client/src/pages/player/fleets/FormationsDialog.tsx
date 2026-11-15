import { useCallback, useMemo, useState } from 'react';
import type {
  BattleFormation,
  BattleFormationsView,
  BattleHoldShare,
  Fleet,
  ShipCatalog,
} from '../../../api/fleetApi';
import { ApiError } from '../../../api/http';
import { useApi } from '../../../api/useApi';
import { Alert } from '../../../components/Alert';
import { useI18n } from '../../../i18n/useI18n';
import { useTexts } from '../../../texts/useTexts';
import { useRead } from '../market/useRead';
import { DeploymentMap } from './DeploymentMap';
import { FleetDialog } from './FleetDialog';
import {
  copyOfSquadrons,
  holdShareOver,
  mergeSquadron,
  moveShip,
  newSquadron,
  placeSquadron,
  removeSquadron,
  setHoldShare,
  splitSquadron,
  type DraftSquadron,
} from './formationDraft';

/** The status the server answers a save made from a stale copy of the formation with. */
const conflictStatus = 409;

/** The longest name of a formation or of a squadron, as the server holds it. */
const formationNameMax = 40;

/** The share of the whole stock a field of percents is. */
const percentScale = 100;

/**
 * The window of the battle formations of a fleet (task 00071): the tabs of the formations, the
 * squadrons with their ships, behavior and rule of the targets, the place in the deployment zone and
 * the wanted shares of the common hold. A save writes the whole formation in one command and quotes the
 * version the player read; the window reads the formations when it opens and not again.
 *
 * @param fleet The fleet.
 * @param otherFleets The other fleets of the player, a formation of which may be copied into this fleet.
 * @param onClose Closes the window.
 */
export default function FormationsDialog({
  fleet,
  otherFleets,
  onClose,
}: {
  fleet: Fleet;
  otherFleets: readonly Fleet[];
  onClose: () => void;
}) {
  const { t } = useI18n();
  const { fleet: fleetApi } = useApi();
  const { name } = useTexts();
  const load = useCallback(() => fleetApi.battleFormations(fleet.id), [fleetApi, fleet.id]);
  const read = useRead<BattleFormationsView>(load, true, false);

  // The hold names the drones and the rounds a share may be written for; the catalog says which is which.
  const loadHold = useCallback(() => fleetApi.fleetHold(fleet.id), [fleetApi, fleet.id]);
  const holdRead = useRead(loadHold, true, false);
  const loadCatalog = useCallback(() => fleetApi.shipCatalog(fleet.homePlanetId), [fleetApi, fleet.homePlanetId]);
  const catalogRead = useRead<ShipCatalog>(loadCatalog, true, false);

  const [view, setView] = useState<BattleFormationsView | null>(null);
  const [selectedId, setSelectedId] = useState<number | null>(null);
  const [draft, setDraft] = useState<{ name: string; squadrons: DraftSquadron[] } | null>(null);
  const [dragShipId, setDragShipId] = useState<number | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [copySource, setCopySource] = useState<{ fleetId: number; formations: BattleFormation[] } | null>(null);

  const current = view ?? read.data;
  const formation = current?.formations.find((entry) => entry.id === selectedId) ?? current?.formations.find((entry) => entry.isDefault) ?? current?.formations[0];

  // The draft belongs to the formation and its version: a new answer of the server replaces it.
  const draftKey = formation === undefined ? null : `${formation.id}:${formation.version}`;
  const [loadedKey, setLoadedKey] = useState<string | null>(null);

  if (formation !== undefined && draftKey !== loadedKey) {
    setLoadedKey(draftKey);
    setDraft({ name: formation.name, squadrons: copyOfSquadrons(formation.squadrons) });
  }

  const shipNames = useMemo(() => new Map(fleet.ships.map((ship) => [ship.id, ship.name])), [fleet.ships]);
  const holdParts = useMemo(() => {
    const ammo = new Set((catalogRead.data?.ammunition ?? []).map((round) => round.id));

    const modules = new Map((catalogRead.data?.modules ?? []).map((module) => [module.id, module]));

    return (holdRead.data?.parts ?? []).flatMap((part) => {
      const module = modules.get(part.partTypeId);
      const label = name(module?.nameKey, String(part.partTypeId));

      if (ammo.has(part.partTypeId)) {
        return [{ kind: 'ammo', partTypeId: part.partTypeId, label }];
      }

      return module !== undefined && (module.droneSpeed ?? 0) > 0 ? [{ kind: 'drone', partTypeId: part.partTypeId, label }] : [];
    });
  }, [catalogRead.data, holdRead.data, name]);

  const run = async (action: () => Promise<BattleFormationsView>, nextSelected?: (next: BattleFormationsView) => number | null) => {
    setBusy(true);
    setError(null);

    try {
      const next = await action();

      setView(next);
      setLoadedKey(null);

      if (nextSelected !== undefined) {
        setSelectedId(nextSelected(next));
      }
    } catch (failure) {
      setError(
        failure instanceof ApiError && failure.status === conflictStatus
          ? t('fleets.formationConflict')
          : failure instanceof Error
            ? failure.message
            : t('fleets.formationFailed'),
      );
    } finally {
      setBusy(false);
    }
  };

  // A formation or a squadron the player has not named has an empty name: the text of the language of the player stands in for it.
  const formationLabel = (formationName: string) => (formationName.trim() === '' ? t('fleets.formationMain') : formationName);
  const squadronLabel = (squadronName: string, index: number) => (squadronName.trim() === '' ? t('fleets.squadronN', { number: index + 1 }) : squadronName);

  const over = draft === null ? false : holdShareOver(draft.squadrons);
  const ships = draft === null ? 0 : draft.squadrons.reduce((sum, squadron) => sum + squadron.shipIds.length, 0);
  const canSave =
    !busy &&
    formation !== undefined &&
    draft !== null &&
    !over &&
    ships === fleet.ships.length;

  const patch = (squadronKey: number, change: Partial<DraftSquadron>) =>
    setDraft((previous) =>
      previous === null
        ? previous
        : { ...previous, squadrons: previous.squadrons.map((entry) => (entry.key === squadronKey ? { ...entry, ...change } : entry)) },
    );

  const save = () => {
    if (!canSave || formation === undefined || draft === null) {
      return;
    }

    void run(() =>
      fleetApi.saveBattleFormation({
        fleetId: fleet.id,
        formationId: formation.id,
        expectedVersion: formation.version,
        name: draft.name.trim(),
        squadrons: draft.squadrons.map(({ key: _key, ...squadron }) => ({ ...squadron, name: squadron.name.trim() })),
      }),
    );
  };

  const chooseCopySource = async (sourceFleetId: number) => {
    if (!Number.isInteger(sourceFleetId) || sourceFleetId <= 0) {
      setCopySource(null);

      return;
    }

    try {
      const source = await fleetApi.battleFormations(sourceFleetId);

      setCopySource({ fleetId: sourceFleetId, formations: source.formations });
    } catch (failure) {
      setError(failure instanceof Error ? failure.message : t('fleets.formationFailed'));
    }
  };

  const behaviorOptions = current?.behaviors ?? [];
  const ruleOptions = current?.targetRules ?? [];

  return (
    <FleetDialog
      actions={
        <button className="btn btn--primary fl-btn" disabled={!canSave} onClick={save} type="button">
          {t('fleets.formationSave')}
        </button>
      }
      lead={current ? t('fleets.formationsLead', { used: current.formations.length, max: current.formationMax }) : null}
      onClose={onClose}
      title={t('fleets.formationsTitle')}
    >
      {read.failed && !read.data ? <Alert kind="error">{t('fleets.formationFailed')}</Alert> : null}
      {read.loading && !current ? <p className="fl-note">{t('fleets.formationLoading')}</p> : null}
      {error !== null ? <Alert kind="error">{error}</Alert> : null}

      {current && formation && draft ? (
        <>
          <div aria-label={t('fleets.formationsTitle')} className="fl-row fl-row--wrap" role="tablist">
            {current.formations.map((entry) => (
              <button
                aria-selected={entry.id === formation.id}
                className={`btn fl-btn fl-btn--small${entry.id === formation.id ? ' fl-btn--on' : ''}`}
                key={entry.id}
                onClick={() => setSelectedId(entry.id)}
                role="tab"
                type="button"
              >
                {formationLabel(entry.name)}
                {entry.isDefault ? ` · ${t('fleets.formationDefault')}` : ''}
              </button>
            ))}
          </div>

          <div className="fl-row fl-row--wrap">
            <button
              className="btn fl-btn fl-btn--small"
              disabled={busy || current.formations.length >= current.formationMax}
              onClick={() =>
                void run(
                  () => fleetApi.createBattleFormation({ fleetId: fleet.id, name: t('fleets.formationNewName', { number: current.formations.length + 1 }) }),
                  (next) => next.formations[next.formations.length - 1]?.id ?? null,
                )
              }
              type="button"
            >
              {t('fleets.formationNew')}
            </button>
            <button
              className="btn fl-btn fl-btn--small"
              disabled={busy || current.formations.length >= current.formationMax}
              onClick={() =>
                void run(
                  () =>
                    fleetApi.createBattleFormation({
                      fleetId: fleet.id,
                      name: t('fleets.formationCopyName', { name: formationLabel(formation.name) }).slice(0, formationNameMax),
                      copyFromFormationId: formation.id,
                    }),
                  (next) => next.formations[next.formations.length - 1]?.id ?? null,
                )
              }
              type="button"
            >
              {t('fleets.formationCopy')}
            </button>
            <button
              className="btn fl-btn fl-btn--small"
              disabled={busy || formation.isDefault}
              onClick={() => void run(() => fleetApi.setDefaultBattleFormation({ fleetId: fleet.id, formationId: formation.id }))}
              type="button"
            >
              {t('fleets.formationMakeDefault')}
            </button>
            <button
              className="btn fl-btn fl-btn--small"
              disabled={busy || formation.isDefault}
              onClick={() =>
                void run(
                  () => fleetApi.deleteBattleFormation({ fleetId: fleet.id, formationId: formation.id }),
                  (next) => next.formations.find((entry) => entry.isDefault)?.id ?? null,
                )
              }
              type="button"
            >
              {t('fleets.formationDelete')}
            </button>
          </div>

          {otherFleets.length > 0 ? (
            <div className="fl-field">
              <label className="fl-label" htmlFor="formation-copy-fleet">
                {t('fleets.formationCopyFrom')}
              </label>
              <div className="fl-row fl-row--wrap">
                <select className="fl-input" id="formation-copy-fleet" onChange={(event) => void chooseCopySource(Number(event.target.value))} value={copySource?.fleetId ?? ''}>
                  <option value="">{t('fleets.formationCopyFromNone')}</option>
                  {otherFleets.map((other) => (
                    <option key={other.id} value={other.id}>
                      {other.name}
                    </option>
                  ))}
                </select>
                {copySource !== null
                  ? copySource.formations.map((source) => (
                      <button
                        className="btn fl-btn fl-btn--small"
                        disabled={busy || current.formations.length >= current.formationMax}
                        key={source.id}
                        onClick={() =>
                          void run(
                            () =>
                              fleetApi.copyBattleFormation({
                                fleetId: fleet.id,
                                sourceFleetId: copySource.fleetId,
                                sourceFormationId: source.id,
                                name: formationLabel(source.name),
                              }),
                            (next) => next.formations[next.formations.length - 1]?.id ?? null,
                          )
                        }
                        type="button"
                      >
                        {formationLabel(source.name)}
                      </button>
                    ))
                  : null}
              </div>
            </div>
          ) : null}

          <div className="fl-field">
            <label className="fl-label" htmlFor="formation-name">
              {t('fleets.formationName')}
            </label>
            <input
              autoComplete="off"
              className="fl-input"
              id="formation-name"
              maxLength={formationNameMax}
              onChange={(event) => setDraft({ ...draft, name: event.target.value })}
              placeholder={t('fleets.formationMain')}
              value={draft.name}
            />
          </div>

          <DeploymentMap
            onPlace={(key, deployX, deployY) => setDraft({ ...draft, squadrons: placeSquadron(draft.squadrons, key, deployX, deployY) })}
            squadrons={draft.squadrons}
          />

          <p className="fl-note">{t('fleets.squadronDragHint')}</p>

          {draft.squadrons.map((squadron, index) => (
            <fieldset
              className="fl-squadron"
              key={squadron.key}
              onDragOver={(event) => {
                if (dragShipId !== null) {
                  event.preventDefault();
                }
              }}
              onDrop={(event) => {
                event.preventDefault();

                const shipId = dragShipId ?? Number(event.dataTransfer.getData('text/plain'));

                if (Number.isInteger(shipId) && shipId > 0) {
                  setDraft({ ...draft, squadrons: moveShip(draft.squadrons, shipId, squadron.key) });
                }

                setDragShipId(null);
              }}
            >
              <legend>{t('fleets.squadronN', { number: index + 1 })}</legend>

              <div className="fl-field">
                <label className="fl-label" htmlFor={`squadron-name-${squadron.key}`}>
                  {t('fleets.squadronName')}
                </label>
                <input
                  autoComplete="off"
                  className="fl-input"
                  id={`squadron-name-${squadron.key}`}
                  maxLength={formationNameMax}
                  onChange={(event) => patch(squadron.key, { name: event.target.value })}
                  placeholder={t('fleets.squadronN', { number: index + 1 })}
                  value={squadron.name}
                />
              </div>

              <div className="fl-field">
                <label className="fl-label" htmlFor={`squadron-behavior-${squadron.key}`}>
                  {t('fleets.squadronBehavior')}
                </label>
                <select
                  className="fl-input"
                  id={`squadron-behavior-${squadron.key}`}
                  onChange={(event) => patch(squadron.key, { behaviorCode: event.target.value })}
                  value={squadron.behaviorCode}
                >
                  {behaviorOptions.map((option) => (
                    <option key={option.code} value={option.code}>
                      {name(option.nameKey, option.code)}
                    </option>
                  ))}
                </select>
              </div>

              <div className="fl-field">
                <label className="fl-label" htmlFor={`squadron-rule-${squadron.key}`}>
                  {t('fleets.squadronRule')}
                </label>
                <select
                  className="fl-input"
                  id={`squadron-rule-${squadron.key}`}
                  onChange={(event) => patch(squadron.key, { targetRuleCode: event.target.value })}
                  value={squadron.targetRuleCode}
                >
                  {ruleOptions.map((option) => (
                    <option key={option.code} value={option.code}>
                      {name(option.nameKey, option.code)}
                    </option>
                  ))}
                </select>
              </div>

              <div className="fl-row fl-row--wrap">
                <label className="fl-label" htmlFor={`squadron-x-${squadron.key}`}>
                  {t('fleets.squadronDeployX')}
                </label>
                <input
                  className="fl-input fl-input--short"
                  id={`squadron-x-${squadron.key}`}
                  max={1}
                  min={0}
                  onChange={(event) => patch(squadron.key, { deployX: clampUnit(event.target.value) })}
                  step={0.05}
                  type="number"
                  value={squadron.deployX}
                />
                <label className="fl-label" htmlFor={`squadron-y-${squadron.key}`}>
                  {t('fleets.squadronDeployY')}
                </label>
                <input
                  className="fl-input fl-input--short"
                  id={`squadron-y-${squadron.key}`}
                  max={1}
                  min={0}
                  onChange={(event) => patch(squadron.key, { deployY: clampUnit(event.target.value) })}
                  step={0.05}
                  type="number"
                  value={squadron.deployY}
                />
              </div>

              <ul aria-label={t('fleets.squadronShips')} className="fl-hold">
                {squadron.shipIds.map((shipId) => (
                  <li
                    className="fl-hold__item"
                    draggable
                    key={shipId}
                    onDragEnd={() => setDragShipId(null)}
                    onDragStart={(event) => {
                      event.dataTransfer.setData('text/plain', String(shipId));
                      event.dataTransfer.effectAllowed = 'move';
                      setDragShipId(shipId);
                    }}
                  >
                    <span className="fl-hold__name">{shipNames.get(shipId) ?? String(shipId)}</span>
                    {draft.squadrons.length > 1 ? (
                      <select
                        aria-label={t('fleets.squadronMoveShip', { ship: shipNames.get(shipId) ?? String(shipId) })}
                        className="fl-input"
                        onChange={(event) => setDraft({ ...draft, squadrons: moveShip(draft.squadrons, shipId, Number(event.target.value)) })}
                        value={squadron.key}
                      >
                        {draft.squadrons.map((target, targetIndex) => (
                          <option key={target.key} value={target.key}>
                            {squadronLabel(target.name, targetIndex)}
                          </option>
                        ))}
                      </select>
                    ) : null}
                  </li>
                ))}
              </ul>

              {holdParts.length > 0 ? (
                <div className="fl-field">
                  <span className="fl-label">{t('fleets.squadronHold')}</span>
                  {holdParts.map((part) => (
                    <div className="fl-row fl-row--wrap" key={`${part.kind}:${part.partTypeId}`}>
                      <label className="fl-label" htmlFor={`share-${squadron.key}-${part.kind}-${part.partTypeId}`}>
                        {part.label}
                      </label>
                      <input
                        className="fl-input fl-input--short"
                        id={`share-${squadron.key}-${part.kind}-${part.partTypeId}`}
                        max={percentScale}
                        min={0}
                        onChange={(event) =>
                          setDraft({
                            ...draft,
                            squadrons: setHoldShare(draft.squadrons, squadron.key, part.kind, part.partTypeId, clampUnit(event.target.value, percentScale)),
                          })
                        }
                        step={5}
                        type="number"
                        value={Math.round(shareOf(squadron.holdShares, part.kind, part.partTypeId) * percentScale)}
                      />
                      <span>%</span>
                    </div>
                  ))}
                </div>
              ) : null}

              <div className="fl-row fl-row--wrap">
                <button
                  className="btn fl-btn fl-btn--small"
                  disabled={squadron.shipIds.length < 2 || draft.squadrons.length >= current.squadronMax}
                  onClick={() =>
                    setDraft({ ...draft, squadrons: splitSquadron(draft.squadrons, squadron.key, t('fleets.squadronN', { number: draft.squadrons.length + 1 })) })
                  }
                  type="button"
                >
                  {t('fleets.squadronSplit')}
                </button>
                <button
                  className="btn fl-btn fl-btn--small"
                  disabled={index === 0}
                  onClick={() => setDraft({ ...draft, squadrons: mergeSquadron(draft.squadrons, squadron.key, draft.squadrons[index - 1].key) })}
                  type="button"
                >
                  {t('fleets.squadronMerge')}
                </button>
              </div>

              {draft.squadrons.length > 1 && squadron.shipIds.length === 0 ? (
                <button
                  className="btn fl-btn fl-btn--small"
                  onClick={() => setDraft({ ...draft, squadrons: removeSquadron(draft.squadrons, squadron.key) })}
                  type="button"
                >
                  {t('fleets.squadronRemove')}
                </button>
              ) : null}
            </fieldset>
          ))}

          {over ? <Alert kind="error">{t('fleets.formationShareOver')}</Alert> : null}

          <button
            className="btn fl-btn fl-btn--small"
            disabled={busy || draft.squadrons.length >= current.squadronMax}
            onClick={() =>
              setDraft({
                ...draft,
                squadrons: [
                  ...draft.squadrons,
                  newSquadron(draft.squadrons, t('fleets.squadronN', { number: draft.squadrons.length + 1 }), behaviorOptions[0]?.code ?? '', ruleOptions[0]?.code ?? ''),
                ],
              })
            }
            type="button"
          >
            {t('fleets.squadronAdd')}
          </button>
        </>
      ) : null}
    </FleetDialog>
  );
}

/**
 * Reads a field of a number into a share of a zone or a stock: from zero to one.
 *
 * @param text What the player typed.
 * @param scale The number the whole is written as: one, or a hundred for percents.
 * @returns The share, from zero to one.
 */
function clampUnit(text: string, scale = 1): number {
  const number = Number(text);

  if (!Number.isFinite(number)) {
    return 0;
  }

  return Math.min(1, Math.max(0, number / scale));
}

/**
 * The share a squadron holds of a stock.
 *
 * @param shares The shares of the squadron.
 * @param kind The kind of the stock.
 * @param partTypeId The part.
 * @returns The share, zero when none is set.
 */
function shareOf(shares: readonly BattleHoldShare[], kind: string, partTypeId: number): number {
  return shares.find((share) => share.kind === kind && share.partTypeId === partTypeId)?.share ?? 0;
}
