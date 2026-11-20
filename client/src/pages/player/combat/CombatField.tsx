import { useEffect, useRef, useState } from 'react';
import { combatConfig } from '../../../config/combat';
import { useI18n } from '../../../i18n/useI18n';
import { CombatScene } from './scene/CombatScene';
import type { FpsMeter } from './scene/FpsMeter';
import { readFont, readPalette } from './scene/palette';
import type { SceneCallbacks, SceneModel } from './scene/types';
import { isMobileScreen, webglAvailable } from './scene/webgl';

/**
 * The field of the battle (task 00069): the container of the scene of PixiJS. The scene is made when the field is shown and
 * taken down when it goes; the model it draws is replaced whenever the page hands over a new one. Where WebGL is missing the
 * field is a message.
 *
 * @param model What the scene draws.
 * @param callbacks What the player does on the field.
 * @param meter The frame rate meter, in the developer mode.
 */
export function CombatField({ model, callbacks, meter }: { model: SceneModel; callbacks: SceneCallbacks; meter?: FpsMeter }) {
  const { t } = useI18n();
  const container = useRef<HTMLDivElement>(null);
  const scene = useRef<CombatScene | null>(null);
  const latest = useRef({ model, callbacks });
  const [supported] = useState(webglAvailable);

  latest.current = { model, callbacks };

  useEffect(() => {
    if (!supported || container.current === null) {
      return undefined;
    }

    let gone = false;
    const target = container.current;

    CombatScene.create(target, {
      // The page may swap its handlers between frames; the scene always calls the newest.
      callbacks: {
        onSelect: (id) => latest.current.callbacks.onSelect(id),
        onAddPoint: (id, point) => latest.current.callbacks.onAddPoint(id, point),
        onMovePoint: (id, index, point) => latest.current.callbacks.onMovePoint(id, index, point),
        onRemovePoint: (id, index) => latest.current.callbacks.onRemovePoint(id, index),
        onFocus: (shipId) => latest.current.callbacks.onFocus(shipId),
        onPlace: (id, point) => latest.current.callbacks.onPlace(id, point),
      },
      labels: {
        ghost: (cycle) => t('combat.seenInCycle', { cycle: cycle + 1 }),
        ownZone: t('combat.ownZone'),
        radar: (range) => t('combat.ringRadar', { range: Math.round(range) }),
        weapon: (range) => t('combat.ringWeapon', { range: Math.round(range) }),
      },
      palette: readPalette(),
      fontFamily: readFont(),
      mobile: isMobileScreen(combatConfig.mobileMaxWidth),
      meter,
    }).then(
      (created) => {
        if (gone) {
          created.destroy();

          return;
        }

        scene.current = created;
        created.setModel(latest.current.model);
      },
      () => undefined,
    );

    return () => {
      gone = true;
      scene.current?.destroy();
      scene.current = null;
    };
    // The scene is made once for the field; the language of its few words is read when it is made.
    // oxlint-disable-next-line react-hooks/exhaustive-deps
  }, [supported, meter]);

  useEffect(() => {
    scene.current?.setModel(model);
  }, [model]);

  if (!supported) {
    return (
      <div className="cb-field cb-field--missing" role="alert">
        {t('combat.webglMissing')}
      </div>
    );
  }

  return (
    <div className="cb-field">
      <div aria-label={t('combat.field')} className="cb-field__canvas" ref={container} role="application" />
      <div className="cb-field__zoom">
        <button aria-label={t('combat.zoomIn')} className="fl-iconbtn" onClick={() => scene.current?.zoomBy(combatConfig.wheelZoomStep * combatConfig.wheelZoomStep)} type="button">
          +
        </button>
        <button aria-label={t('combat.zoomOut')} className="fl-iconbtn" onClick={() => scene.current?.zoomBy(1 / (combatConfig.wheelZoomStep * combatConfig.wheelZoomStep))} type="button">
          −
        </button>
        <button aria-label={t('combat.zoomFit')} className="fl-iconbtn" onClick={() => scene.current?.fit()} type="button">
          ⤢
        </button>
      </div>
    </div>
  );
}
