import type { TrainingDesign } from '../../../api/trainingApi';
import { useI18n } from '../../../i18n/useI18n';
import { useTexts } from '../../../texts/useTexts';
import { withCount, type ShipCounts } from './trainingDraft';

/**
 * The ship designs of the player, a row for each: the name, the class of the hull, the room of the hold and the number of ships.
 * The number is a field with two buttons, so it is typed or stepped.
 *
 * @param idPrefix The start of the identifiers of the fields, so two lists on one screen do not meet.
 * @param designs The designs.
 * @param counts The ships by design.
 * @param disabled Whether the numbers are locked.
 * @param onChange Called with the new ships.
 */
export function DesignRows({
  idPrefix,
  designs,
  counts,
  disabled,
  onChange,
}: {
  idPrefix: string;
  designs: readonly TrainingDesign[];
  counts: ShipCounts;
  disabled: boolean;
  onChange: (counts: ShipCounts) => void;
}) {
  const { t } = useI18n();
  const { name } = useTexts();

  return (
    <ul aria-label={t('training.ships')} className="tr-designs">
      {designs.map((design) => {
        const count = counts[design.designId] ?? 0;
        const inputId = `${idPrefix}-${design.designId}`;

        return (
          <li className="tr-design" key={design.designId}>
            <label className="tr-design__name" htmlFor={inputId}>
              {design.name}
            </label>
            <span className="fl-chip">{name(design.classNameKey)}</span>
            <span className="fl-note">{t('training.holdCapacity', { tonnes: design.holdCapacity })}</span>
            <span className="tr-stepper">
              <button
                aria-label={t('training.fewer', { design: design.name })}
                className="btn fl-btn fl-btn--small"
                disabled={disabled || count === 0}
                onClick={() => onChange(withCount(counts, design.designId, count - 1))}
                type="button"
              >
                −
              </button>
              <input
                className="fl-input fl-input--short"
                disabled={disabled}
                id={inputId}
                inputMode="numeric"
                min={0}
                onChange={(event) => onChange(withCount(counts, design.designId, Number(event.target.value)))}
                type="number"
                value={count}
              />
              <button
                aria-label={t('training.more', { design: design.name })}
                className="btn fl-btn fl-btn--small"
                disabled={disabled}
                onClick={() => onChange(withCount(counts, design.designId, count + 1))}
                type="button"
              >
                +
              </button>
            </span>
          </li>
        );
      })}
    </ul>
  );
}
