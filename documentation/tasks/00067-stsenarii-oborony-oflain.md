# Задача 00067 — Сценарій бою для офлайн-гравця

> **Статус:** ✅ ВИКОНАНО 15.11.2026 (сервер, довідники й адмінка; екран сценарію в клієнті: задача 00070)
> **Запит автора (12–13.11.2026):** як флот б'ється, коли гравця немає.
> **Логіка бою:** [game-design/06](../game-design/06-kosmichni-boi.md) §10.
> **Обов'язково прочитати:** `documentation/tech/08-pravyla-kodu-dlia-ahentiv.md`, `documentation/tech/09-zvedeni-pravyla-kodu-lohiky-ta-kodiv.md`.
> **Залежить від:** [00065](00065-tsykly-boiu-na-serveri.md), [00071](00071-boiovyi-poriadok-flotu.md).

## 1. Як є зараз (перевірено 13.11.2026)

Після 00065 офлайн-сторона повторює попередні накази або діє за вбудованим «стояти й стріляти за найближчими». Розстановка, склад ескадрилей і розподіл трюму вже беруться з типової формації (00071).

## 2. Рішення

1. **Сценарій** = типова формація флоту (00071) **плюс правила «якщо → то»**; формацій тут не дублюємо.
2. **Правило:** `(умова, оператор, значення) → дія(параметр)`, перевіряються по черзі на початку кожної фази `orders` для офлайн-сторони; спрацьовує **перше**; те саме правило повторно не спрацьовує в одному циклі.
3. **Довідники (сід, адмінка, нейтральні коди, назви в `localization_text`):**

| `scenario_condition_N` | `logic_code` | Значення |
|---|---|---|
| 1 | `force_ratio` | своя сила / сила видимого ворога |
| 2 | `own_loss_pct` | власні втрати, % |
| 3 | `cycle_number` | номер циклу |
| 4 | `carriers_visible` | видно носіїв (0/1) |
| 5 | `drones_visible` | видно дронів (0/1) |
| 6 | `squadron_shield_pct` | щит ескадрильї нижче, % |

| `scenario_action_N` | `logic_code` | Параметр |
|---|---|---|
| 1 | `apply_formation` | `formationId` (лише в фазі `deploy`; у `orders` — відхиляється валідатором збереження) |
| 2 | `retreat_fleet` | — |
| 3 | `retreat_squadron` | `squadronId` |
| 4 | `set_behavior` | `squadronId`, `behaviorCode` |
| 5 | `set_target_rule` | `squadronId`, `targetRuleCode` |
| 6 | `launch_drones` / `recall_drones` | `squadronId` |

Оператори: `<`, `<=`, `>`, `>=`, `=` (ціле з коду-константи `ScenarioOperators`, не довільний рядок).
4. **Сила сторони:** `force = Σ_видимих_кораблів (damage × rate) × wD + Σ(щит+броня+корпус) × wH`, ваги — `combat.force_damage_weight`, `combat.force_defense_weight` (00062). Для ворога — лише по видимих кораблях, і невидимі не враховуються.
5. **Офлайн:** сторона не дала наказів і не натиснула «Готово» у фазі. Гравець, що з'явився, керує з наступної паузи; сценарій не втручається, доки він дає накази.
6. **Шаблони** (сід): «Агресивний» (`own_loss_pct >= 70 → retreat_fleet`), «Обережний» (`force_ratio < 0.7 → retreat_fleet`, `squadron_shield_pct < 30 → retreat_squadron`), «Зберегти флот» (`cycle_number >= 2 → retreat_fleet`); новий флот отримує «Обережний».
7. «Перевірити»: прогін сценарію проти тестового флоту симулятором 00063 на сервері; ліміт — один прогін на гравця за `combat.order_interval_seconds × 5` секунд (використовує той самий rate limit), відповідь — підсумок (результат, втрати, кількість циклів).

## 3. Схема (Combat, міграція `AddScenarios`)

| Таблиця | Колонки | Обмеження |
|---|---|---|
| `combat_scenario` | `fleet_id bigint PK`, `template_code text NULL`, `updated_at timestamptz`, `version int` | |
| `combat_scenario_rule` | `id bigint PK`, `fleet_id bigint`, `position smallint`, `condition_code text`, `operator text`, `value double precision`, `action_code text`, `action_params jsonb` | унікальний `(fleet_id, position)`; `CHECK (operator IN ('<','<=','>','>=','='))`; індекс `(fleet_id)` |
| `scenario_condition`, `scenario_action`, `scenario_template` | `id, code UNIQUE, logic_code, sort_order, is_archived` (шаблон — ще `rules_json`) | сід `combat-reference-seed.json` |

Кількість правил ≤ `combat.scenario_rule_max`.

## 4. API (`/combat/scenarios`, власник флоту)

| Метод і шлях | Запит | Відповідь |
|---|---|---|
| `GET /combat/scenarios/{fleetId}` | — | `{ templateCode, version, rules:[{position,conditionCode,operator,value,actionCode,actionParams}] }` |
| `PUT /combat/scenarios/{fleetId}` | `{ rules:[…], expectedVersion }` | `200`; `400 scenario_rule_invalid` (код, оператор, діапазон значення, `formationId` не цього флоту); `409 scenario_conflict`; `400 scenario_rule_limit` |
| `POST /combat/scenarios/{fleetId}/template` | `{ templateCode }` | `200` (копія правил) |
| `POST /combat/scenarios/{fleetId}/check` | `{ opponent:"mirror"|"weaker"|"stronger" }` | `200 { outcome, myLossesPct, cycles }`; `429` |

## 5. Код

`ScenarioRuleEngine` (чиста функція `Evaluate(rules, BattleView, side) → ScenarioAction[]`, у `Aetheris.Combat`), `ScenarioService` (CRUD + валідація), вхід у `PhaseEndHandler`/початок `orders` для офлайн-сторони. Умови/дії зіставляються з `logic_code`; жодних порогів у коді.

## 6. Тести

Кожна умова й кожна дія окремо; порядок правил, «перше спрацьовує»; гравець, що дав накази, перебиває сценарій; офлайн-детектор; шаблони застосовуються; `apply_formation` лише в `deploy`; чужий `formationId` відхиляється; ліміт правил; «Перевірити» використовує симулятор і не пише в бойові таблиці; невидимі вороги не входять у силу.

## 7. Критерії приймання

1. Флот офлайн-гравця розставляється й діє за сценарієм; шаблони є з коробки.
2. Усі умови й дії — дані з довідників, без чисел у коді.
3. `dotnet build/test/format` зелені.

## 8. Рішення

1. **Інтервал «Перевірити»** це окреме налаштування `combat.scenario_check_interval_seconds` (10), а не `order_interval × 5`: ліміт перевірки не повинен залежати від інтервалу наказів, а число не може жити в коді. Перевірка йде тим самим шляхом команди (ідемпотентність, ліміт на гравця) плюс блокування рядка сценарію й `LastCheckAt` у ньому.
2. **Супротивник перевірки** будується із самого флоту: `mirror` це його копія, `weaker` і `stronger` це та сама копія з частками складу `combat.scenario_check_weaker_share` (0,6) і `combat.scenario_check_stronger_share` (1,5). Прогін іде в пам'яті симулятором 00063, у бойові таблиці нічого не пишеться.
3. **`squadronId` у правилі** це ідентифікатор ескадрильї **формації** (00071), а не рядка бою: формація існує до бою, а рядки бою створюються після. У бою рядки зіставляються з ескадрильями формації через `combat_squadron.formation_squadron_id`, яке ставиться при застосуванні формації. Чужа ескадрилья в правилі дії не виконується, а при збереженні відхиляється валідатором.
4. **`apply_formation`** діє лише в кінці фази розстановки, усі інші дії лише в кінці фази наказів; правило «не своєї» фази пропускається (валідатор збереження приймає обидва види, рушій їх розрізняє за фазою).
5. **Офлайн-сторона:** прапорець «Готово» не піднятий і від початку фази немає жодного наказу (`LastOrderAt < початок фази`). Початок фази це `PhaseEndsAt − тривалість фази`. Сценарій діє один раз у кінці фази, тож гравець, що з'явився до її кінця, перебиває його без жодної зміни стану.
6. **Умови про ворога** рахуються по видимих ворожих кораблях (`Visibility.EnemiesSeenBy`), для дронів додано `Visibility.EnemyDronesSeenBy`; якщо ворога не видно, співвідношення сил нескінченне.
7. **Шаблони** змінюються лише сідом (правила шаблонів теж у `combat-reference-seed.json`); адмінка керує назвами, описами, картинками, порядком, архівом умов, дій і шаблонів (типи `scenario_condition`, `scenario_action`, `scenario_template`, права з дескрипторів). Логічні коди умов і дій вводить адміністратор, як і в правил цілі й поведінок; але валідатор збереження сценарію відхиляє правило, умова чи дія якого має код, що рушій не знає (`combat_scenario_rule_invalid`), а рушій на всяк випадок вважає невідому умову хибною.
8. **Новий флот** отримує сценарій лениво: при першому читанні або першому бої береться шаблон із `is_default = true` («Обережний»). У бою флот без рядка сценарію теж живе за цим шаблоном, рядок не створюється.
9. **Переключення формації** (рука гравця й сценарій) винесене з `CombatPlayService` у `FormationSwitcher`, щоб сценарій користувався тим самим кодом, що й гравець.

## 9. Результат виконання

**Зроблено (сервер, модуль Combat):**
- Міграція `AddScenarios` (лише схема): `scenario_condition`, `scenario_action`, `scenario_template`, `scenario_template_rule`, `combat_scenario`, `combat_scenario_rule` (унікальний `(fleet_id, position)`, `CHECK` оператора, `action_params jsonb`) і колонка `combat_squadron.formation_squadron_id`. Дані довідників і шаблонів (6 умов, 7 дій, 3 шаблони) приходять із сіда `combat-reference-seed.json` при старті (`CombatBootstrapService`), з текстами в `localization_text` і лічильниками кодів.
- `ScenarioRuleEngine` (чиста функція), `ScenarioContextBuilder` (сила видимого ворога, власні втрати, цикл, носії й дрони, щит ескадрильї), `ScenarioOrders` (дії як ті самі документи наказів, що пише гравець), `ScenarioService` (читання, збереження з версією й лімітом `combat.scenario_rule_max`, шаблон, ліміт перевірки), `ScenarioCheckService` (прогін у пам'яті), `ScenarioDriver` (офлайн-детектор і дія в кінці фаз), `FormationSwitcher`; `CombatCycleService.EndPhaseAsync` викликає водія перед завершенням розстановки й перед підрахунком відрізка.
- Команди: `POST /api/v1/combat/scenarios/save`, `/template`, `/check`; читання `GET /api/v1/combat/scenarios/{fleetId}`. Нові коди помилок: `combat_scenario_rule_invalid`, `_rule_limit`, `_conflict`, `_template_unknown`, `_check_too_soon`, `_fleet_empty`. Нові налаштування (з описами в `configUk.ts`): `combat.scenario_check_interval_seconds`, `combat.scenario_check_weaker_share`, `combat.scenario_check_stronger_share`.
- Адмінка: `CombatReferenceAdminService` узагальнено на п'ять типів довідників (додано умови, дії, шаблони сценаріїв), тексти заголовків у `admin-reference-texts.json`.

**Відхилення від чернетки:** п. 8.1 (інтервал перевірки), п. 8.3 (`squadronId` формації), шляхи API: команди використовують `POST …/save` замість `PUT` і ідентифікатор флоту в тілі, як решта команд модуля.

**Тести** (нові, 25): `ScenarioRuleEngineTests` (кожна умова й дія, «перше спрацьовує», `apply_formation` лише в розстановці, чужа ескадрилья, невідома умова), `ScenarioContextTests` (невидимі вороги не входять у силу), `ScenarioDriverTests` (офлайн-детектор), `BattleStartTests.Scenarios` (шаблон за замовчуванням і заміна шаблону, збереження: чужий флот, невідомий код, поганий оператор, застаріла версія, ліміт правил; сценарій діє за відсутню сторону й не перебиває присутню; «Перевірити» не пише бій і має ліміт частоти). Прогін 18 тестів із назвою `Scenario` і всього `BattleStartTests`: зелені.

**Команди:** `dotnet build -c Release` без помилок і попереджень; `dotnet format --verify-no-changes --no-restore` чисто. Повний `dotnet test -c Release`: 937 тестів, 925 зелених, 12 червоних. 11 із відомого списку (NoGameTerms, CharacteristicNameScan, RequestCost, CurrencyDebt, Processes.An_order_keeps_the_real_levels, UpgradedLauncher, TechnologyReference, ChosenSeed, BalancedEconomy×3); дванадцятий, `ReferenceKindTests.The_admin_endpoints_of_the_modules_have_their_permissions`, перелічував типи довідників адмінки жорстким списком, тож у його очікуваний список додано три нові типи (`scenario_condition`, `scenario_action`, `scenario_template`); після цього весь `ReferenceKindTests` зелений (8 з 8, окремий прогін). Інших червоних немає.
