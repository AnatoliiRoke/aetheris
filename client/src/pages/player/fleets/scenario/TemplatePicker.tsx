import type { ScenarioTemplate } from '../../../../api/scenarioApi';
import { useI18n } from '../../../../i18n/useI18n';
import { useTexts } from '../../../../texts/useTexts';

/**
 * The list of the ready templates a scenario may start from. A template replaces the rules, so the panel says so before it applies.
 *
 * @param templates The templates.
 * @param currentCode The template the rules came from, or `null`.
 * @param busy Whether a command is running.
 * @param onApply Applies a template.
 * @param onCancel Closes the panel.
 */
export function TemplatePicker({
  templates,
  currentCode,
  busy,
  onApply,
  onCancel,
}: {
  templates: readonly ScenarioTemplate[];
  currentCode: string | null;
  busy: boolean;
  onApply: (templateCode: string) => void;
  onCancel: () => void;
}) {
  const { t } = useI18n();
  const { name, text } = useTexts();

  return (
    <section aria-label={t('scenario.templateTitle')} className="fl-templates">
      <h4 className="fl-templates__title">{t('scenario.templateTitle')}</h4>
      <p className="fl-note">{t('scenario.templateReplaces')}</p>
      <ul className="fl-templates__list">
        {templates.map((template) => (
          <li className="fl-templates__item" key={template.code}>
            <div>
              <strong>{name(template.nameKey, template.code)}</strong>
              {template.code === currentCode ? <span className="fl-chip">{t('scenario.templateCurrent')}</span> : null}
              {text(template.descriptionKey) !== undefined ? <p className="fl-note">{text(template.descriptionKey)}</p> : null}
            </div>
            <button className="btn fl-btn fl-btn--small" disabled={busy} onClick={() => onApply(template.code)} type="button">
              {t('scenario.templateApply')}
            </button>
          </li>
        ))}
      </ul>
      <div className="fl-panel__buttons">
        <button className="btn fl-btn fl-btn--small" onClick={onCancel} type="button">
          {t('scenario.templateCancel')}
        </button>
      </div>
    </section>
  );
}
