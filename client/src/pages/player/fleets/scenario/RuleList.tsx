import { useState } from 'react';
import type { CombatReferences } from '../../../../api/scenarioApi';
import { useI18n } from '../../../../i18n/useI18n';
import { RuleRow } from './RuleRow';
import { moveRule, type DraftRule, type SquadronChoice } from './scenarioDraft';

/**
 * The rules of the scenario in their order. A row is moved by its handle: dragged over another row, or with the arrow keys.
 * The order is the order of the checks, so the list never sorts itself.
 *
 * @param draft The rows.
 * @param references The references.
 * @param squadrons The squadrons of the formations of the fleet.
 * @param formations The formations of the fleet by id.
 * @param showFaults Whether the faults of the fields are shown.
 * @param onChange Takes the changed rows.
 */
export function RuleList({
  draft,
  references,
  squadrons,
  formations,
  showFaults,
  onChange,
}: {
  draft: readonly DraftRule[];
  references: CombatReferences;
  squadrons: readonly SquadronChoice[];
  formations: ReadonlyMap<number, string>;
  showFaults: boolean;
  onChange: (draft: DraftRule[]) => void;
}) {
  const { t } = useI18n();
  const [dragIndex, setDragIndex] = useState<number | null>(null);

  return (
    <ol
      aria-label={t('scenario.rules')}
      className="fl-rules"
      onDragOver={(event) => {
        if (dragIndex !== null) {
          event.preventDefault();
        }
      }}
    >
      {draft.map((rule, index) => (
        <RuleRow
          formations={formations}
          index={index}
          key={rule.key}
          moves={{
            dragging: dragIndex === index,
            onDragStart: (event) => {
              event.dataTransfer.effectAllowed = 'move';
              event.dataTransfer.setData('text/plain', String(rule.key));
              setDragIndex(index);
            },
            onDragEnd: () => setDragIndex(null),
            onDragEnter: () => {
              if (dragIndex !== null && dragIndex !== index) {
                onChange(moveRule(draft, dragIndex, index));
                setDragIndex(index);
              }
            },
            onMove: (delta) => onChange(moveRule(draft, index, index + delta)),
          }}
          onChange={(next) => onChange(draft.map((entry) => (entry.key === rule.key ? next : entry)))}
          onRemove={() => onChange(draft.filter((entry) => entry.key !== rule.key))}
          references={references}
          rule={rule}
          showFaults={showFaults}
          squadrons={squadrons}
        />
      ))}
    </ol>
  );
}
