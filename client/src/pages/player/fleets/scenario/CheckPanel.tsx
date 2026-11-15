import { useEffect, useState } from 'react';
import type { ScenarioCheck } from '../../../../api/scenarioApi';
import { ApiError } from '../../../../api/http';
import { useApi } from '../../../../api/useApi';
import { Alert } from '../../../../components/Alert';
import { useI18n } from '../../../../i18n/useI18n';
import type { MessageKey } from '../../../../i18n/uk';
import { clockTickMs } from '../../clock';
import { scenarioOpponents } from './scenarioDraft';

/** The code of the refusal of a check that came too soon. */
const tooSoonCode = 'combat_scenario_check_too_soon';

/** The code of the refusal of a check of a fleet without ships. */
const fleetEmptyCode = 'combat_scenario_fleet_empty';

/** The milliseconds in a second. */
const millisecondsInSecond = 1000;

/** The seconds in a minute, and the digits a part of the time has. */
const secondsInMinute = 60;
const timePartDigits = 2;

/**
 * Writes the seconds left as minutes and seconds.
 */
function clockText(seconds: number): string {
  const minutes = Math.floor(seconds / secondsInMinute);

  return `${String(minutes).padStart(timePartDigits, '0')}:${String(seconds % secondsInMinute).padStart(timePartDigits, '0')}`;
}

/**
 * The check of the saved scenario against a test opponent (task 00070): the player picks the opponent, the server plays the battle
 * and answers with the outcome, the losses of both sides, the cycles and the rules that acted. The server limits how often a check may
 * run; while it is not allowed the button says when the next one is, counted by a local timer that never asks the server.
 *
 * @param fleetId The fleet.
 * @param dirty Whether the rows hold changes that are not saved: the check plays the saved scenario.
 * @param availableAt The moment the next check is allowed, or `null`.
 * @param describeRule Writes the rule of a place of the saved scenario as a sentence.
 * @param onRefresh Asks the dialog to read the scenario again, so it learns when the next check is allowed.
 */
export function CheckPanel({
  fleetId,
  dirty,
  availableAt,
  describeRule,
  onRefresh,
}: {
  fleetId: number;
  dirty: boolean;
  availableAt: string | null;
  describeRule: (position: number) => string;
  onRefresh: () => void;
}) {
  const { t } = useI18n();
  const { scenario: scenarioApi } = useApi();
  const [opponent, setOpponent] = useState<string>(scenarioOpponents[0]);
  const [running, setRunning] = useState(false);
  const [result, setResult] = useState<{ check: ScenarioCheck; opponent: string } | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [now, setNow] = useState(() => Date.now());

  const waitUntil = availableAt === null ? 0 : Date.parse(availableAt);
  const waiting = waitUntil > now;

  useEffect(() => {
    if (!waiting) {
      return undefined;
    }

    const timer = window.setInterval(() => setNow(Date.now()), clockTickMs);

    return () => window.clearInterval(timer);
  }, [waiting]);

  const run = async () => {
    setRunning(true);
    setError(null);

    try {
      const check = await scenarioApi.checkScenario({ fleetId, opponent });

      setResult({ check, opponent });
      onRefresh();
    } catch (failure) {
      if (failure instanceof ApiError && failure.code === tooSoonCode) {
        setError(t('scenario.checkTooSoon'));
        onRefresh();
      } else if (failure instanceof ApiError && failure.code === fleetEmptyCode) {
        setError(t('scenario.errorFleetEmpty'));
      } else {
        setError(t('scenario.errorFailed'));
      }
    } finally {
      setNow(Date.now());
      setRunning(false);
    }
  };

  const secondsLeft = Math.max(0, Math.ceil((waitUntil - now) / millisecondsInSecond));

  return (
    <section aria-labelledby="scenario-check-title" className="fl-check">
      <h3 className="fl-section__title" id="scenario-check-title">
        {t('scenario.checkTitle')}
      </h3>
      <p className="fl-note">{t('scenario.checkLead')}</p>
      {dirty ? <p className="fl-note fl-note--warn">{t('scenario.checkUnsaved')}</p> : null}

      <div className="fl-field">
        <label className="fl-label" htmlFor="scenario-opponent">
          {t('scenario.opponent')}
        </label>
        <select className="fl-input" disabled={running} id="scenario-opponent" onChange={(event) => setOpponent(event.target.value)} value={opponent}>
          {scenarioOpponents.map((option) => (
            <option key={option} value={option}>
              {t(`scenario.opponent.${option}` as MessageKey)}
            </option>
          ))}
        </select>
      </div>

      <div className="fl-row fl-row--wrap">
        <button className="btn fl-btn" disabled={running || waiting} onClick={() => void run()} type="button">
          {running ? t('scenario.checkRunning') : t('scenario.checkRun')}
        </button>
        <span className="fl-note">{waiting ? t('scenario.checkNext', { time: clockText(secondsLeft) }) : t('scenario.checkRate')}</span>
      </div>

      {running ? (
        <Alert kind="info" title={t('scenario.checkWait')}>
          {t('scenario.checkWaitText')}
        </Alert>
      ) : null}
      {error !== null ? <Alert kind="error">{error}</Alert> : null}

      {result !== null ? (
        <div aria-live="polite" className="fl-check__result">
          <h4 className="fl-templates__title">{t('scenario.resultTitle', { opponent: t(`scenario.opponent.${result.opponent}` as MessageKey) })}</h4>
          <p className={`fl-check__outcome fl-check__outcome--${result.check.outcome}`}>{t(`scenario.outcome.${result.check.outcome}` as MessageKey)}</p>
          <dl className="fl-facts">
            <div>
              <dt>{t('scenario.myLosses')}</dt>
              <dd>{Math.round(result.check.myLossesPct)} %</dd>
            </div>
            <div>
              <dt>{t('scenario.opponentLosses')}</dt>
              <dd>{Math.round(result.check.opponentLossesPct)} %</dd>
            </div>
            <div>
              <dt>{t('scenario.cycles')}</dt>
              <dd>{result.check.cycles}</dd>
            </div>
          </dl>
          <h4 className="fl-templates__title">{t('scenario.fired')}</h4>
          {result.check.fired.length === 0 ? (
            <p className="fl-note">{t('scenario.firedNone')}</p>
          ) : (
            <ul className="fl-check__fired">
              {result.check.fired.map((entry) => (
                <li key={`${entry.cycle}-${entry.position}`}>
                  <strong>{t('scenario.firedCycle', { cycle: entry.cycle + 1 })}</strong> · {describeRule(entry.position)}
                </li>
              ))}
            </ul>
          )}
          <p className="fl-note">{t('scenario.estimate')}</p>
        </div>
      ) : null}
    </section>
  );
}
