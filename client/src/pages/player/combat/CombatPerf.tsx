import { useMemo } from 'react';
import { combatConfig } from '../../../config/combat';
import { CombatField } from './CombatField';
import { FpsOverlay } from './FpsOverlay';
import { syntheticModel } from './model/synthetic';
import { FpsMeter } from './scene/FpsMeter';
import type { SceneCallbacks } from './scene/types';

const noop = () => undefined;

/**
 * The scene for the frame rate meter: a large battle with nothing to give orders to.
 */
export function CombatPerf() {
  const meter = useMemo(() => new FpsMeter(), []);
  const model = useMemo(() => syntheticModel(combatConfig.perfShips), []);
  const callbacks = useMemo<SceneCallbacks>(() => ({ onSelect: noop, onAddPoint: noop, onMovePoint: noop, onRemovePoint: noop, onFocus: noop, onPlace: noop }), []);

  return (
    <div className="cb">
      <CombatField callbacks={callbacks} meter={meter} model={model} />
      <FpsOverlay meter={meter} />
    </div>
  );
}
