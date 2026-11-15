import { screen, within } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import { fakeTextsApi, renderPanel, sampleMailLetter, sampleMailLetterDetail, sampleTexts } from '../../../test/renderPage';
import { MailLetterPanel } from '../mail/MailLetterPanel';
import { battleViewPath, readCombatReport, type CombatReport } from '../mail/combatReport';

const report = (overrides: Partial<CombatReport> = {}): CombatReport => ({
  battle_id: 42,
  result: 'victory',
  role: 'attacker',
  cycles: 4,
  max_cycles: 6,
  sector_id: 3,
  opponents: ['Krell_77'],
  fleets: [
    { fleet_id: 1, name: 'Аврора-1', ships_before: 12, ships_after: 10 },
    { fleet_id: 2, name: 'Аврора-2', ships_before: 4, ships_after: 0 },
  ],
  losses: [
    { design_id: 7, design_name: 'Сокіл', class_name_key: 'production.part_group.hull_1.name', count: 1, crew: 40 },
    { design_id: 8, design_name: 'Щит', class_name_key: 'production.part_group.hull_2.name', count: 1, crew: 25 },
  ],
  damaged: [{ ship_id: 5, design_id: 9, design_name: 'Молот-2', class_name_key: 'production.part_group.hull_3.name', hull_percent: 46, modules_destroyed: 2 }],
  debris: [{ resource_type_id: 1, amount: 2480 }],
  enemy_losses: [{ hull_group_id: 1, class_name_key: 'production.part_group.hull_1.name', count: 6, seen: 9 }],
  fleets_lost: [2],
  ...overrides,
});

const texts = () =>
  fakeTextsApi({
    ...sampleTexts,
    uk: {
      ...sampleTexts.uk,
      'production.part_group.hull_1.name': 'Рейдер',
      'production.part_group.hull_2.name': 'Ескорт',
      'production.part_group.hull_3.name': 'Крейсер',
      'world.resource.resource_1.name': 'Залізо',
      'mail.combat_report': 'Звіт бою',
    },
  });

const letter = (parameters: CombatReport | string | null) =>
  sampleMailLetterDetail({
    letter: sampleMailLetter({ systemKindCode: 'combat_report', kindCode: 'system', senderNickname: null, senderRaceColorKey: null, subject: '' }),
    body: '',
    textKey: 'mail.combat_report',
    textParameters: typeof parameters === 'string' || parameters === null ? parameters : JSON.stringify(parameters),
  });

const open = (detail: ReturnType<typeof letter>) =>
  renderPanel(
    <MailLetterPanel
      busy={false}
      detail={detail}
      onComplain={vi.fn()}
      onDelete={vi.fn()}
      onForward={vi.fn()}
      onReply={vi.fn()}
      onSendReply={vi.fn()}
      onToggleSaved={vi.fn()}
    />,
    { texts: texts() },
  );

describe('the letter of the report of a battle (task 00070)', () => {
  it('shows who won, against whom, where and for how long', async () => {
    open(letter(report()));

    expect(await screen.findByText('Перемога')).toBeInTheDocument();
    expect(screen.getByText('Ви билися як нападник · проти Krell_77')).toBeInTheDocument();
    expect(screen.getByText(/Сектор 3 · Циклів: 4 з 6 · Втрачено кораблів: 2/)).toBeInTheDocument();
  });

  it('lists the losses by project with the crews and the total', async () => {
    open(letter(report()));

    const table = await screen.findByRole('table');

    expect(within(table).getByText('Сокіл')).toBeInTheDocument();
    expect(within(table).getByText('Рейдер')).toBeInTheDocument();
    expect(within(table).getByText('Разом').closest('tr')).toHaveTextContent('−265');
  });

  it('lists the damaged ships with a link to the shipyard, and says so when there are none', async () => {
    const { unmount } = open(letter(report()));

    expect(await screen.findByText('Молот-2')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Відремонтувати на верфі' })).toHaveAttribute('href', '/shipyard');
    unmount();

    open(letter(report({ damaged: [] })));

    expect(await screen.findByText('Пошкоджених кораблів немає: уцілілі кораблі в повному порядку.')).toBeInTheDocument();
    expect(screen.queryByRole('link', { name: 'Відремонтувати на верфі' })).not.toBeInTheDocument();
  });

  it('names the debris by the reference of the world and the enemy losses only from what was seen', async () => {
    open(letter(report()));

    expect(await screen.findByText(/Залізо \+2/)).toBeInTheDocument();
    expect(screen.getByText(/Рейдер: 6 з побачених 9/)).toBeInTheDocument();
    expect(screen.getByText('Враховано лише кораблі, які ви бачили.')).toBeInTheDocument();
  });

  it('shows what is left of the fleets and marks a fleet that is lost', async () => {
    open(letter(report()));

    expect(await screen.findByText(/10 з 12 кораблів/)).toBeInTheDocument();
    expect(screen.getByText(/0 з 4 кораблів · Флот втрачено/)).toBeInTheDocument();
  });

  it('opens the view of the battle and the fleets from the letter', async () => {
    open(letter(report()));

    expect(await screen.findByRole('link', { name: 'Переглянути бій' })).toHaveAttribute('href', '/combat?battle=42&view=1');
    expect(screen.getByRole('link', { name: 'Відкрити флоти' })).toHaveAttribute('href', '/fleets');
  });

  it('falls back to the plain text of the letter when the parameters are not a report', async () => {
    open(letter('not a document'));

    expect(await screen.findByText('Звіт бою')).toBeInTheDocument();
    expect(screen.queryByText('Перемога')).not.toBeInTheDocument();
  });
});

describe('the reader of the report (task 00070)', () => {
  it('reads a report and fills what an older letter does not have', () => {
    const read = readCombatReport(JSON.stringify({ battle_id: 1, result: 'draw' }));

    expect(read).toMatchObject({ battle_id: 1, result: 'draw', opponents: [], fleets: [], losses: [], damaged: [], debris: [], enemy_losses: [] });
  });

  it('refuses what is not a report', () => {
    expect(readCombatReport(null)).toBeNull();
    expect(readCombatReport('{')).toBeNull();
    expect(readCombatReport('{"result":"victory"}')).toBeNull();
  });

  it('gives the address of the view of a battle', () => {
    expect(battleViewPath(7)).toBe('/combat?battle=7&view=1');
  });
});
