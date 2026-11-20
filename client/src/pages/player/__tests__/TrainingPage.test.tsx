import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { ApiError } from '../../../api/http';
import { fakeAuthApi, fakeScenarioApi, fakeTextsApi, fakeTrainingApi, renderPage, sampleTexts, signedInMe } from '../../../test/renderPage';
import { sampleCombatReferences, sampleScenarioTexts } from '../../../test/scenarioFakes';
import { sampleTrainingOverview, sampleTrainingSession, sampleTrainingTexts } from '../../../test/trainingFakes';

const auth = () => fakeAuthApi({ me: vi.fn().mockResolvedValue(signedInMe()) });
const texts = () => fakeTextsApi({ uk: { ...sampleTexts.uk, ...sampleScenarioTexts, ...sampleTrainingTexts }, en: { ...sampleTexts.en, ...sampleScenarioTexts, ...sampleTrainingTexts } });

const open = (training = fakeTrainingApi(), scenario = fakeScenarioApi()) => {
  renderPage('/training', { auth: auth(), training, scenario, texts: texts() });

  return { training, scenario };
};

describe('the training battle screen (task 00074)', () => {
  it('is in the menu after the fleets and opens the screen', async () => {
    renderPage('/planet', { auth: auth(), texts: texts() });

    expect(await screen.findByRole('link', { name: 'Тренування' })).toHaveAttribute('href', '/training');
  });

  it('stays inside the frame of the game: going to it from the fleets does not draw the menu again', async () => {
    const user = userEvent.setup();
    const { container } = renderPage('/fleets', { auth: auth(), texts: texts() });
    const menu = await waitFor(() => {
      const found = container.querySelector<HTMLElement>('.civ-side');

      expect(found).not.toBeNull();

      return found!;
    });

    await user.click(within(menu).getByRole('link', { name: 'Тренування' }));
    await screen.findByLabelText('Сокіл');

    expect(container.querySelector('.civ-side')).toBe(menu);
  });

  it('lists the designs of the player with the class and the room of the hold, and reads the server once', async () => {
    const { training, scenario } = open();

    expect(await screen.findByLabelText('Сокіл')).toHaveValue(0);
    expect(screen.getByLabelText('Щит')).toBeInTheDocument();
    expect(screen.getAllByText('Фрегат').length).toBeGreaterThan(0);
    expect(screen.getAllByText('Трюм 40 т').length).toBeGreaterThan(0);
    expect(screen.getAllByText('Кораблів: 0 з 6').length).toBeGreaterThan(0);
    expect(screen.getByText('Тренування: ваші флоти, склад і пошта лишаються як були')).toBeInTheDocument();

    // Nothing is read again until the player asks for it.
    expect(training.overview).toHaveBeenCalledTimes(1);
    expect(scenario.combatReferences).toHaveBeenCalledTimes(1);
  });

  it('counts the ships against the limit and says what keeps the battle from starting', async () => {
    const user = userEvent.setup();

    open();

    const start = await screen.findByRole('button', { name: 'Почати бій' });

    expect(start).toBeDisabled();
    expect(screen.getByText('Оберіть хоча б один свій корабель.')).toBeInTheDocument();

    const own = screen.getAllByRole('list', { name: 'Кораблі' })[0];

    await user.clear(within(own).getByLabelText('Сокіл'));
    await user.type(within(own).getByLabelText('Сокіл'), '7');

    expect(screen.getByText('Забагато ваших кораблів: найбільше 6.')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Почати бій' })).toBeDisabled();

    await user.clear(within(own).getByLabelText('Сокіл'));
    await user.click(within(own).getByRole('button', { name: 'Більше: Сокіл' }));
    await user.click(within(own).getByRole('button', { name: 'Більше: Сокіл' }));

    expect(screen.getByText('Кораблів: 2 з 6')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Почати бій' })).toBeEnabled();
  });

  it('starts a battle against a mirror enemy with the setup the player made and opens the battle', async () => {
    const user = userEvent.setup();
    const { training } = open();
    const own = (await screen.findAllByRole('list', { name: 'Кораблі' }))[0];

    await user.click(within(own).getByRole('button', { name: 'Більше: Сокіл' }));
    await user.click(within(own).getByRole('button', { name: 'Більше: Сокіл' }));
    await user.click(within(own).getByRole('button', { name: 'Більше: Щит' }));
    await user.type(screen.getByLabelText('Залізний снаряд'), '40');
    await user.click(screen.getByRole('button', { name: 'Почати бій' }));

    await waitFor(() => expect(training.start).toHaveBeenCalledTimes(1));

    const setup = vi.mocked(training.start).mock.calls[0][0];

    expect(setup.player.ships).toEqual([{ designId: 7, count: 2 }, { designId: 8, count: 1 }]);
    expect(setup.player.hold).toEqual([{ kind: 'ammo', partTypeId: 10, quantity: 40 }]);
    expect(setup.player.squadrons).toBeNull();
    expect(setup.enemy.mirror).toBe(true);
    expect(setup.enemy.ships).toBeNull();
    expect(Number.isInteger(setup.enemy.seed)).toBe(true);
    await waitFor(() => expect(window.location.pathname + window.location.search).toBe('/combat?battle=55'));
  });

  it('lets the player choose the ships of the enemy and keeps the seed until he asks for a new one', async () => {
    const user = userEvent.setup();
    const { training } = open();

    await user.click(await screen.findByRole('button', { name: 'Обрати кораблі' }));

    const lists = screen.getAllByRole('list', { name: 'Кораблі' });

    await user.click(within(lists[0]).getByRole('button', { name: 'Більше: Сокіл' }));
    await user.click(within(lists[1]).getByRole('button', { name: 'Більше: Щит' }));
    await user.click(within(lists[1]).getByRole('button', { name: 'Більше: Щит' }));

    const seed = screen.getByText(/^Зерно \d+$/).textContent;

    await user.click(screen.getByRole('button', { name: 'Нове зерно' }));

    expect(screen.getByText(/^Зерно \d+$/).textContent).not.toBe(seed);

    await user.click(screen.getByRole('button', { name: 'Почати бій' }));
    await waitFor(() => expect(training.start).toHaveBeenCalledTimes(1));

    expect(vi.mocked(training.start).mock.calls[0][0].enemy).toMatchObject({ ships: [{ designId: 8, count: 2 }], mirror: false });
  });

  it('shows a refusal of the server in words and keeps the form', async () => {
    const user = userEvent.setup();
    const training = fakeTrainingApi({ start: vi.fn().mockRejectedValue(new ApiError(400, 'combat_training_hold_invalid')) });

    open(training);

    const own = (await screen.findAllByRole('list', { name: 'Кораблі' }))[0];

    await user.click(within(own).getByRole('button', { name: 'Більше: Сокіл' }));
    await user.click(screen.getByRole('button', { name: 'Почати бій' }));

    expect(await screen.findByText(/Запас трюму не підходить/)).toBeInTheDocument();
    expect(screen.getByText('Кораблів: 1 з 6')).toBeInTheDocument();
    expect(window.location.pathname).toBe('/training');
  });

  it('offers the rounds of the chosen weapons only, and warns when the drones are too heavy for the holds', async () => {
    const user = userEvent.setup();

    open();

    const own = (await screen.findAllByRole('list', { name: 'Кораблі' }))[0];

    // Before any ship is chosen the weapons take no round.
    expect(screen.queryByLabelText('Залізний снаряд')).not.toBeInTheDocument();

    await user.click(within(own).getByRole('button', { name: 'Більше: Сокіл' }));

    expect(screen.getByLabelText('Залізний снаряд')).toBeInTheDocument();
    expect(screen.queryByLabelText('Другий снаряд')).not.toBeInTheDocument();

    await user.type(screen.getByLabelText('Ударний дрон'), '30');

    expect(screen.getByText('60 т з 40 т')).toBeInTheDocument();
    expect(screen.getByText('Дрони важчі, ніж вміщають трюми.')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Почати бій' })).toBeDisabled();
  });

  it('shows the weapons of the chosen ships with the rounds that fit them and shares the rounds by the magazines on a button', async () => {
    const user = userEvent.setup();

    open();

    const own = (await screen.findAllByRole('list', { name: 'Кораблі' }))[0];

    expect(screen.queryByRole('button', { name: 'Розподілити снаряди за магазинами' })).not.toBeInTheDocument();

    await user.click(within(own).getByRole('button', { name: 'Більше: Сокіл' }));
    await user.click(within(own).getByRole('button', { name: 'Більше: Сокіл' }));

    // Two ships with two guns of a magazine of ten make forty rounds of the one round that fits.
    const line = screen.getByText('Гармата').closest('li');

    expect(line).toHaveTextContent('×4');
    expect(line).toHaveTextContent('підходять: Залізний снаряд');

    await user.click(screen.getByRole('button', { name: 'Розподілити снаряди за магазинами' }));

    expect(screen.getByLabelText('Залізний снаряд')).toHaveValue(40);
  });

  it('splits the ships into squadrons, each ship in exactly one, and sends them', async () => {
    const user = userEvent.setup();
    const { training } = open(fakeTrainingApi(), fakeScenarioApi({ combatReferences: vi.fn().mockResolvedValue(sampleCombatReferences()) }));
    const own = (await screen.findAllByRole('list', { name: 'Кораблі' }))[0];

    await user.click(within(own).getByRole('button', { name: 'Більше: Сокіл' }));
    await user.click(within(own).getByRole('button', { name: 'Більше: Сокіл' }));
    await user.click(within(own).getByRole('button', { name: 'Більше: Сокіл' }));
    await waitFor(() => expect(screen.getByRole('button', { name: 'Розбити на ескадрильї' })).toBeEnabled());
    await user.click(screen.getByRole('button', { name: 'Розбити на ескадрильї' }));
    await user.click(screen.getByRole('button', { name: 'Додати ескадрилью' }));

    expect(screen.getAllByRole('group', { name: /Ескадрилья \d/ })).toHaveLength(2);

    await user.clear(screen.getByLabelText('Сокіл', { selector: '#tr-squadron-2-7' }));
    await user.type(screen.getByLabelText('Сокіл', { selector: '#tr-squadron-2-7' }), '2');

    expect(screen.getByLabelText('Сокіл', { selector: '#tr-squadron-1-7' })).toHaveValue(1);

    await user.click(screen.getByRole('button', { name: 'Почати бій' }));
    await waitFor(() => expect(training.start).toHaveBeenCalledTimes(1));

    expect(vi.mocked(training.start).mock.calls[0][0].player.squadrons?.map((squadron) => squadron.ships)).toEqual([[{ designId: 7, count: 1 }], [{ designId: 7, count: 2 }]]);
  });

  it('shares the rounds of the common hold between the squadrons before the battle, refuses a stock shared out twice and sends the shares', async () => {
    const user = userEvent.setup();
    const { training } = open(fakeTrainingApi(), fakeScenarioApi({ combatReferences: vi.fn().mockResolvedValue(sampleCombatReferences()) }));
    const own = (await screen.findAllByRole('list', { name: 'Кораблі' }))[0];

    await user.click(within(own).getByRole('button', { name: 'Більше: Сокіл' }));
    await user.click(within(own).getByRole('button', { name: 'Більше: Сокіл' }));
    await user.click(within(own).getByRole('button', { name: 'Більше: Сокіл' }));
    await user.type(screen.getByLabelText('Залізний снаряд', { selector: '#tr-ammo-10' }), '90');
    await waitFor(() => expect(screen.getByRole('button', { name: 'Розбити на ескадрильї' })).toBeEnabled());
    await user.click(screen.getByRole('button', { name: 'Розбити на ескадрильї' }));
    await user.click(screen.getByRole('button', { name: 'Додати ескадрилью' }));
    await user.clear(screen.getByLabelText('Сокіл', { selector: '#tr-squadron-2-7' }));
    await user.type(screen.getByLabelText('Сокіл', { selector: '#tr-squadron-2-7' }), '2');

    // The squadron of two ships has two thirds of the guns, so it takes two thirds of the rounds.
    await user.click(screen.getByRole('button', { name: 'Розподілити між ескадрильями за зброєю' }));

    expect(screen.getByLabelText('Залізний снаряд', { selector: '#tr-share-1-ammo-10' })).toHaveValue(33);
    expect(screen.getByLabelText('Залізний снаряд', { selector: '#tr-share-2-ammo-10' })).toHaveValue(66);

    await user.clear(screen.getByLabelText('Залізний снаряд', { selector: '#tr-share-1-ammo-10' }));
    await user.type(screen.getByLabelText('Залізний снаряд', { selector: '#tr-share-1-ammo-10' }), '60');

    expect(screen.getByText('Частки одного запасу в усіх ескадрильях разом більші за 100%.')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Почати бій' })).toBeDisabled();

    await user.clear(screen.getByLabelText('Залізний снаряд', { selector: '#tr-share-1-ammo-10' }));
    await user.type(screen.getByLabelText('Залізний снаряд', { selector: '#tr-share-1-ammo-10' }), '30');
    await user.click(screen.getByRole('button', { name: 'Почати бій' }));
    await waitFor(() => expect(training.start).toHaveBeenCalledTimes(1));

    expect(vi.mocked(training.start).mock.calls[0][0].player.squadrons?.map((squadron) => squadron.holdShares)).toEqual([
      [{ kind: 'ammo', partTypeId: 10, share: 0.3 }],
      [{ kind: 'ammo', partTypeId: 10, share: 0.66 }],
    ]);
  });

  it('opens on the summary of a finished battle with both tables and the buttons that follow', async () => {
    const user = userEvent.setup();
    const training = fakeTrainingApi({ overview: vi.fn().mockResolvedValue(sampleTrainingOverview({ session: sampleTrainingSession() })) });

    open(training);

    expect(await screen.findByText('Перемога')).toBeInTheDocument();
    expect(screen.getByText('Циклів: 4 з 6')).toBeInTheDocument();
    expect(screen.getByRole('region', { name: 'Ваші кораблі' })).toBeInTheDocument();
    expect(screen.getByRole('region', { name: 'Кораблі ворога' })).toBeInTheDocument();
    expect(screen.getByText('Це був тренувальний бій: у грі нічого не змінилось.')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Переглянути бій' })).toHaveAttribute('href', '/combat?battle=55&view=1');
    expect(screen.getByRole('link', { name: 'Відкрити верф' })).toHaveAttribute('href', '/shipyard');

    await user.click(screen.getByRole('button', { name: 'Повторити з тим самим ворогом' }));

    await waitFor(() => expect(training.repeat).toHaveBeenCalledWith(55));
    await waitFor(() => expect(window.location.pathname + window.location.search).toBe('/combat?battle=56'));
  });

  it('goes from the summary to a new set-up that starts from the last battle', async () => {
    const user = userEvent.setup();

    open(fakeTrainingApi({ overview: vi.fn().mockResolvedValue(sampleTrainingOverview({ session: sampleTrainingSession() })) }));

    await user.click(await screen.findByRole('button', { name: 'Нові налаштування' }));

    expect(screen.getByLabelText('Сокіл')).toHaveValue(2);
    expect(screen.getByText('Зерно 482910')).toBeInTheDocument();
    expect(screen.getByRole('heading', { name: 'Останнє тренування: Перемога · Циклів: 4 з 6' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Повторити останній бій' })).toBeEnabled();
  });

  it('continues or aborts a battle that is still going, and reads the session again after the abort', async () => {
    const user = userEvent.setup();
    const active = sampleTrainingOverview({ session: sampleTrainingSession({ state: 'active', summary: null }) });
    const training = fakeTrainingApi({ overview: vi.fn().mockResolvedValueOnce(active).mockResolvedValue(sampleTrainingOverview()) });

    open(training);

    expect(await screen.findByText('Тренувальний бій триває')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Продовжити' })).toHaveAttribute('href', '/combat?battle=55');
    expect(screen.getByRole('button', { name: 'Почати бій' })).toBeDisabled();

    await user.click(screen.getByRole('button', { name: 'Перервати' }));

    await waitFor(() => expect(training.abort).toHaveBeenCalledWith(55));
    await waitFor(() => expect(training.overview).toHaveBeenCalledTimes(2));
    await waitFor(() => expect(screen.queryByText('Тренувальний бій триває')).not.toBeInTheDocument());
  });

  it('says there is nothing to train with when the player has no design and leads to the shipyard', async () => {
    open(fakeTrainingApi({ overview: vi.fn().mockResolvedValue(sampleTrainingOverview({ designs: [] })) }));

    expect(await screen.findByText('У вас ще немає проєктів кораблів')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Відкрити верф' })).toHaveAttribute('href', '/shipyard');
    expect(screen.queryByRole('button', { name: 'Почати бій' })).not.toBeInTheDocument();
  });

  it('says so when the training cannot be read', async () => {
    open(fakeTrainingApi({ overview: vi.fn().mockRejectedValue(new Error('down')) }));

    expect(await screen.findByText('Не вдалося завантажити тренування.')).toBeInTheDocument();
  });
});
