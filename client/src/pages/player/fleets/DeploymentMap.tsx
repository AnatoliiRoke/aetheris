import { useRef, type KeyboardEvent, type PointerEvent } from 'react';
import { useI18n } from '../../../i18n/useI18n';
import type { DraftSquadron } from './formationDraft';

/** The width of the drawing; the zone is a rectangle of it, a place is a share of that. */
const mapWidth = 200;

/** The height of the drawing. */
const mapHeight = 100;

/** The radius of a squadron marker. */
const markerRadius = 9;

/** How far a key moves a marker, as a share of the zone. */
const keyStep = 0.05;

/**
 * The map of the deployment zone (task 00071): a marker for every squadron that the player drags to a
 * place. The horizontal axis is the edge the fleet stands at, the vertical one is the depth, with the own
 * edge at the bottom. The same places are in the number fields next to it, so the map is not the only way.
 *
 * @param squadrons The squadrons of the formation.
 * @param onPlace Called with the key of the squadron and its new place, as shares from zero to one.
 */
export function DeploymentMap({
  squadrons,
  onPlace,
}: {
  squadrons: readonly DraftSquadron[];
  onPlace: (key: number, deployX: number, deployY: number) => void;
}) {
  const { t } = useI18n();
  const svgRef = useRef<SVGSVGElement>(null);
  const dragging = useRef<number | null>(null);

  const placeFromPointer = (key: number, event: PointerEvent<SVGElement>) => {
    const box = svgRef.current?.getBoundingClientRect();

    if (box === undefined || box.width === 0 || box.height === 0) {
      return;
    }

    onPlace(key, (event.clientX - box.left) / box.width, 1 - (event.clientY - box.top) / box.height);
  };

  const onKey = (squadron: DraftSquadron, event: KeyboardEvent<SVGGElement>) => {
    const moves: Record<string, [number, number]> = {
      ArrowLeft: [-keyStep, 0],
      ArrowRight: [keyStep, 0],
      ArrowUp: [0, keyStep],
      ArrowDown: [0, -keyStep],
    };
    const move = moves[event.key];

    if (move === undefined) {
      return;
    }

    event.preventDefault();
    onPlace(squadron.key, squadron.deployX + move[0], squadron.deployY + move[1]);
  };

  return (
    <svg
      aria-label={t('fleets.deployMap')}
      className="fl-map"
      ref={svgRef}
      role="group"
      viewBox={`0 0 ${mapWidth} ${mapHeight}`}
    >
      <rect className="fl-map__zone" height={mapHeight} width={mapWidth} x={0} y={0} />
      <line className="fl-map__edge" x1={0} x2={mapWidth} y1={mapHeight} y2={mapHeight} />
      {squadrons.map((squadron, index) => (
        <g
          aria-label={t('fleets.deployMarker', { number: index + 1 })}
          aria-valuemax={1}
          aria-valuemin={0}
          aria-valuenow={squadron.deployX}
          aria-valuetext={`${Math.round(squadron.deployX * 100)}%, ${Math.round(squadron.deployY * 100)}%`}
          className="fl-map__marker"
          key={squadron.key}
          onKeyDown={(event) => onKey(squadron, event)}
          onPointerDown={(event) => {
            dragging.current = squadron.key;
            event.currentTarget.setPointerCapture?.(event.pointerId);
            placeFromPointer(squadron.key, event);
          }}
          onPointerMove={(event) => {
            if (dragging.current === squadron.key) {
              placeFromPointer(squadron.key, event);
            }
          }}
          onPointerUp={() => {
            dragging.current = null;
          }}
          role="slider"
          tabIndex={0}
        >
          <circle cx={squadron.deployX * mapWidth} cy={(1 - squadron.deployY) * mapHeight} r={markerRadius} />
          <text dy="0.35em" x={squadron.deployX * mapWidth} y={(1 - squadron.deployY) * mapHeight}>
            {index + 1}
          </text>
        </g>
      ))}
    </svg>
  );
}
