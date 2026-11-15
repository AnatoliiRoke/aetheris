import { act, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { fakeTextsApi, renderPanel, sampleTexts } from '../../../../test/renderPage';
import { sampleCombatReferences, sampleScenarioTexts } from '../../../../test/scenarioFakes';
import { serverOrderOf } from '../model/draft';
import { CycleBrowser } from '../panels/CycleBrowser';
import { FormationSwitcher } from '../panels/FormationSwitcher';
import { HoldPanel } from '../panels/HoldPanel';
import { LayerToggles } from '../panels/LayerToggles';
import { PhaseBar } from '../panels/PhaseBar';
import { SquadronPanel, type SquadronActions } from '../panels/SquadronPanel';
import { sampleShip, sampleSquadron, sampleView } from './fixtures';

const texts = () => fakeTextsApi({ uk: { ...sampleTexts.uk, ...sampleScenarioTexts }, en: { ...sampleTexts.en, ...sampleScenarioTexts } });
const references = sampleCombatReferences();

function actions(): SquadronActions {
  return {
    onBehavior: vi.fn(),
    onTargetRule: vi.fn(),
    onClearFocus: vi.fn(),
    onDrone: vi.fn(),
    onRetreat: vi.fn(),
    onClearRoute: vi.fn(),
    onSplit: vi.fn(),
    onMerge: vi.fn(),
  };
}

function orders(overrides: Partial<Parameters<typeof SquadronPanel>[0]> = {}, given = actions()) {
  const squadron = sampleSquadron({ id: 11, name: 'Сокіл' });
  const mate = sampleSquadron({ id: 12, name: 'Молот', ships: [sampleShip({ id: 3 })], shipIds: [3] });

  renderPanel(
    <SquadronPanel
      actions={given}
      behaviors={references.behaviors}
      busy={false}
      disabled={false}
      hasCarrier={false}
      label="Сокіл"
      labels={new Map([[11, 'Сокіл'], [12, 'Молот']])}
      mates={[mate]}
      order={serverOrderOf(squadron, 'orders')}
      phase="orders"
      squadron={squadron}
      targetRules={references.targetRules}
      {...overrides}
    />,
    { texts: texts() },
  );

  return given;
}

describe('the orders of a squadron', () => {
  it('names the behavior, the rule of the targets and the retreat', async () => {
    const user = userEvent.setup();
    const given = orders();

    await user.click(await screen.findByRole('button', { name: 'Тримати дистанцію' }));
    await user.selectOptions(screen.getByLabelText('Пріоритет цілей'), 'target_rule_2');
    await user.click(screen.getByRole('button', { name: 'Відступити' }));

    expect(given.onBehavior).toHaveBeenCalledWith('behavior_2');
    expect(given.onTargetRule).toHaveBeenCalledWith('target_rule_2');
    expect(given.onRetreat).toHaveBeenCalledWith(true);
    expect(screen.getByRole('button', { name: 'Наближатися' })).toHaveAttribute('aria-pressed', 'true');
  });

  it('gives the drones commands only to a squadron with a carrier', async () => {
    const none = orders();

    expect(await screen.findByRole('button', { name: 'Випустити' })).toBeDisabled();
    expect(none.onDrone).not.toHaveBeenCalled();
  });

  it('launches and recalls the drones of a carrier, and clears the focus and the route', async () => {
    const user = userEvent.setup();
    const squadron = sampleSquadron({ id: 11 });
    const given = orders({ hasCarrier: true, order: { ...serverOrderOf(squadron, 'orders'), focusShipId: 90, route: [{ x: 1, y: 2 }] } });

    await user.click(await screen.findByRole('button', { name: 'Випустити' }));
    await user.click(screen.getByRole('button', { name: 'Відкликати' }));
    await user.click(screen.getByRole('button', { name: 'Зняти' }));
    await user.click(screen.getByRole('button', { name: 'Скинути маршрут' }));

    expect(given.onDrone).toHaveBeenNthCalledWith(1, 'launch');
    expect(given.onDrone).toHaveBeenNthCalledWith(2, 'recall');
    expect(given.onClearFocus).toHaveBeenCalled();
    expect(given.onClearRoute).toHaveBeenCalled();
    expect(screen.getByText('Ворожий корабель #90')).toBeInTheDocument();
  });

  it('splits a squadron by the ships picked and joins it to another', async () => {
    const user = userEvent.setup();
    const given = orders();

    await user.click(await screen.findByRole('button', { name: 'Розділити' }));
    await user.click(screen.getByRole('checkbox', { name: 'Корабель #2' }));
    await user.click(screen.getAllByRole('button', { name: 'Розділити' })[1]);
    await user.selectOptions(screen.getByLabelText('Об’єднати з'), '12');

    expect(given.onSplit).toHaveBeenCalledWith([2]);
    expect(given.onMerge).toHaveBeenCalledWith(12);
  });

  it('gives no order while the player may not', async () => {
    orders({ disabled: true });

    expect(await screen.findByRole('button', { name: 'Тримати дистанцію' })).toBeDisabled();
    expect(screen.getByLabelText('Пріоритет цілей')).toBeDisabled();
  });
});

describe('the bar of the phase', () => {
  beforeEach(() => {
    vi.useFakeTimers({ toFake: ['setInterval', 'clearInterval', 'setTimeout', 'clearTimeout', 'Date'] });
    vi.setSystemTime(new Date('2026-11-15T12:05:48Z'));
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  it('counts down on the clock of the page and asks for a read once after the end', async () => {
    const onExpired = vi.fn();

    renderPanel(<PhaseBar busy={false} looking={false} onExpired={onExpired} onReady={vi.fn()} view={sampleView()} />);

    expect(screen.getByRole('timer')).toHaveTextContent('04:12');
    await act(() => vi.advanceTimersByTimeAsync(1000));
    expect(screen.getByRole('timer')).toHaveTextContent('04:11');
    expect(onExpired).not.toHaveBeenCalled();

    await act(() => vi.advanceTimersByTimeAsync(260_000));
    expect(screen.getByRole('timer')).toHaveTextContent('00:00');
    expect(onExpired).toHaveBeenCalledTimes(1);
  });

  it('says ready, and offers to take it back once said', async () => {
    const onReady = vi.fn();

    renderPanel(<PhaseBar busy={false} looking={false} onExpired={vi.fn()} onReady={onReady} view={sampleView()} />);
    await act(async () => screen.getByRole('button', { name: 'Готовий' }).click());

    expect(onReady).toHaveBeenCalledWith(true);
  });

  it('shows «not ready» when the side has said it is ready', async () => {
    const onReady = vi.fn();

    renderPanel(<PhaseBar busy={false} looking={false} onExpired={vi.fn()} onReady={onReady} view={sampleView({ ready: true })} />);
    await act(async () => screen.getByRole('button', { name: 'Не готовий' }).click());

    expect(onReady).toHaveBeenCalledWith(false);
  });

  it('has no clock and no button while the battle is only looked at, or over', () => {
    renderPanel(<PhaseBar busy={false} looking onExpired={vi.fn()} onReady={vi.fn()} view={sampleView()} />);

    expect(screen.queryByRole('timer')).toBeNull();
    expect(screen.queryByRole('button')).toBeNull();
  });
});

describe('the formations in the deployment', () => {
  it('puts a formation on a fleet, saves the squadrons into it and marks the default one', async () => {
    const user = userEvent.setup();
    const onSwitch = vi.fn();
    const onSave = vi.fn();

    renderPanel(
      <FormationSwitcher
        busy={false}
        disabled={false}
        fleetNames={new Map([[1, 'Аврора-1']])}
        formations={sampleView().formations}
        onSave={onSave}
        onSwitch={onSwitch}
        selected={new Map()}
      />,
    );

    expect(screen.getByText('Аврора-1')).toBeInTheDocument();
    expect(screen.getByText('типова')).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: /Стіна/ }));
    await user.click(screen.getByRole('button', { name: 'Зберегти як порядок флоту' }));

    expect(onSwitch).toHaveBeenCalledWith(1, 11);
    expect(onSave).toHaveBeenCalledWith(1, 10);
  });
});

describe('the hold in the deployment', () => {
  const ships = [sampleShip({ id: 1, ammo: { '7': 40 } }), sampleShip({ id: 2, ammo: { '7': 20 } })];
  const squadrons = [sampleSquadron({ ships })];

  function hold(onApply = vi.fn(), onAuto = vi.fn()) {
    renderPanel(
      <HoldPanel
        busy={false}
        disabled={false}
        fleetId={1}
        fleetName="Аврора-1"
        onApply={onApply}
        onAuto={onAuto}
        partKinds={new Map([[7, 'ammo' as const]])}
        partNames={new Map([[7, 'Торпеди']])}
        refusal={null}
        shipNames={new Map([[1, 'Барракуда'], [2, 'Піранья']])}
        squadrons={squadrons}
      />,
    );
  }

  it('shows what is given out against what the fleet carries, and sends the shares', async () => {
    const user = userEvent.setup();
    const onApply = vi.fn();

    hold(onApply);
    expect(screen.getByText('60 / 60')).toBeInTheDocument();

    const first = screen.getByLabelText('Барракуда: Торпеди');

    await user.clear(first);
    await user.type(first, '30');
    await user.clear(screen.getByLabelText('Піранья: Торпеди'));
    await user.type(screen.getByLabelText('Піранья: Торпеди'), '30');
    await user.click(screen.getByRole('button', { name: 'Розподілити' }));

    expect(onApply).toHaveBeenCalledWith(1, [
      { shipId: 1, ammo: [{ partTypeId: 7, quantity: 30 }], drones: [] },
      { shipId: 2, ammo: [{ partTypeId: 7, quantity: 30 }], drones: [] },
    ]);
  });

  it('refuses to give out more than the fleet carries and asks the server for the planned division on «Automatic»', async () => {
    const user = userEvent.setup();
    const onApply = vi.fn();
    const onAuto = vi.fn();

    hold(onApply, onAuto);

    const first = screen.getByLabelText('Барракуда: Торпеди');

    await user.clear(first);
    await user.type(first, '99');

    expect(screen.getByRole('alert')).toHaveTextContent('Роздано більше');
    expect(within(screen.getByRole('table')).getByText('119 / 60')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Розподілити' })).toBeDisabled();

    await user.click(screen.getByRole('button', { name: 'Автоматично' }));
    expect(onAuto).toHaveBeenCalledWith(1);
    expect(onApply).not.toHaveBeenCalled();
  });
});

describe('the cycles and the layers', () => {
  it('goes back and forth through the cycles that are counted', async () => {
    const user = userEvent.setup();
    const onShow = vi.fn();

    renderPanel(<CycleBrowser current={3} max={6} onShow={onShow} shown={2} />);

    expect(screen.getByText('Результат циклу 3 з 6')).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Попередній цикл' }));
    await user.click(screen.getByRole('button', { name: 'Наступний цикл' }));

    expect(onShow).toHaveBeenNthCalledWith(1, 1);
    expect(onShow).toHaveBeenNthCalledWith(2, 3);
  });

  it('switches a layer', async () => {
    const user = userEvent.setup();
    const onToggle = vi.fn();

    renderPanel(<LayerToggles layers={{ routes: true, myTracks: true, enemyTracks: false, ranges: true, fog: true, lastKnown: true }} onToggle={onToggle} />);
    await user.click(screen.getByRole('checkbox', { name: 'Рух ворога' }));

    expect(onToggle).toHaveBeenCalledWith('enemyTracks', true);
  });
});
