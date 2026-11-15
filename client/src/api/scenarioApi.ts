import type { HttpClient } from './http';
import { camelize } from './planetApi';

/**
 * What the action of a rule names (task 00070): the server sends the list of what each action needs, so
 * the editor asks for exactly that.
 */
export type ScenarioParameter = 'formation' | 'squadron' | 'behavior' | 'target_rule';

/**
 * The parameters of the action of a rule. A parameter an action does not need is `null`.
 */
export interface ScenarioActionParams {
  /** The formation to apply, in the deployment only. */
  formationId: number | null;
  /** The squadron of a formation; `null` for the squadrons that meet the condition, or for no squadron. */
  squadronId: number | null;
  behaviorCode: string | null;
  targetRuleCode: string | null;
}

/**
 * A rule «if → then» of a scenario (task 00067).
 */
export interface ScenarioRule {
  /** The place of the rule, from one. */
  position: number;
  conditionCode: string;
  /** One of `<`, `<=`, `>`, `>=`, `=`. */
  operator: string;
  value: number;
  actionCode: string;
  actionParams: ScenarioActionParams;
}

/**
 * The scenario of a fleet.
 */
export interface Scenario {
  fleetId: number;
  /** The template the rules were copied from; `null` after the player changed them. */
  templateCode: string | null;
  /** The version a save must quote. */
  version: number;
  /** How many rules a scenario may have. */
  ruleMax: number;
  rules: ScenarioRule[];
  updatedAt: string;
  /** The moment the next check is allowed; `null` when one may start now. */
  checkAvailableAt: string | null;
}

/**
 * A condition of a rule with what the editor needs to ask for its value.
 */
export interface ScenarioCondition {
  code: string;
  nameKey: string;
  descriptionKey: string;
  /** `ratio`, `percent`, `cycle` or `flag`: the client has a text for each. */
  unit: string;
  min: number;
  max: number;
  /** Whether the condition looks at squadrons, so an action on a squadron may take the ones that meet it. */
  aboutSquadron: boolean;
}

/**
 * An action of a rule with what the editor needs to ask for its parameters.
 */
export interface ScenarioAction {
  code: string;
  nameKey: string;
  descriptionKey: string;
  parameters: ScenarioParameter[];
  /** `deploy` or `orders`. */
  phase: string;
}

/**
 * A ready scenario a fleet may start from.
 */
export interface ScenarioTemplate {
  code: string;
  nameKey: string;
  descriptionKey: string;
  isDefault: boolean;
}

/**
 * A behavior or a rule of the targets a squadron may name.
 */
export interface CombatReference {
  code: string;
  nameKey: string;
  descriptionKey: string;
  logicCode: string;
}

/**
 * The references the combat screens show by name.
 */
export interface CombatReferences {
  behaviors: CombatReference[];
  targetRules: CombatReference[];
  scenarioConditions: ScenarioCondition[];
  scenarioActions: ScenarioAction[];
  scenarioTemplates: ScenarioTemplate[];
}

/**
 * A rule that acted in a check.
 */
export interface ScenarioFired {
  /** The cycle the rule acted in, from zero. */
  cycle: number;
  /** The place of the rule in the scenario, from one. */
  position: number;
}

/**
 * The outcome of a check of a scenario against a test opponent.
 */
export interface ScenarioCheck {
  /** `victory`, `defeat` or `draw`. */
  outcome: string;
  myLossesPct: number;
  opponentLossesPct: number;
  cycles: number;
  fired: ScenarioFired[];
}

/**
 * The scenarios of the fleets (tasks 00067, 00070).
 */
export interface ScenarioApi {
  /** Reads the references the editor of a scenario names its rows from. */
  combatReferences(): Promise<CombatReferences>;
  /** Reads the scenario of a fleet; a fleet that never had one gets the default template. */
  scenario(fleetId: number): Promise<Scenario>;
  /** Saves the rules; the version is the one the player read. */
  saveScenario(request: { fleetId: number; expectedVersion: number; rules: ScenarioRule[] }): Promise<Scenario>;
  /** Replaces the rules with the rules of a template. */
  applyScenarioTemplate(request: { fleetId: number; templateCode: string }): Promise<Scenario>;
  /** Plays the saved scenario against a test opponent on the server. */
  checkScenario(request: { fleetId: number; opponent: string }): Promise<ScenarioCheck>;
}

const prefix = '/api/v1/combat';

/**
 * The scenarios over HTTP.
 */
export function createScenarioApi(http: HttpClient): ScenarioApi {
  return {
    async combatReferences() {
      return camelize<CombatReferences>(await http.get<unknown>(`${prefix}/references`));
    },
    async scenario(fleetId) {
      return camelize<Scenario>(await http.get<unknown>(`${prefix}/scenarios/${fleetId}`));
    },
    async saveScenario(request) {
      return camelize<Scenario>(
        await http.command<unknown>(`${prefix}/scenarios/save`, {
          fleet_id: request.fleetId,
          expected_version: request.expectedVersion,
          rules: request.rules.map((rule) => ({
            position: rule.position,
            condition_code: rule.conditionCode,
            operator: rule.operator,
            value: rule.value,
            action_code: rule.actionCode,
            action_params: {
              formation_id: rule.actionParams.formationId,
              squadron_id: rule.actionParams.squadronId,
              behavior_code: rule.actionParams.behaviorCode,
              target_rule_code: rule.actionParams.targetRuleCode,
            },
          })),
        }),
      );
    },
    async applyScenarioTemplate(request) {
      return camelize<Scenario>(
        await http.command<unknown>(`${prefix}/scenarios/template`, { fleet_id: request.fleetId, template_code: request.templateCode }),
      );
    },
    async checkScenario(request) {
      return camelize<ScenarioCheck>(
        await http.command<unknown>(`${prefix}/scenarios/check`, { fleet_id: request.fleetId, opponent: request.opponent }),
      );
    },
  };
}
