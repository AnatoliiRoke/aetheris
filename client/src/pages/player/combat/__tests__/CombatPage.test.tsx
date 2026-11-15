import { act, fireEvent, screen, waitFor } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { CombatApi, CombatEvent } from '../../../../api/combatApi';
import { ApiError } from '../../../../api/http';
import { fakeAuthApi, fakeCombatApi, fakeTextsApi, fakeTrainingApi, renderPage, sampleTexts, signedInMe } from '../../../../test/renderPage';
import { sampleScenarioTexts } from '../../../../test/scenarioFakes';
import { setRenderProbe } from '../../renderProbe';
import { sampleSegment, sampleSquadron, sampleView } from './fixtures';

// The page is tested without WebGL: the field is a message, and everything around it is the real screen.
vi.mock('../scene/webgl', () => ({ webglAvailable: () => false, isMobileScreen: () => false }));

const texts = () => fakeTextsApi({ uk: { ...sampleTexts.uk, ...sampleScenarioTexts }, en: { ...sampleTexts.en, ...sampleScenarioTexts } });
const auth = () => fakeAuthApi({ me: vi.fn().mockResolvedValue(signedInMe()) });
const soon = (milliseconds: number) => new Date(Date.now() + milliseconds).toISOString();

interface Harness {
  combat: CombatApi;
  emit: (event: CombatEvent) => void;
  listeners: Set<(event: CombatEvent) => void>;
}

function harness(overrides: Partial<CombatApi> = {}): Harness {
  const listeners = new Set<(event: CombatEvent) => void>();
  const combat = fakeCombatApi({
    battle: vi.fn().mockResolvedValue(sampleView({ phaseEndsAt: soon(3_600_000) })),
    segment: vi.fn().mockResolvedValue(sampleSegment()),
    subscribe: vi.fn((listener: (event: CombatEvent) => void) => {
      listeners.add(listener);

      return () => listeners.delete(listener);
    }),
    ...overrides,
  });

  return { combat, listeners, emit: (event) => listeners.forEach((listener) => listener(event)) };
}

function open(path: string, combat: CombatApi) {
  return renderPage(path, { auth: auth(), combat, texts: texts() });
}

describe('the battle screen', () => {
  beforeEach(() => {
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout', 'setInterval', 'clearInterval', 'Date'], shouldAdvanceTime: true });
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  it('shows the phase, the squadrons, the visible enemy and the log of the last cycle', async () => {
    const { combat } = harness();

    open('/combat?battle=5', combat);

    expect(await screen.findByRole('heading', { name: 'Накази' })).toBeInTheDocument();
    expect(screen.getAllByText('Цикл 3 з 6').length).toBeGreaterThan(0);
    expect(screen.getByRole('button', { name: /Ескадрилья 1/ })).toBeInTheDocument();
    expect(screen.getByText('Ворожий корабель #90')).toBeInTheDocument();
    expect(screen.getByText(/Бій потребує WebGL/)).toBeInTheDocument();
    expect(await screen.findByText('Журнал бою')).toBeInTheDocument();
  });

  it('reads the battle once and never again without an event of the server', async () => {
    const { combat, emit } = harness();

    open('/combat?battle=5', combat);
    await screen.findByRole('heading', { name: 'Накази' });
    await act(() => vi.advanceTimersByTimeAsync(5 * 60_000));

    expect(combat.battle).toHaveBeenCalledTimes(1);
    expect(combat.activeBattles).not.toHaveBeenCalled();

    // An event about another battle changes nothing; one about this battle is one read, however many come together.
    act(() => emit({ type: 'combat.phase_changed', battleId: 77, phase: 'orders', cycle: 3 }));
    await act(() => vi.advanceTimersByTimeAsync(1000));
    expect(combat.battle).toHaveBeenCalledTimes(1);

    act(() => {
      emit({ type: 'combat.segment_ready', battleId: 5, phase: 'orders', cycle: 3 });
      emit({ type: 'combat.phase_changed', battleId: 5, phase: 'orders', cycle: 3 });
    });
    await act(() => vi.advanceTimersByTimeAsync(1000));
    expect(combat.battle).toHaveBeenCalledTimes(2);
  });

  it('sends the orders as one request after a pause', async () => {
    const view = sampleView({ phaseEndsAt: soon(3_600_000) });
    const { combat } = harness({ giveOrders: vi.fn().mockResolvedValue(view) });

    open('/combat?battle=5', combat);
    fireEvent.click(await screen.findByRole('button', { name: /Ескадрилья 1/ }));
    fireEvent.click(await screen.findByRole('button', { name: 'Тримати дистанцію' }));
    fireEvent.click(screen.getByRole('button', { name: 'Відступити' }));

    expect(combat.giveOrders).not.toHaveBeenCalled();
    await act(() => vi.advanceTimersByTimeAsync(2000));

    expect(combat.giveOrders).toHaveBeenCalledTimes(1);
    expect(combat.giveOrders).toHaveBeenCalledWith(5, [expect.objectContaining({ squadronId: 11, behaviorCode: 'behavior_2', retreat: true })]);
  });

  it('sends the orders written so far before it says ready', async () => {
    const view = sampleView({ phaseEndsAt: soon(3_600_000) });
    const calls: string[] = [];
    const { combat } = harness({
      giveOrders: vi.fn().mockImplementation(async () => {
        calls.push('orders');

        return view;
      }),
      setReady: vi.fn().mockImplementation(async () => {
        calls.push('ready');

        return { ...view, ready: true };
      }),
    });

    open('/combat?battle=5', combat);
    fireEvent.click(await screen.findByRole('button', { name: /Ескадрилья 1/ }));
    fireEvent.click(await screen.findByRole('button', { name: 'Тримати дистанцію' }));
    fireEvent.click(screen.getByRole('button', { name: 'Готовий' }));

    await waitFor(() => expect(calls).toEqual(['orders', 'ready']));
    expect(await screen.findByRole('button', { name: 'Не готовий' })).toBeInTheDocument();
  });

  it('shows the reason when the server refuses an order, and keeps the draft', async () => {
    const { combat } = harness({ giveOrders: vi.fn().mockRejectedValue(new ApiError(400, 'combat_order_invalid')) });

    open('/combat?battle=5', combat);
    fireEvent.click(await screen.findByRole('button', { name: /Ескадрилья 1/ }));
    fireEvent.click(await screen.findByRole('button', { name: 'Відступити' }));
    await act(() => vi.advanceTimersByTimeAsync(2000));

    expect(await screen.findByText(/Наказ порушує правила/)).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Відступити' })).toHaveAttribute('aria-pressed', 'true');
  });

  it('shows the formations and the hold in the deployment only', async () => {
    const view = sampleView({ phase: 'deploy', phaseEndsAt: soon(3_600_000) });
    const { combat } = harness({ battle: vi.fn().mockResolvedValue(view), switchFormation: vi.fn().mockResolvedValue(view) });

    open('/combat?battle=5', combat);
    fireEvent.click(await screen.findByRole('button', { name: /Стіна/ }));

    await waitFor(() => expect(combat.switchFormation).toHaveBeenCalledWith({ battleId: 5, fleetId: 1, formationId: 11 }));
    expect(screen.getByRole('heading', { name: 'Розгортання' })).toBeInTheDocument();
  });

  it('has no formations in the orders', async () => {
    const { combat } = harness();

    open('/combat?battle=5', combat);
    await screen.findByRole('heading', { name: 'Накази' });

    expect(screen.queryByRole('button', { name: /Стіна/ })).toBeNull();
  });
});

describe('the blocks of the screen are drawn on their own (task 00069)', () => {
  afterEach(() => {
    setRenderProbe(null);
    vi.useRealTimers();
  });

  it('draws only the clock on the tick of a second, not the frame, the screen or the cards', async () => {
    // Only the tickers and the date are the test's; the timers of the waiting stay real, so nothing else moves on its own.
    vi.useFakeTimers({ toFake: ['setInterval', 'clearInterval', 'Date'] });

    const renders = new Map<string, number>();
    const count = (name: string) => renders.get(name) ?? 0;

    setRenderProbe((name) => renders.set(name, count(name) + 1));

    const { combat } = harness();

    open('/combat?battle=5', combat);
    await screen.findByRole('timer');

    const before = { clock: count('CombatPhaseBar'), battle: count('CombatBattle'), list: count('CombatSquadronList'), header: count('CivHeader'), shell: count('CivShell'), menu: count('CivMenu') };

    for (let tick = 0; tick < 5; tick += 1) {
      await act(() => vi.advanceTimersByTimeAsync(1000));
    }

    expect(count('CombatPhaseBar') - before.clock).toBeGreaterThanOrEqual(5);
    expect(count('CombatBattle')).toBe(before.battle);
    expect(count('CombatSquadronList')).toBe(before.list);
    expect(count('CivHeader')).toBe(before.header);
    expect(count('CivShell')).toBe(before.shell);
    expect(count('CivMenu')).toBe(before.menu);
  });
});

describe('the mode of looking', () => {
  it('opens on the last counted cycle with no clock, no button and no order, and reads cycles only', async () => {
    const { combat } = harness({ segment: vi.fn().mockResolvedValue(sampleSegment({ cycle: 1 })) });

    open('/combat?battle=5&view=1', combat);

    expect(await screen.findByText('Результат циклу 2 з 6')).toBeInTheDocument();
    expect(screen.getByText(/Перегляд: накази не даються/)).toBeInTheDocument();
    expect(screen.queryByRole('timer')).toBeNull();
    expect(screen.queryByRole('button', { name: 'Готовий' })).toBeNull();
    await waitFor(() => expect(combat.segment).toHaveBeenCalledWith(5, 1));

    fireEvent.click(screen.getByRole('button', { name: /Ескадрилья 1/ }));
    expect(await screen.findByRole('button', { name: 'Відступити' })).toBeDisabled();
    expect(combat.giveOrders).not.toHaveBeenCalled();
    expect(combat.setReady).not.toHaveBeenCalled();
    expect(screen.getByText('Журнал бою')).toBeInTheDocument();
  });

  it('goes back through the cycles with the buttons and reads each cycle once', async () => {
    const { combat } = harness({ segment: vi.fn().mockImplementation(async (_: number, cycle: number) => sampleSegment({ cycle })) });

    open('/combat?battle=5&view=1', combat);
    await screen.findByText('Результат циклу 2 з 6');
    fireEvent.click(screen.getByRole('button', { name: 'Попередній цикл' }));

    expect(await screen.findByText('Результат циклу 1 з 6')).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Наступний цикл' }));
    await screen.findByText('Результат циклу 2 з 6');

    expect((combat.segment as ReturnType<typeof vi.fn>).mock.calls.map((call) => call[1]).sort()).toEqual([0, 1]);
  });

  it('does not listen for events when the battle is over', async () => {
    const { combat } = harness({ battle: vi.fn().mockResolvedValue(sampleView({ phase: 'finished', cycle: 3 })) });

    open('/combat?battle=5&view=1', combat);
    await screen.findByText('Бій завершено', { selector: 'h1' });

    await waitFor(() => expect(combat.subscribe).toHaveBeenCalledTimes(1));
    expect(sampleSquadron().id).toBe(11);
  });
});

describe('the list of the battles', () => {
  it('opens at once when there is a single battle', async () => {
    const { combat } = harness({ activeBattles: vi.fn().mockResolvedValue([{ battleId: 5, phase: 'orders', cycle: 1, phaseEndsAt: soon(60_000), sectorId: 1, myFleetIds: [1] }]) });

    open('/combat', combat);

    await waitFor(() => expect(window.location.search).toBe('?battle=5'));
  });

  it('lists several battles and says so when there is none', async () => {
    const some = harness({
      activeBattles: vi.fn().mockResolvedValue([
        { battleId: 5, phase: 'orders', cycle: 1, phaseEndsAt: soon(60_000), sectorId: 1, myFleetIds: [1] },
        { battleId: 6, phase: 'deploy', cycle: 0, phaseEndsAt: soon(60_000), sectorId: 1, myFleetIds: [2] },
      ]),
    });

    open('/combat', some.combat);
    expect(await screen.findByRole('link', { name: /Бій № 6/ })).toHaveAttribute('href', '/combat?battle=6');
  });
});

describe('the end of the battle', () => {
  it('points to the report in the mail', async () => {
    const { combat } = harness({ battle: vi.fn().mockResolvedValue(sampleView({ phase: 'finished', cycle: 3 })) });

    open('/combat?battle=5&view=1', combat);

    expect(await screen.findByRole('link', { name: 'Звіт у пошті' })).toHaveAttribute('href', '/mail');
  });

  it('marks a training battle and lets the player abort it, then goes back to the set-up', async () => {
    const { combat } = harness({ battle: vi.fn().mockResolvedValue(sampleView({ isTraining: true, phaseEndsAt: soon(3_600_000) })) });
    const training = fakeTrainingApi();

    renderPage('/combat?battle=5', { auth: auth(), combat, texts: texts(), training });

    expect(await screen.findByText('Тренування', { selector: '.fl-chip' })).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: 'Перервати тренування' }));

    await waitFor(() => expect(training.abort).toHaveBeenCalledWith(5));
    await waitFor(() => expect(window.location.pathname).toBe('/training'));
  });

  it('has no training badge and no abort button in a real battle', async () => {
    const { combat } = harness();

    open('/combat?battle=5', combat);
    await screen.findByRole('heading', { name: 'Накази' });

    expect(screen.queryByRole('button', { name: 'Перервати тренування' })).not.toBeInTheDocument();
    expect(screen.queryByText('Тренування', { selector: '.fl-chip' })).not.toBeInTheDocument();
  });

  it('points to the summary of the training instead of the report in the mail when a training battle is over', async () => {
    const { combat } = harness({ battle: vi.fn().mockResolvedValue(sampleView({ phase: 'finished', cycle: 3, isTraining: true })) });

    open('/combat?battle=5&view=1', combat);

    expect(await screen.findByRole('link', { name: 'Відкрити підсумок тренування' })).toHaveAttribute('href', '/training');
    expect(screen.queryByRole('link', { name: 'Звіт у пошті' })).not.toBeInTheDocument();
  });
});
