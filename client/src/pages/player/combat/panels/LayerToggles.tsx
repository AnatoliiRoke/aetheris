import { useI18n } from '../../../../i18n/useI18n';
import type { SceneLayers } from '../scene/types';

const layerKeys = ['routes', 'myTracks', 'enemyTracks', 'ranges', 'fog', 'lastKnown'] as const;

/**
 * The switches of the layers of the field.
 *
 * @param layers Which layers are on.
 * @param onToggle Called with the layer and its new state.
 */
export function LayerToggles({ layers, onToggle }: { layers: SceneLayers; onToggle: (layer: keyof SceneLayers, on: boolean) => void }) {
  const { t } = useI18n();

  return (
    <fieldset className="cb-layers">
      <legend className="cb-layers__legend">{t('combat.layers')}</legend>
      {layerKeys.map((layer) => (
        <label className="cb-layers__item" key={layer}>
          <input checked={layers[layer]} onChange={(event) => onToggle(layer, event.target.checked)} type="checkbox" />
          {t(`combat.layer.${layer}` as 'combat.layer.routes')}
        </label>
      ))}
    </fieldset>
  );
}
