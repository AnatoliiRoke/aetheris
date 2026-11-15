# Задача 00066 — Наслідки бою: втрати, ремонт на верфі, уламки, звіт

> **Статус:** ✅ ВИКОНАНО 15.11.2026 (чернетку автор доручив виконати 15.11.2026); неперевірене в [00066-pytannia.md](00066-pytannia.md)
> **Запит автора (12–13.11.2026):** що лишається після бою.
> **Логіка бою:** [game-design/06](../game-design/06-kosmichni-boi.md) §11, верф [05 §3.5, §3.10](../game-design/05-flot-ta-korabli.md), модулі [05a §5.6](../game-design/05a-moduli-ta-komponenty.md).
> **Обов'язково прочитати:** `documentation/tech/08-pravyla-kodu-dlia-ahentiv.md`, `documentation/tech/09-zvedeni-pravyla-kodu-lohiky-ta-kodiv.md`, `documentation/tech/07-planuvalnyk-podii.md`, `documentation/ui-art/05-yedynyi-styl-interfeisu.md`.
> **Залежить від:** [00065](00065-tsykly-boiu-na-serveri.md); пошта [00060](00060-vnutrishnia-poshta.md); верф [00039](00039-skladannia-korabliv.md).

## 1. Як є зараз (перевірено 13.11.2026)

1. `ShipEntity` (`FleetEntities.cs`): `Id, PlayerId, PlanetId, ShipDesignId, Crew, UpkeepPerHour, StateCode, CreatedAt, ModuleIds, CostIds`. **Поточних значень корпусу й броні немає.** `ShipModuleEntity`: `ShipId, PartTypeId, MarkLevel, HasRaceBonus, ConditionPercent, ConditionCode, Quantity`.
2. Верф: `ShipyardOrderEntity` (`PlayerId, PlanetId, PlanetBuildingId, ShipDesignId, Position, Quantity, ProducedQuantity, BaseDurationSeconds, Crew, UpkeepPerHour, StartedAt, FinishesAt`, вартість `ShipyardOrderCostEntity`, деталі `ShipyardOrderPartEntity`); сервіси `ShipyardQueueService`, `ShipyardAssembly`, подія `ShipyardCompleteHandler`. Ремонту немає.
3. «Збирач уламків» у сіді (`char_collect_speed`) нічого не робить.
4. Пошта: `IMailModule.SendSystemAsync` (00060).
5. Склад деталей планети й справність деталей — 00013 п. 13 (деталь має `ConditionPercent`).

## 2. Рішення

1. **Втрати:** знищений корабель видаляється назавжди разом з екіпажем (екіпаж в населення не повертається); флот без кораблів — флот і командир зникають (05 §4); утримання (`UpkeepPerHour`) припиняється.
2. **Пошкодження:** `ship.hull_points` і `ship.armor_points` (`double precision`, `NULL` = повний), модулі — `ConditionPercent` з бою (`ConditionCode`: >0 → `damaged`/`intact`, 0 → `destroyed`). Пошкоджений корабель літає й б'ється тим, що лишилось.
3. **Ремонт на верфі:** новий тип рядка черги верфі `kind = 'repair'`. Відновлює корпус і броню до повних, знищені й пошкоджені модулі **замінює цілими зі складу деталей** планети (той самий тип і Mk); зняті пошкоджені йдуть на склад окремим записом справності (00013 п. 13). Корабель має стояти на планеті з верф'ю.
   - **Вартість** (`RepairCostCalculator`): `cost(r) = assemblyCost(r) × (repairBase + repairHullWeight × lostHullShare + repairModuleWeight × lostModuleShare)`, де `lostHullShare = 1 − (hull+armor)/(hullMax+armorMax)`, `lostModuleShare = Σ(замінені модулі masa)/Σ(усі модулі masa)`; ресурси — з `ship_cost`.
   - **Час:** `repairSeconds = assemblySeconds × (repairTimeBase + repairTimeWeight × lostShare)`.
   - Коефіцієнти — налаштування (нижче). Брак модуля на складі → `GameException("fleet_repair_part_missing")` з переліком відсутніх.
4. **Трюм після бою (06 §7.4):** вміст трюмів уцілілих кораблів (`combat_ship_hold`) знову зводиться в спільний трюм флоту (`fleet_cargo`, деталі трюму) **одним пакетним `UPDATE … FROM`/upsert**; частка знищених кораблів зникає; витрачені боєприпаси й втрачені дрони не повертаються.
5. **Уламки:** зі знищеного корабля — `combat.debris_share` ресурсів корпусу й модулів (`ship_cost`), створюються як `DebrisState` у рушії; збирає лише «Збирач уламків» учасника за `char_collect_speed` протягом відрізку, у вільну місткість трюму свого корабля; після кінця бою незібране зникає. Зібране додається до трюму флоту разом із п. 4.
6. **Звіт:** системний лист `combat_report` кожному учаснику (див. 4).
7. **Командир:** досвід — `combat.commander_xp_per_battle` (0 до Академії; питання автору 4 у `00062-pytannia.md`).

## 3. Налаштування (додаються цією задачею)

| Ключ | Тип | Старт | Межі | Опис |
|---|---|---|---|---|
| `shipyard.repair_base` | d | 0.05 | 0–1 | Базова частка вартості складання за вихід на ремонт |
| `shipyard.repair_hull_weight` | d | 0.35 | 0–2 | Вага втраченого корпусу й броні у вартості ремонту |
| `shipyard.repair_module_weight` | d | 0.60 | 0–2 | Вага замінених модулів у вартості ремонту |
| `shipyard.repair_time_base` | d | 0.05 | 0–1 | Базова частка часу складання |
| `shipyard.repair_time_weight` | d | 0.40 | 0–2 | Вага втрат у часі ремонту |

## 4. Схема й код

1. **Міграція Fleet `AddShipCombatState`:** `ship.hull_points double precision NULL`, `ship.armor_points double precision NULL`, `CHECK (hull_points IS NULL OR hull_points >= 0)`; `shipyard_order.kind text NOT NULL DEFAULT 'build'` (`CHECK (kind IN ('build','repair'))`), `shipyard_order.repair_ship_id bigint NULL`; індекс `(repair_ship_id)`.
2. **Інтерфейс `ICombatResultSink`** (`Aetheris.Fleet.Abstractions`): `Task ApplyAsync(BattleResult result, CancellationToken ct)`, де `BattleResult { IReadOnlyList<ShipResult> Ships (ShipId, Destroyed, Hull, Armor, Modules[{PartTypeId, ConditionPercent}]), IReadOnlyList<HoldResult> Holds, IReadOnlyList<long> FleetsLeft }`. Реалізація `CombatResultSink` у Fleet: **один** `ExecuteUpdate`/`UPDATE … FROM (VALUES …)` на пакет кораблів, `DELETE` знищених (разом із `ship_module`, `ship_cost`), перерахунок флоту, видалення порожніх флотів і командирів. Викликається `CombatCycleService` у транзакції кінця бою (00065 §2.8).
3. **Ремонт:** `ShipyardRepairService.QueueAsync(playerId, shipId, planetBuildingId)`; ендпоїнт `POST /fleet/shipyards/{planetBuildingId}/repair { shipId }` → `201 { orderId, cost[], seconds, missingParts[] }`; `GET /fleet/ships` додає `hullPoints`, `armorPoints`, `damaged: bool`, `repairEstimate`. Подія завершення — `ShipyardRepairCompleteHandler` за зразком `ShipyardCompleteHandler`, `Type = "fleet.shipyard_repair_complete"`.
4. **Уламки:** розширення рушія 00063 (`DebrisState`, збір у `SegmentSimulator`, `debris_collected` у журналі); перенесення в трюм — у `CombatResultSink`.
5. **Лист `combat_report`:** тип у сіді пошти (`mail_type_N`, код нейтральний, назва в `localization_text`), `SendSystemAsync(playerId, typeCode, payloadJson)`; payload: `{ battleId, winnerSideId, mySide, cycles, losses:[{designId, count, crew}], damaged:[{shipId, hullPct}], debris:[{resourceTypeId, amount}], enemyLosses:[{designId, count}] }` (ворожі дані лише з того, що видно; без детальних проєктів невидимих); тексти — шаблон у `client/src/texts`.
6. **Клієнт верфі:** кнопка «Ремонт» у картці пошкодженого корабля (стан, вартість, час, що бракує на складі); тексти й токени за ui-art/05.

## 5. Тести

`server/tests/Aetheris.Tests/Fleet/CombatResultTests.cs`: знищений корабель і екіпаж (населення не змінюється); знищений флот і командир; пошкоджений корабель зберігає `hull_points`/модулі; трюм після бою (знищена частка зникає, витрачене не повертається, кількість запитів фіксована); `RepairCostCalculatorTests` (формули); ремонт: модулі зі складу, брак модуля → відмова, зняті на склад, подія завершення відновлює 100 %; уламки збирає лише збирач і лише в бою; лист приходить обом сторонам і не містить невидимого.

## 6. Критерії приймання

1. Після бою стан кораблів у базі відповідає кінцевому стану рушія.
2. Ремонт працює через чергу верфі й події планувальника; числа — у налаштуваннях.
3. Звіт бою приходить листом кожному учаснику.
4. `dotnet build/test/format` і `client` lint/build — зелені.

## 7. Рішення виконавця (15.11.2026)

Чернетку автор доручив виконати 15.11.2026 («Виконай наступну задачу 00066»); це вважається погодженням. Стан коду після 00064, 00065 і 00071 відрізняється від опису на 13.11.2026, тому реалізація така:

1. **Контракти.** `ICombatResultSink` лишився в Combat (з 00065) і має реалізацію `CombatResultSink` (замість порожньої `NoConsequencesSink`, яку видалено). Combat не чіпає таблиці Fleet: він збирає `BattleResult` зі стану рушія й віддає його контрактом `IFleetModule.ApplyBattleResultAsync`, який повертає `BattleConsequences` (втрати, пошкоджені, уламки, втрачені флоти кожного гравця). Реалізація у Fleet: `BattleResultService`.
2. **Схема.** Міграція Fleet `AddShipCombatState`: `ship.hull_points`, `ship.armor_points` (`NULL` = цілий), `CHECK >= 0`; `shipyard_order.kind` (`build` або `repair`, за замовчуванням `build`), `shipyard_order.repair_ship_id` з частковим унікальним індексом (один корабель не стоїть у двох ремонтах) і перевірками «`kind = 'repair'` ⇔ є `repair_ship_id`». У міграції немає даних.
3. **Запис без сирого SQL.** Правило `AETHERIS002` забороняє SQL, зібраний рядками, тому замість `UPDATE … FROM (VALUES …)` корабі й модулі читаються двома запитами й пишуться одним `SaveChanges` (EF групує зміни); кількість запитів не залежить від кількості кораблів.
4. **Пошкодження.** Корпус і броня пишуться як залишок (`hull_points`, `armor_points`); цілий залишок зберігається як `NULL`. Стан модулів: кожна копія стека дає відсоток (1…99 для живого, 0 для знищеного). Стек, копії якого закінчили бій у різному стані, лишає рядок за першою копією, решта станів дістає власні рядки. `ShipStateBuilder` читає залишок корпусу й броні в наступному бою (броня не вище суми працюючих плит).
5. **Трюм після бою (06 §7.4).** Раунди й дрони, що лишилися (дрони, які ще літають, повертаються до носія), записуються в трюми уцілілих кораблів; те, що бій на старті не роздав (частки формації менші за все), ділиться між уцілілими за звичайним правилом; запас знищеного корабля зникає; витрачені раунди й загиблі дрони не повертаються. Позначка (марка) запасу береться з рядків, що були, тож запас не змінює марку.
6. **Уламки.** Рушій: модуль із `char_collect_speed` (одиниці за секунду) підбирає уламки зі своєї дальності `combat.debris_collect_radius` (налаштування, початкове 40) у вільне місце трюму свого корабля (вільне місце береться з трюму до бою). Частина шматка може лишитися; цілком підібране позначається й пишеться в журнал (`debris_collected`). Невідібране зникає разом з боєм. Склад уламків той самий, що оплатила збірка знищеного корабля (`ship_cost`), у тих самих частках; одиниці округлюються вниз; у трюм лягає лише те, що вміщується.
7. **Ремонт.** Це запис тієї самої черги верфі (`kind = 'repair'`), тому він займає місце, чекає свою чергу й закінчується тією самою подією планувальника `shipyard.complete`; окремого обробника немає. Оплата при постановці: кредити й матеріали (частка вартості складання з `ship_cost` без екіпажу: `repairBase + repairHullWeight × втрачений корпус і броня + repairModuleWeight × замінені модулі`) і цілі деталі зі складу замість пошкоджених. Час = час складання корпусу × `repairTimeBase + repairTimeWeight × втрачена частка`, де втрачена частка = `1 − (1 − втрата захисту)(1 − втрата модулів)` (спека не визначала її). Скасування повертає все. Завершення: корпус і броня цілі, усі модулі цілі й злиті в стеки, зняті пошкоджені (стан 1…99) лягають на склад окремим записом справності, знищені (0) втрачені, бо запис складу вимагає стану від 1. Налаштування названо за префіксом проєкту: `fleet.shipyard.repair_base`, `repair_hull_weight`, `repair_module_weight`, `repair_time_base`, `repair_time_weight` (стартові значення з таблиці розділу 3).
8. **Умови ремонту.** Корабель стоїть на планеті, де верф, і не входить у флот (як при розбиранні); корабель у ремонті не входить у флот і не розбирається. Команда: `POST /api/v1/fleet/ship/repair { ship_id, planet_building_id }` повертає стан верфі, як інші команди верфі (проєктна конвенція замість `201 { orderId … }`). `GET /api/v1/fleet/ships` і стан верфі додають `hull_points`, `armor_points`, `damaged`, `under_repair`, `repair_estimate` (вартість, деталі зі складу з наявністю, час, чи можна, причина). Помилки: `fleet_repair_part_missing`, `fleet_ship_not_damaged`, `fleet_ship_under_repair`.
9. **Звіт.** Системний лист `combat_report` у категорії звітів (текст `mail.combat_report` у сіді пошти) кожному гравцеві бою. Параметри листа (snake_case): `battle_id`, `result` (`victory`, `defeat`, `draw`), `role`, `cycles`, `max_cycles`, `losses` (`design_id`, `count`, `crew`), `damaged` (`ship_id`, `design_id`, `hull_percent`, `modules_destroyed`), `debris` (`resource_type_id`, `amount`), `enemy_losses` (`hull_group_id`, `count`), `fleets_lost`. Втрати ворога рахуються лише по кораблях, яких сторона бачила на початку якогось циклу або наприкінці бою, і лише за типом корпусу (без проєктів і ідентифікаторів чужих проєктів). Лист пишеться тією ж транзакцією, що завершує бій. Показ деталей листа в клієнті (`CombatReportMail`) належить задачі 00070 і залежить від макета 00068.
10. **Командир.** Командирів у грі ще немає, тому `combat.commander_xp_per_battle` лишається 0 і не застосовується; флот без кораблів зникає разом з усім, що до нього належить (формації, плани, вантаж).
11. **Клієнт.** На сторінці верфі панель «Пошкоджені кораблі» (`ShipyardRepair`): корпус, час, вартість, деталі зі складу з наявністю й кнопка «Відремонтувати»; запис ремонту в черзі підписаний «Ремонт: …».

## 8. Результат виконання

**Сервер.**
- Fleet: міграція `AddShipCombatState`; `ShipEntity.HullPoints/ArmorPoints`, `ShipyardOrderEntity.Kind/RepairShipId`; `BattleResultDtos.cs`; `BattleResultService` (запис кінця бою); `IFleetModule.ApplyBattleResultAsync`; `BattleShipDto` віддає залишок корпусу й броні та склад вартості (`Costs`), `BattleHoldShipDto` вільне місце трюму; `FleetBootstrapService` (сід при старті, див. 00062/00071); `RepairCostCalculator`; `ShipyardQueueService.Repair.cs` (частина класу: постановка, завершення, оцінка ремонту), `RepairShipCommand` (`POST /api/v1/fleet/ship/repair`); поля корабля й записів черги в DTO; налаштування `fleet.shipyard.repair_*`; коди помилок.
- Combat: `CombatResultSink` (звіт, стан кораблів, трюми, уламки, лист), `ShipStateBuilder` читає залишок корпусу й броні й склад уламків, `BattleSetupService` ділить запас через спільні `StocksOf`/`SpecsOf`, налаштування `combat.debris_collect_radius`.
- Рушій: `Visibility` лишився єдиною формулою; збір уламків (`CollectSpeed` модуля, `HoldFree`, `Salvage` корабля, `MassPerUnit` шматка, `CollectDebris` на кожному тіку, запис `debris_collected` у журнал); `ShipModuleClassification.IsArmorPlate` у Production (одне означення броні для бою й ремонту).
- Mail: текст `mail.combat_report` у сіді пошти. Combat залежить від контракту пошти (дозволено в `ModuleIsolationTests`).

**Клієнт.** `fleetApi.ts` (поля корабля, оцінка ремонту, `repairShip`), панель `ShipyardRepair.tsx` на сторінці верфі, підпис запису черги «Ремонт: …», тексти uk/en, опис нового налаштування в адмінці.

**Тести.**
- Рушій, `DebrisCollectionTests` (6): швидкість і облік за кораблем-джерелом, цілком підібраний шматок і журнал, корабель без збирача, шматок поза радіусом, вільне місце трюму, однаковий результат двох прогонів.
- `RepairCostCalculatorTests` (5): частка втраченого захисту, межі, частка модулів, вартість, час.
- `BattleStartTests.Results.cs` (5): знищений корабель з екіпажем і флот з останнім кораблем (населення не змінилось), пошкоджений корабель і розщеплення стека з різними копіями, трюм після бою зі збереженою маркою, уламки в трюм за частками вартості складання, лист обом сторонам без чужих проєктів у втратах ворога.
- `ShipyardQueueTests` (2): ремонт через чергу (вартість не вища за складання й не нижча за базу, деталі зі складу, повторний ремонт і розбирання відхиляються, завершення робить корабель цілим, пошкоджена деталь лягає на склад, знищена не лягає), скасування повертає все, цілий корабель і брак деталі відхиляються до того, як щось списано.
- Клієнт: тест панелі ремонту в `ShipyardPage.test.tsx`.
- Раніше існуючі тести змінено тільки там, де цього вимагала зміна коду: конструктор `ShipStateBuilder` (додано світ) і `Engagement.Settings` (радіус збору), дозвіл залежності Combat → Mail в `ModuleIsolationTests`.

**Команди (15.11.2026).**
- `dotnet build -c Release`: 0 попереджень, 0 помилок. `dotnet format --verify-no-changes --no-restore`: без зауважень.
- `dotnet test -c Release` (повний, 918 тестів): 906 зелених, 12 червоних: одинадцять відомих (`NoGameTermsTests`, `CharacteristicNameScanTests`, `RequestCostTests`, `CurrencyDebtTests`, `ProcessesTests.An_order_keeps_the_real_levels_it_was_made_at`, `UpgradedLauncherTests`, `TechnologyReferenceTests`, `ChosenSeedTests`, `BalancedEconomyTests` ×3) і один мій `ModuleIsolationTests` для Combat, який виправлено дозволом залежності на пошту; після виправлення `ModuleIsolationTests` і `ModuleInternalsTests` зелені (46 з 46). Після того англійський текст листа змінено на «Combat report» і коментарі нового нотифікатора, щоб `NoGameTermsTests` (червоний і раніше) не отримав нових порушень від цієї задачі; цілеспрямований прогін листа й `MailTests` зелений. Повний прогін після цих двох дрібних правок не повторювався.
- Клієнт: `npx tsc -b`, `npm run lint`, `npm run build` чисті; `npx vitest run`: 568 тестів, 561 зелений, 7 відомих червоних (`Characteristics.test.tsx` ×4, `OrderQueuesPage`, `ProductionPanel`, `ShipyardPage` «shows the design of the player…»).
- Ручна перевірка в браузері не виконувалась (див. `00066-pytannia.md`).
