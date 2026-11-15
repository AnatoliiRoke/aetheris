/**
 * The report of a battle (tasks 00066, 00070): the parameters the server keeps with the letter of the kind `combat_report`.
 * What the player knows about the enemy is only what his side saw, so the server counts the enemy losses from the seen ships.
 */

import { battleAddress } from '../combat/model/address';

/** The kind of the letter of the report of a battle. */
export const combatReportKindCode = 'combat_report';

/** Ships of one project that the player lost. */
export interface CombatReportLoss {
  design_id: number;
  design_name: string;
  class_name_key: string | null;
  count: number;
  crew: number;
}

/** A ship that survived with damage. */
export interface CombatReportDamaged {
  ship_id: number;
  design_id: number;
  design_name: string;
  class_name_key: string | null;
  hull_percent: number;
  modules_destroyed: number;
}

/** A resource the collectors of the player took from the debris. */
export interface CombatReportDebris {
  resource_type_id: number;
  amount: number;
}

/** The enemy ships of one class that the side saw, and how many of them were destroyed. */
export interface CombatReportEnemyLoss {
  hull_group_id: number;
  class_name_key: string | null;
  /** The seen ships of the class that are destroyed. */
  count: number;
  /** The ships of the class that the side saw. */
  seen: number;
}

/** A fleet of the player in the battle. */
export interface CombatReportFleet {
  fleet_id: number;
  name: string;
  ships_before: number;
  ships_after: number;
}

/** The report of a battle. */
export interface CombatReport {
  battle_id: number;
  /** `victory`, `defeat` or `draw`. */
  result: string;
  /** `attacker` or `defender`. */
  role: string;
  cycles: number;
  max_cycles: number;
  sector_id: number;
  opponents: string[];
  fleets: CombatReportFleet[];
  losses: CombatReportLoss[];
  damaged: CombatReportDamaged[];
  debris: CombatReportDebris[];
  enemy_losses: CombatReportEnemyLoss[];
  fleets_lost: number[];
}

/**
 * Reads the parameters of a letter of a battle report, or nothing when they are not the report.
 *
 * @param value The parameters of the letter as a document.
 */
export function readCombatReport(value: string | null): CombatReport | null {
  if (!value) return null;
  try {
    const report = JSON.parse(value) as Partial<CombatReport>;

    if (typeof report.battle_id !== 'number' || typeof report.result !== 'string') {
      return null;
    }

    return {
      battle_id: report.battle_id,
      result: report.result,
      role: report.role ?? '',
      cycles: report.cycles ?? 0,
      max_cycles: report.max_cycles ?? 0,
      sector_id: report.sector_id ?? 0,
      opponents: report.opponents ?? [],
      fleets: report.fleets ?? [],
      losses: report.losses ?? [],
      damaged: report.damaged ?? [],
      debris: report.debris ?? [],
      enemy_losses: report.enemy_losses ?? [],
      fleets_lost: report.fleets_lost ?? [],
    };
  } catch {
    return null;
  }
}

/**
 * The address of the screen where a finished battle is looked at without orders.
 *
 * @param battleId The battle.
 */
export function battleViewPath(battleId: number): string {
  return battleAddress(battleId, true);
}
