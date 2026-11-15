import { useMemo, useState } from 'react';
import type { MailLetterDetail } from '../../../api/mailApi';
import { GameIcon } from '../../../components/GameIcon';
import { Glyph } from '../../../components/Glyph';
import { useI18n } from '../../../i18n/useI18n';
import { readScanReport, type ScanReportObject } from './scanReport';
import { loadShortKindCode, readLoadShortReport } from './loadShortReport';
import { combatReportKindCode, readCombatReport } from './combatReport';
import { CombatReportMail } from './CombatReportMail';
import { formatNumber } from '../planetText';
import { useTexts } from '../../../texts/useTexts';
import { markKindOf } from './mailParts';

/**
 * The panel of an open letter (task 00060): the header of the letter, the actions with it, the
 * text and the quick reply.
 *
 * The panel holds no state of its own, apart from the text of the quick reply, so it is drawn
 * again only when the letter changes.
 */

/**
 * The limit of the text of a letter: the server counts it too, so the client only shows the
 * counter of the design.
 */
export const bodyLimit = 2000;

/**
 * The reasons of a complaint, as the design shows them.
 */
const complaintReasons = ['spam', 'abuse', 'offence', 'other'] as const;

/**
 * The panel of an open letter.
 */
export function MailLetterPanel({
  detail,
  busy,
  onReply,
  onForward,
  onToggleSaved,
  onDelete,
  onComplain,
  onSendReply,
  onScanMap,
  onScanFleet,
}: {
  detail: MailLetterDetail;
  busy: boolean;
  onReply: () => void;
  onForward: () => void;
  onToggleSaved: () => void;
  onDelete: () => void;
  onComplain: (reason: string) => void;
  onSendReply: (body: string) => void;
  onScanMap?: (sectorId: number, x: number, y: number) => void;
  onScanFleet?: (object: ScanReportObject) => void;
}) {
  const { t, language } = useI18n();
  const { text } = useTexts();
  const letter = detail.letter;
  const scan = letter.systemKindCode === 'scan_report' ? readScanReport(detail.textParameters) : null;
  const loadShort = letter.systemKindCode === loadShortKindCode ? readLoadShortReport(detail.textParameters) : null;
  const combat = letter.systemKindCode === combatReportKindCode ? readCombatReport(detail.textParameters) : null;
  const mark = markKindOf(letter);
  const [reply, setReply] = useState('');
  const [complaining, setComplaining] = useState(false);

  const paragraphs = useMemo(() => detail.body.split(/\r?\n\r?\n/).filter((part) => part.trim().length > 0), [detail.body]);
  const created = new Date(letter.createdAt);
  const date = Number.isNaN(created.getTime())
    ? ''
    : new Intl.DateTimeFormat(language === 'uk' ? 'uk-UA' : 'en-GB', { dateStyle: 'long', timeStyle: 'short' }).format(created);

  return (
    <article className="mail-letter">
      <header className="mail-letter__head">
        <span className={`mail-tag mail-tag--${mark}`}>{text(letter.categoryNameKey) ?? letter.categoryNameKey}</span>
        <h2 className="mail-letter__subject">{scan ? t('mail.scanTitle') : loadShort ? t('mail.loadShortTitle') : combat ? t('combatReport.title') : letter.subject || text(letter.categoryNameKey) || letter.preview}</h2>
        <div className="mail-letter__meta">
          {letter.senderNickname ? (
            <span className="mail-letter__sender">
              {letter.senderRaceColorKey ? <Glyph colorKey={letter.senderRaceColorKey} small /> : null}
              {letter.senderNickname}
            </span>
          ) : null}
          {letter.senderNickname ? <span>{t('mail.toYou')}</span> : null}
          {date ? <span className="mail-letter__date">{date}</span> : null}
        </div>
        <div aria-label={t('mail.letterActions')} className="mail-letter__actions" role="toolbar">
          {letter.kindCode === 'player' ? (
            <button className="mail-action is-primary" onClick={onReply} type="button">
              <GameIcon name="transfer" size={17} />
              <span>{t('mail.reply')}</span>
            </button>
          ) : null}
          <button className="mail-action" onClick={onForward} type="button">
            <GameIcon name="send" size={17} />
            <span>{t('mail.forward')}</span>
          </button>
          <button aria-pressed={letter.isSaved} className="mail-action" onClick={onToggleSaved} type="button">
            <GameIcon name="star" size={17} />
            <span>{t('mail.save')}</span>
          </button>
          <button className="mail-action" onClick={onDelete} type="button">
            <GameIcon name="trash" size={17} />
            <span>{t('mail.delete')}</span>
          </button>
          {letter.kindCode === 'player' ? (
            <button className="mail-action is-danger" onClick={() => setComplaining((value) => !value)} type="button">
              <GameIcon name="warn" size={17} />
              <span>{t('mail.complain')}</span>
            </button>
          ) : null}
        </div>
      </header>

      {complaining ? (
        <div className="mail-complaint">
          {complaintReasons.map((reason) => (
            <button disabled={busy} key={reason} onClick={() => onComplain(reason)} type="button">
              {t(`mail.complaintReason.${reason}` as never)}
            </button>
          ))}
        </div>
      ) : null}

      <div className="mail-letter__body">
        {scan ? (
          <div>
            <p>{t('mail.scanSummary', { radius: scan.radius, date: new Date(scan.scanned_at).toLocaleString(language) })}</p>
            <p>{t('mail.scanPlace', { sector: scan.sector_name ?? scan.sector_id, x: scan.x, y: scan.y, z: scan.z })}</p>
            {scan.systems.map((system) => (
              <section key={system.id}>
                <h3>{system.name}</h3>
                <p>{system.has_deposits ? t('mail.scanHasDeposits') : t('mail.scanNoDeposits')} · {system.has_gas_giants ? t('mail.scanHasGiants') : t('mail.scanNoGiants')}</p>
                {system.objects.map((object) => <p key={object.id}>{object.name} <button className="btn btn--secondary" type="button" onClick={() => onScanFleet?.(object)}>{t('mail.scanSendFleet')}</button></p>)}
              </section>
            ))}
            {scan.free_fields.length > 0 ? <h3>{t('mail.scanFreeFields')}</h3> : null}
            {scan.free_fields.map((object) => <p key={object.id}>{object.name} <button className="btn btn--secondary" type="button" onClick={() => onScanFleet?.(object)}>{t('mail.scanSendFleet')}</button></p>)}
            <button className="btn btn--secondary" type="button" onClick={() => onScanMap?.(scan.sector_id, scan.x, scan.y)}>{t('mail.scanShowMap')}</button>
          </div>
        ) : loadShort ? (
          <div>
            <p>{t('mail.loadShortSummary', { fleet: loadShort.fleet_name, planet: loadShort.planet_name ?? loadShort.planet_id })}</p>
            <ul>
              {loadShort.items.map((item) => (
                <li key={`${item.kind}:${item.id}:${item.mark_level}:${item.has_race_bonus}`}>
                  {t('mail.loadShortLine', {
                    name: text(item.name_key) ?? item.name_key,
                    requested: formatNumber(item.requested, language),
                    loaded: formatNumber(item.loaded, language),
                  })}{' '}
                  · {t(item.reason_code === 'room' ? 'mail.loadShortReason.room' : 'mail.loadShortReason.stock')}
                </li>
              ))}
            </ul>
          </div>
        ) : combat ? (
          <CombatReportMail report={combat} />
        ) : detail.textKey ? (
          <p className="mail-letter__system">{text(detail.textKey) ?? detail.textKey}</p>
        ) : (
          paragraphs.map((part, index) => <p key={index}>{part}</p>)
        )}
      </div>

      {letter.kindCode === 'player' && letter.senderNickname ? (
        <div className="mail-reply">
          <label className="mail-reply__label" htmlFor="mail-reply">
            {t('mail.replyTo', { name: letter.senderNickname })}
          </label>
          <textarea
            className="mail-reply__text"
            id="mail-reply"
            maxLength={bodyLimit}
            onChange={(event) => setReply(event.target.value)}
            placeholder={t('mail.replyPlaceholder')}
            rows={3}
            value={reply}
          />
          <div className="mail-reply__side">
            <span className="mail-reply__count">
              {reply.length} / {bodyLimit}
            </span>
            <button className="btn btn--primary" disabled={busy || reply.trim().length === 0} onClick={() => onSendReply(reply)} type="button">
              <GameIcon name="send" size={17} />
              {t('mail.send')}
            </button>
          </div>
        </div>
      ) : null}
    </article>
  );
}
