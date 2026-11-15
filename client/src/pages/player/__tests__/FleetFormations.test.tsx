import { screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { ApiError } from '../../../api/http';
import {
  fakeAuthApi,
  fakeFleetApi,
  renderPage,
  sampleBattleFormations,
  sampleFleet,
  sampleFleetShip,
  sampleFleetsView,
  signedInMe,
} from '../../../test/renderPage';

/**
 * A signed-in player with a civilization and a confirmed address.
 */
const signedIn = () => fakeAuthApi({ me: vi.fn().mockResolvedValue(signedInMe()) });

/**
 * One fleet of two ships on the home body, and a second fleet to copy a formation from.
 */
const view = () =>
  sampleFleetsView({
    limit: 3,
    used: 2,
    fleets: [
      sampleFleet({
        id: 1,
        name: 'Перший',
        ships: [sampleFleetShip({ id: 1, designId: 7, name: 'Barracuda', fleetId: 1 }), sampleFleetShip({ id: 2, designId: 7, name: 'Piranha', fleetId: 1 })],
      }),
      sampleFleet({ id: 2, name: 'Другий', ships: [sampleFleetShip({ id: 3, designId: 7, name: 'Shark', fleetId: 2 })] }),
    ],
  });

/**
 * The formations of the first fleet: the default formation holds both ships in one squadron.
 */
const formations = () =>
  sampleBattleFormations({
    fleetId: 1,
    formations: [
      {
        id: 10,
        name: 'Основна',
        isDefault: true,
        version: 4,
        squadrons: [
          {
            id: 100,
            name: 'Ескадрилья 1',
            behaviorCode: 'behavior_1',
            targetRuleCode: 'target_rule_1',
            deployX: 0.5,
            deployY: 0.5,
            shipIds: [1, 2],
            holdShares: [],
          },
        ],
      },
      { id: 11, name: 'Оборона', isDefault: false, version: 1, squadrons: [] },
    ],
  });

const apis = (overrides: Parameters<typeof fakeFleetApi>[0] = {}) => ({
  auth: signedIn(),
  fleet: fakeFleetApi({
    fleets: vi.fn().mockResolvedValue(view()),
    battleFormations: vi.fn(async () => formations()),
    ...overrides,
  }),
});

describe('the battle formations of a fleet (task 00071)', () => {
  it('has a button on the panel of the fleet and reads nothing until it is pressed', async () => {
    const options = apis();

    renderPage('/fleets', options);

    expect(await screen.findByRole('button', { name: 'Формації' })).toBeInTheDocument();
    expect(options.fleet.battleFormations).not.toHaveBeenCalled();
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
  });

  it('shows the formations as tabs with the default one marked, and the squadron with its ships', async () => {
    const user = userEvent.setup();
    const options = apis();

    renderPage('/fleets', options);

    await user.click(await screen.findByRole('button', { name: 'Формації' }));

    const dialog = await screen.findByRole('dialog', { name: 'Формації флоту' });

    expect(await within(dialog).findByText('Формацій: 2 з 3')).toBeInTheDocument();
    expect(options.fleet.battleFormations).toHaveBeenCalledWith(1);

    const tabs = within(dialog).getAllByRole('tab');

    expect(tabs.map((tab) => tab.textContent)).toEqual(['Основна · типова', 'Оборона']);
    expect(within(dialog).getByLabelText('Назва ескадрильї')).toHaveValue('Ескадрилья 1');

    const ships = within(within(dialog).getByRole('list', { name: 'Кораблі ескадрильї' })).getAllByRole('listitem');

    expect(ships.map((ship) => ship.textContent)).toEqual(['Barracuda', 'Piranha']);
  });

  it('saves the whole formation with the version the player read', async () => {
    const user = userEvent.setup();
    const saveBattleFormation = vi.fn(async () => formations());
    const options = apis({ saveBattleFormation });

    renderPage('/fleets', options);

    await user.click(await screen.findByRole('button', { name: 'Формації' }));

    const dialog = await screen.findByRole('dialog', { name: 'Формації флоту' });
    const name = await within(dialog).findByLabelText('Назва формації');

    await user.clear(name);
    await user.type(name, 'Штурм');
    await user.click(within(dialog).getByRole('button', { name: 'Зберегти' }));

    expect(saveBattleFormation).toHaveBeenCalledTimes(1);
    expect(saveBattleFormation).toHaveBeenCalledWith({
      fleetId: 1,
      formationId: 10,
      expectedVersion: 4,
      name: 'Штурм',
      squadrons: [
        {
          name: 'Ескадрилья 1',
          behaviorCode: 'behavior_1',
          targetRuleCode: 'target_rule_1',
          deployX: 0.5,
          deployY: 0.5,
          shipIds: [1, 2],
          holdShares: [],
        },
      ],
    });
  });

  it('says so when the formation was changed elsewhere', async () => {
    const user = userEvent.setup();
    const options = apis({ saveBattleFormation: vi.fn().mockRejectedValue(new ApiError(409, 'fleet_formation_conflict')) });

    renderPage('/fleets', options);

    await user.click(await screen.findByRole('button', { name: 'Формації' }));

    const dialog = await screen.findByRole('dialog', { name: 'Формації флоту' });

    await user.click(await within(dialog).findByRole('button', { name: 'Зберегти' }));

    expect(await within(dialog).findByText('Формацію змінено з іншого місця. Закрийте вікно й відкрийте знову.')).toBeInTheDocument();
  });

  it('keeps the default formation: it cannot be deleted or made the default again', async () => {
    const user = userEvent.setup();
    const options = apis();

    renderPage('/fleets', options);

    await user.click(await screen.findByRole('button', { name: 'Формації' }));

    const dialog = await screen.findByRole('dialog', { name: 'Формації флоту' });

    expect(await within(dialog).findByRole('button', { name: 'Видалити' })).toBeDisabled();
    expect(within(dialog).getByRole('button', { name: 'Зробити типовою' })).toBeDisabled();
  });
});
