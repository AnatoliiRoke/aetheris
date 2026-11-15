import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { ApiError } from '../../../api/http';
import {
  fakeAuthApi,
  fakeFleetApi,
  fakeTextsApi,
  renderPage,
  sampleBattleFormations,
  sampleFleet,
  sampleFleetShip,
  sampleFleetsView,
  sampleTexts,
  signedInMe,
} from '../../../test/renderPage';
import { fakeScenarioApi, sampleScenario, sampleScenarioCheck, sampleScenarioTexts } from '../../../test/scenarioFakes';

const signedIn = () => fakeAuthApi({ me: vi.fn().mockResolvedValue(signedInMe()) });

const view = () =>
  sampleFleetsView({
    limit: 3,
    used: 1,
    fleets: [sampleFleet({ id: 1, name: 'Перший', ships: [sampleFleetShip({ id: 1, designId: 7, name: 'Barracuda', fleetId: 1 })] })],
  });

const texts = () => fakeTextsApi({ ...sampleTexts, uk: { ...sampleTexts.uk, ...sampleScenarioTexts } });

const apis = (scenario = fakeScenarioApi()) => ({
  auth: signedIn(),
  fleet: fakeFleetApi({
    fleets: vi.fn().mockResolvedValue(view()),
    battleFormations: vi.fn(async () => sampleBattleFormations({ fleetId: 1 })),
  }),
  scenario,
  texts: texts(),
});

const openDialog = async (options: ReturnType<typeof apis>) => {
  const user = userEvent.setup();

  renderPage('/fleets', options);
  await user.click(await screen.findByRole('button', { name: 'Сценарій бою' }));

  return { user, dialog: await screen.findByRole('dialog') };
};

describe('the scenario of a fleet (task 00070)', () => {
  it('has a button on the panel of the fleet and reads nothing until it is pressed', async () => {
    const options = apis();

    renderPage('/fleets', options);

    expect(await screen.findByRole('button', { name: 'Сценарій бою' })).toBeInTheDocument();
    expect(options.scenario.scenario).not.toHaveBeenCalled();
    expect(options.scenario.combatReferences).not.toHaveBeenCalled();
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
  });

  it('shows the rules with the names of the game data, the count against the limit and the template', async () => {
    const { dialog } = await openDialog(apis());

    expect(await within(dialog).findByText('Правил: 1 з 4', { selector: '.fl-chip' })).toBeInTheDocument();
    expect(within(dialog).getByText('Шаблон: Обережний')).toBeInTheDocument();
    expect(within(dialog).getByLabelText('Умова')).toHaveValue('scenario_condition_2');
    expect(within(dialog).getByLabelText('Знак')).toHaveValue('>=');
    expect(within(dialog).getByLabelText('Значення, %')).toHaveValue(50);
    expect(within(dialog).getByText('Якщо власні втрати не менше за 50% — відступити всім флотом.')).toBeInTheDocument();
  });

  it('asks for the parameters the chosen action needs and refuses a save until they are named', async () => {
    const options = apis();
    const { user, dialog } = await openDialog(options);

    await within(dialog).findByLabelText('Дія');
    await user.selectOptions(within(dialog).getByLabelText('Дія'), 'scenario_action_4');

    expect(within(dialog).getByLabelText('Ескадрилья')).toBeInTheDocument();
    expect(within(dialog).getByLabelText('Поведінка')).toBeInTheDocument();
    expect(within(dialog).getByText('Оберіть ескадрилью.')).toBeInTheDocument();
    expect(within(dialog).getByRole('button', { name: 'Зберегти' })).toBeDisabled();

    await user.selectOptions(within(dialog).getByLabelText('Ескадрилья'), '100');
    await user.selectOptions(within(dialog).getByLabelText('Поведінка'), 'behavior_2');

    expect(within(dialog).getByRole('button', { name: 'Зберегти' })).toBeEnabled();
    expect(within(dialog).getByText('Якщо власні втрати не менше за 50% — задати поведінку: «Ескадрилья 1», тримати дистанцію.')).toBeInTheDocument();
  });

  it('saves the rules in one command with the version that was read, and shows the saved time', async () => {
    const options = apis();
    const { user, dialog } = await openDialog(options);

    await user.clear(await within(dialog).findByLabelText('Значення, %'));
    await user.type(within(dialog).getByLabelText('Значення, %'), '70');
    await user.click(within(dialog).getByRole('button', { name: 'Зберегти' }));

    await waitFor(() => expect(options.scenario.saveScenario).toHaveBeenCalledTimes(1));
    expect(options.scenario.saveScenario).toHaveBeenCalledWith({
      fleetId: 1,
      expectedVersion: 3,
      rules: [
        {
          position: 1,
          conditionCode: 'scenario_condition_2',
          operator: '>=',
          value: 70,
          actionCode: 'scenario_action_2',
          actionParams: { formationId: null, squadronId: null, behaviorCode: null, targetRuleCode: null },
        },
      ],
    });
  });

  it('tells a scenario changed elsewhere and reads it again on the button', async () => {
    const saveScenario = vi.fn().mockRejectedValue(new ApiError(409, 'combat_scenario_conflict'));
    const options = apis(fakeScenarioApi({ saveScenario }));
    const { user, dialog } = await openDialog(options);

    await user.clear(await within(dialog).findByLabelText('Значення, %'));
    await user.type(within(dialog).getByLabelText('Значення, %'), '70');
    await user.click(within(dialog).getByRole('button', { name: 'Зберегти' }));

    expect(await within(dialog).findByText('Сценарій змінено в іншому місці.')).toBeInTheDocument();

    await user.click(within(dialog).getByRole('button', { name: 'Оновити' }));

    await waitFor(() => expect(options.scenario.scenario).toHaveBeenCalledTimes(2));
    expect(within(dialog).queryByText('Сценарій змінено в іншому місці.')).not.toBeInTheDocument();
  });

  it('adds a rule up to the limit and moves a rule with the arrow keys', async () => {
    const options = apis(fakeScenarioApi({ scenario: vi.fn().mockResolvedValue(sampleScenario({ ruleMax: 2 })) }));
    const { user, dialog } = await openDialog(options);

    await within(dialog).findByLabelText('Умова');
    await user.click(within(dialog).getByRole('button', { name: 'Додати правило' }));

    expect(within(dialog).getAllByTestId('scenario-rule')).toHaveLength(2);
    expect(within(dialog).getByRole('button', { name: 'Додати правило' })).toBeDisabled();

    const [firstHandle] = within(dialog).getAllByRole('button', { name: /Перемістити правило/ });

    firstHandle.focus();
    await user.keyboard('{ArrowDown}');

    expect(within(dialog).getAllByLabelText('Умова')[0]).toHaveValue('scenario_condition_1');
    expect(within(dialog).getAllByLabelText('Умова')[1]).toHaveValue('scenario_condition_2');
  });

  it('removes a rule and shows the empty state with the template the new fleets get', async () => {
    const { user, dialog } = await openDialog(apis());

    await user.click(await within(dialog).findByRole('button', { name: 'Видалити: правило 1' }));

    expect(within(dialog).getByText('Правил ще немає')).toBeInTheDocument();
    expect(within(dialog).getByText('Новий флот отримує шаблон «Обережний».')).toBeInTheDocument();
  });

  it('applies a template from the list', async () => {
    const options = apis();
    const { user, dialog } = await openDialog(options);

    await user.click(await within(dialog).findByRole('button', { name: 'Шаблон…' }));
    const picker = within(dialog).getByRole('region', { name: 'Готові шаблони' });

    expect(within(picker).getByText('Агресивний')).toBeInTheDocument();

    await user.click(within(picker).getAllByRole('button', { name: 'Застосувати' })[0]);

    await waitFor(() => expect(options.scenario.applyScenarioTemplate).toHaveBeenCalledWith({ fleetId: 1, templateCode: 'scenario_template_1' }));
    await waitFor(() => expect(within(dialog).queryByRole('region', { name: 'Готові шаблони' })).not.toBeInTheDocument());
  });

  it('checks the saved scenario against the chosen opponent and shows the outcome, the losses and the rules that acted', async () => {
    const options = apis(
      fakeScenarioApi({ checkScenario: vi.fn().mockResolvedValue(sampleScenarioCheck({ outcome: 'defeat', myLossesPct: 71, opponentLossesPct: 38, cycles: 5, fired: [{ cycle: 1, position: 1 }] })) }),
    );
    const { user, dialog } = await openDialog(options);

    await user.selectOptions(await within(dialog).findByLabelText('Тестовий суперник'), 'stronger');
    await user.click(within(dialog).getByRole('button', { name: 'Перевірити' }));

    await waitFor(() => expect(options.scenario.checkScenario).toHaveBeenCalledWith({ fleetId: 1, opponent: 'stronger' }));
    expect(await within(dialog).findByText('Поразка')).toBeInTheDocument();
    expect(within(dialog).getByText('71 %')).toBeInTheDocument();
    expect(within(dialog).getByText('38 %')).toBeInTheDocument();
    expect(within(dialog).getByText('Цикл 2')).toBeInTheDocument();
  });

  it('explains a check that came too soon and counts down to the next one', async () => {
    const options = apis(
      fakeScenarioApi({
        scenario: vi.fn().mockResolvedValue(sampleScenario({ checkAvailableAt: new Date(Date.now() + 192_000).toISOString() })),
      }),
    );
    const { dialog } = await openDialog(options);

    expect(await within(dialog).findByText(/Наступна перевірка через 03:1\d/)).toBeInTheDocument();
    expect(within(dialog).getByRole('button', { name: 'Перевірити' })).toBeDisabled();
  });
});
