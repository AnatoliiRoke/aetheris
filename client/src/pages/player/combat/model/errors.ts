import type { MessageKey } from '../../../../i18n/uk';
import { ApiError } from '../../../../api/http';

/**
 * The refusals of the server that have their own text on the battle screen.
 */
const known: ReadonlySet<string> = new Set([
  'combat_unknown',
  'combat_phase_invalid',
  'combat_order_invalid',
  'combat_target_not_visible',
  'combat_outside_zone',
  'combat_hold_over_capacity',
  'combat_squadron_invalid',
  'combat_segment_unknown',
  'combat_not_participant',
  'combat_order_too_soon',
]);

/**
 * The key of the text for the code of a refusal; a code without a text of its own gets the general one.
 *
 * @param code The code of the refusal.
 */
export function errorKey(code: string): MessageKey {
  return (known.has(code) ? `combat.error.${code}` : 'combat.error.unknown') as MessageKey;
}

/**
 * The code a failed command carries.
 *
 * @param error What was thrown.
 */
export function errorCode(error: unknown): string {
  return error instanceof ApiError ? error.code : error instanceof Error ? error.message : 'unknown';
}
