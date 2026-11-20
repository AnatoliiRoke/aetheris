# Задача 00074 — Тренувальний бій

> **Статус:** ✅ ВИКОНАНО 15.11.2026 (сервер і клієнт; ручна перевірка в браузері: `00074-pytannia.md`)
> **Запит автора (15.11.2026):** нове меню «Тренувальний бій»: умовні флоти з умовних кораблів, боєприпаси й паливо в трюмах, лише наявні в гравця проєкти кораблів; дві сторони, гравець і ворог; ворог отримує налаштування й формації випадково, гравець налаштовує все сам; далі справжній бій, але без збереження результатів, усе як емуляція.
> **Логіка бою:** [game-design/06](../game-design/06-kosmichni-boi.md), задачі [00062](00062-dani-boiu-kharakterystyky-ta-nalashtuvannia.md)–[00067](00067-stsenarii-oborony-oflain.md), [00071](00071-boiovyi-poriadok-flotu.md).
> **Обов'язково прочитати:** `documentation/tech/08-pravyla-kodu-dlia-ahentiv.md`, `documentation/ui-art/05-yedynyi-styl-interfeisu.md`.
> **Залежить від:** екран бою [00069](00069-ekran-boiu-v-kliienti.md), формації [00071](00071-boiovyi-poriadok-flotu.md), сценарій ворога [00067](00067-stsenarii-oborony-oflain.md), макет екрана налаштування (див. розділ 6).

## 1. Мета й межі

Гравець перевіряє свої проєкти, формації й накази на умовному супернику, нічого не ризикуючи: у бою беруть участь не справжні кораблі, тому ні флоти, ні склади, ні пошта, ні уламки, ні ремонти не змінюються. Бій справжній у тому сенсі, що його рахує той самий рушій і ті самі цикли (розстановка, накази, відрізки), гравець віддає ті самі накази на тому самому екрані бою.

## 2. Рішення

1. **Меню «Тренування»** (маршрут `/training`, ліниво): екран налаштування й вхід у бій; сам бій іде на екрані бою 00069 з позначкою «Тренування».
2. **Склад сторін.** Гравець обирає серед **своїх наявних проєктів** кораблів і задає кількість кожного, у межах `combat.training_ship_max` кораблів на сторону. Кораблі умовні: рядків у таблицях кораблів флоту немає, береться проєкт (корпус і модулі зі слотів проєкту) з поточними рівнями гравця. Ворог збирається з тих самих проєктів гравця (рішення: так ворог гарантовано сумірний і не відкриває чужих проєктів); його склад гравець теж задає кількостями або обирає «дзеркало» чи частку складу гравця.
3. **Трюми.** Гравець задає для умовного флоту боєприпаси за видами, дрони й паливо в межах місткості трюмів кораблів (місткість із проєкту); це умовні запаси, зі складу нічого не списується. Ворог отримує запаси випадково в тих самих межах: від частки до повної місткості (`combat.training_enemy_hold_share_min`).
4. **Формації й накази гравця.** Гравець налаштовує все сам: розбиття на ескадрильї, поведінку й правила цілей, розстановку, частки трюму (редактор ескадрилей із вікна формацій 00071, але над умовним флотом: умовний флот не має рядка формацій у модулі флотів, тому формація тренування лежить у самій тренувальній сесії); далі накази в бою як у справжньому.
5. **Ворог випадково, але чесно.** Розбиття на ескадрильї, поведінки й правила цілей, розстановка в зоні й сценарій (правила «якщо → то» 00067) вибираються випадково з довідників (`combat_behavior`, `combat_target_rule`, шаблони сценаріїв) з зерна сесії `training_seed`; зерно зберігається, тому «Повторити з тими самими налаштуваннями» дає той самий ворог. Накази ворога на кожну фазу дає водій сценарію 00067 так, ніби його сторона не відповіла: ніякого читання наказів гравця, лише те, що бачить його сторона.
6. **Без наслідків.** Сесія тренування це бій із прапорцем `is_training` у бойових таблицях Combat; завершення пише результат у `ICombatResultSink` без наслідків (флоти, склад, листи, уламки, ремонти, пауза флотів, `IEngagementPause`) і без листа. Підсумок показує екран у клієнті (результат, цикли, умовні втрати за проєктами й екіпаж, умовна шкода, втрати ворога з побаченого), як у листі звіту, але без кнопки ремонту.
7. **Умовні кораблі без ідентифікаторів флоту.** Умовні кораблі й флоти мають від'ємні ідентифікатори сесії, які не перетинаються зі справжніми; Combat бере кораблі, формації й трюми через контракт, який повертає ті самі `BattleShipDto`, `BattleFormationDto`, `BattleHoldDto` для умовної сесії (нова функція контракту флотів: «збери умовний склад із проєктів гравця»), а не через рядки флотів. Рушій, цикли, відрізки, видимість, перегляд бою не змінюються.
8. **Життєвий цикл.** Одна активна сесія тренування на гравця; нова сесія закриває попередню; бій у тренуванні не перетинається зі справжніми боями гравця й не показується на карті; незавершена сесія прибирається планувальником через `combat.training_ttl_seconds` після останньої дії, завершена зберігається для перегляду (`?view=1`) до початку наступної; усі її рядки ззовні фільтруються за `is_training`.
9. **Оптимізація.** Налаштування читається одним запитом проєктів (без N+1), умовні кораблі будуються пакетом, накази ворога рахуються в пам'яті; опитування таймером немає (події через той самий канал, що й у справжньому бою); клієнт екрана налаштування не перемальовує оболонку.

10. **Відповіді автора (15.11.2026):** ворог лише з проєктів гравця, без «своїх» умовних проєктів; паливо в бою не витрачається (у трюм тренування його кладуть лише для повноти умовного флоту); тривалості фаз ті самі, що й у справжньому бої; запам'ятовується лише остання сесія для «Повторити», шаблонів налаштувань немає; лімітів тренувань на добу немає, є лише одна активна сесія на гравця.

11. **Паливо не моделюється:** воно не впливає на бій (відповідь автора №2), тож умовний трюм несе лише боєприпаси й дрони; паливо в налаштуванні не пропонується.
12. **Як це влаштовано.** Combat читає кораблі, формації й трюми через `ICombatFleets`: справжні флоти з модуля флотів, умовні (від'ємні ідентифікатори, `TrainingIds`) з документа сесії `combat_training_session`; кораблі умовного флоту будуються з проєктів гравця новою функцією контракту флотів `GetTrainingDesignsAsync` (корпус і деталі зі слотів проєкту, без рядків кораблів). Сесія одна на гравця (унікальний індекс), бій позначений `combat_battle.is_training`.
13. **Ворог не затримує фазу:** прапорець «Готово» ворога піднято на початку кожної фази, тож фазу завершує сам гравець; водій сценарію вважає сторону-ворога відсутньою в кожній фазі незалежно від прапорця. Правила ворога: випадковий шаблон сценаріїв і, якщо в нього кілька формацій, правило розстановки, що застосовує одну з них. Формація гравця одна (налаштована в наборі), перемикання формацій під час розстановки в тренуванні не пропонується.
14. **Те саме зерно, той самий ворог:** зерно випадковості й зерно бою дорівнюють зерну сесії, тому «Повторити» відтворює ворога (формації, ескадрильї, запаси, сценарій). Запас боєприпасів ворога: для кожного снаряда, який беруть його зброї, випадкова частка (від `combat.training_enemy_hold_share_min` до всього) того, що вміщають їхні магазини; дрони: випадкова частка запасу дронів гравця в межах місткості.
15. **Підсумок без екіпажу:** контракт умовних кораблів не знає екіпажу, тож підсумок показує за проєктом кількість, втрати, вийшли з бою й пошкоджені.
16. **Життєвий цикл:** кінець фази й кінець бою посувають `expires_at` сесії на `combat.training_ttl_seconds`; планувальник прибирає сесію подією `combat.training_expire` (разом з усіма рядками бою й сценаріїв ворога); перервати можна командою.
17. **Знайдена похибка в листі звіту 00066:** `cycles` у листі було на одиницю більше за зіграні цикли; виправлено (`battle.Cycle`).

18. **Макет не потрібен (відповідь автора 15.11.2026):** екран зібрано з наявних макетів і компонентів: список проєктів і кроки кількості з вікна флотів, редактор ескадрилей і карта розстановки з формацій (00071), розділи, чипи, поля й помилки з вікна сценарію (00070), таблиці втрат із листа звіту (00070), смуга фази й екран бою (00069); стиль і токени з `ui-art/05`. Промпт розділу 9 лишено як запис, у роботу він не йшов.
19. **Клієнт:** сторінка `/training` (ліниво, в оболонці гри; пункт меню «Тренування» після «Флоти»), `TrainingPage` і `pages/player/training/*`, API `api/trainingApi.ts`, тексти `i18n/trainingTexts.ts`, числа екрана `config/training.ts`. Читає лише огляд тренування й довідники, далі лише за дією гравця. Форма стартує з останнього бою; ескадрильї тримають кожен корабель рівно один раз (зміна числа в одній забирає кораблі в інших); невалідне до старту показується підказками, відмови сервера за кодами. Режим «Тренування» на екрані бою: позначка у смузі фази, кнопка «Перервати тренування» (без вікна підтвердження: тренування нічого не коштує), після кінця бою посилання веде на підсумок.

18. **Трюм спільний, снаряди ділять між ескадрильями (відповідь автора 15.11.2026):** у грі всі снаряди лежать у спільному трюмі флоту, окремого трюму корабля немає, рушій не підтримує вибір снаряда на кожну гармату. Тому гравець кладе запас у спільний трюм і перед боєм розподіляє його між ескадрильями частками (`hold_shares`: частка запасу, яку ескадрилья бере); сторінка показує зброю вибраних кораблів із магазинами й сумісними снарядами, кнопки «Розподілити снаряди за магазинами» (кількість запасу) і «Розподілити між ескадрильями за зброєю» (частки: снаряд за магазинами зброї ескадрильї, дрони порівну). Сервер відхиляє частки на запас, якого немає в трюмі, і частки одного запасу понад ціле.
19. **Ворог іде на гравця сам:** без наказів обидві сторони стояли б поза радаром, тому водій сценарію дає ворогу тренування наказ маршрутом до найближчого корабля гравця й запуск дронів для носіїв (ворог бачить усе: це емуляція, а не чесний суперник).
20. **Ліміт кораблів:** `combat.training_ship_max` за замовчуванням 1000, межа налаштування 100 000 (автор хоче брати тисячі).
21. **Знайдена помилка рушія:** місце під дронів у відрізку рахувалось як сума лімітів патернів (`int.MaxValue` на носій), що переповнювалось при двох носіях і давало 500 при «Готово» («Index was outside the bounds»); тепер місце бере запас дронів у трюмі (`SegmentLoad.LoadDrones`), додано тест (два носії з дронами, повний бій).

22. **Швидкість у бою з тяги й маси (виправлення, 15.11.2026):** у даних двигуни мають лише `char_thrust`, а бойовий рушій брав швидкість лише з `char_speed`, тож кораблі в усіх боях стояли. Тепер швидкість корабля в бою рахується за формулою перельоту: `v = v0 · √((тяга / маса) / (опорна тяга / опорна маса))`, де тяга це сума `char_thrust` працюючих двигунів ординарного класу (гіперпривід, стрибковий і гравітаційний у бою не рухають), маса це повна маса корабля. Опорна точка в налаштуваннях `combat.speed_reference_push` (100 кН), `…_mass` (1000 т), `…_speed` (20 одиниць поля за секунду); `char_speed` модулів, якщо є, лишається додатком. Знайдена похибка: стан, який відрізок віддає наступному, губив тягу двигунів і масу корабля (їх не було серед полів, що копіюються), тож кораблі рухались лише в першому циклі; поля додано в побудову стану, тест `A_training_ship_with_a_drive_and_a_reactor_keeps_moving_in_every_cycle` перевіряє рух у кожному циклі.

23. **Баланс бою за результатами аналізу (відповідь автора 16.11.2026):** корабельний радар `part_m_59` 4000 (було 110); поле 8000 × 4800, глибина зони 1200 (відстань між зонами ~5600), швидкість не змінюється; дальності зброї 1500–2000 (лазери 1500–2000 за класом, гармати 1600–1900), пускові установки ракет і торпед далі (РПУ-X1 і X1B 2200, X2 2800, X3 3500); ліміт циклів 10 (було 6). Значення в сіді (`production-reference-seed.json`, `CombatConfigKeys`) і в `aetheris_dev`.

24. **ПРО, маскування й детектор маскування (відповідь автора 16.11.2026):**
    - ПРО: якщо в ескадрилью летять ракети й у ескадрильї є хоч одна працююча протиракетна система (`part_m_68`), кожна ракета окремо має шанс бути збитою `combat.anti_missile_chance` = 0,33 (кидок на ракету, не на залп; кілька систем шанс не збільшують). Число `char_missiles` лишається даними деталі, шанс не з нього. `SegmentCombat.RefreshAntiMissile` раз за тік рахує шанс кожної ескадрильї, `StoppedByAntiMissile` кидає кубик на ракету. Власний `AntiMissileChance` модуля, якщо він заданий, має перевагу над налаштуванням.
    - Маскування: `part_m_61` `char_signature_cut` 0,375 (було 0,35): один пристрій при радарі 4000 ховає корабель далі за 2500; кожен наступний пристрій знімає половину від попереднього внеску (`combat.masking_stack_factor` 0,5): два дають дальність 1750, три 1375; нижче `combat.masking_floor_share` 0,3 від радара (1200) замаскований корабель видно завжди. Сума зрізів рахується в `Visibility.EffectiveCut` з модулів, що працюють (`ModuleFacts.SignatureCut`).
    - Детектор маскування: нова характеристика `char_masking_detection` (без kind, група pg_9), `part_m_62` = 0,75: корабель з працюючим детектором бачить замасковані кораблі на 0,75 від дальності свого радара (3000 при радарі 4000), якщо це далі за їхню замасковану дальність (`Visibility.Reach`, параметр `maskingDetection`). Значення в сіді й у `aetheris_dev`; тести `VisibilityTests` (стек до підлоги, детектор) і `ProjectileTests` (ПРО на всю ескадрилью).

25. **Дальність і залп пускових (відповідь автора 16.11.2026):** дальність ракети чи торпеди залежить від снаряда, а не від пускової: `ShipStateBuilder.FactsOf` для пускової (розмір пускової > 0) бере `char_range` снаряда. Дальності снарядів: ракети `part_m_46`–`part_m_49` 1800, 1900, 2000, 2100; торпеди `part_m_50`–`part_m_52` 2300, 2400, 2500 (максимум торпед 2500). `char_range` самих пускових (m_24, m_25, m_26, m_84) 2500: це лише запасне значення, коли снаряд дальності не має. Залп: РПУ-X1 1 снаряд, X1B 2, X2 2, X3 3 (це `char_rate` пускової, дані вже такі). Пускова стріляє залпом з усіх снарядів одразу й перезаряджається цілий цикл (`SegmentCombat.FireModule`: затримка = довжина сегмента); кожен снаряд залпу летить і збивається ПРО окремо; залп обривається, коли вичерпано запас. Решта зброї стріляє по одному пострілу з паузою 1 / rate. Тести: `ProjectileTests.A_launcher_fires_one_salvo_per_cycle`, `ShipStateBuilderTests.A_launcher_reaches_as_far_as_its_round_and_a_gun_keeps_its_own_range`. Значення в сіді й у `aetheris_dev`. Рушій не вибирає снаряд за зброєю: пускова бере найнижчий сумісний снаряд (X1 і X1B: Стріла-X1, X2: Валькірія-X3, X3: термоядерна торпеда).

## 3. API (Combat, власник гравець)

| Метод і шлях | Запит | Відповідь |
|---|---|---|
| `GET /api/v1/combat/training` | — | `{ designs:[{designId,name,hullClass,holdCapacity}], limits:{shipMax,...}, session:{battleId,state}\|null }` |
| `POST /api/v1/combat/training/start` | `{ player:{ships:[{designId,count}], hold:{...}, squadrons:[...]}, enemy:{ships:[{designId,count}], mode:"random"\|"mirror", seed? } }` | `{ battleId }` |
| `POST /api/v1/combat/training/repeat` | `{ battleId }` | `{ battleId }` (те саме зерно) |
| `POST /api/v1/combat/training/abort` | `{ battleId }` | `204` |

Накази, «Готово», перегляд бою: ті самі команди екрана бою 00069 (`/combat/orders`, `/combat/ready`, `/combat/{id}`); сервер відрізняє тренування за сесією.

## 4. Сервер

`TrainingService` (налаштування, валідація: тільки проєкти гравця, кількості в межах, трюм у межах місткості), `TrainingFleetSource` (умовний склад із проєктів), `TrainingEnemyBuilder` (випадкові формація, ескадрильї, запаси, сценарій із зерна), `TrainingResultSink` (без наслідків, підсумок у сесію), прибирання сесій планувальником; міграція Combat (лише схема: `combat_battle.is_training`, `combat_training_session`), налаштування `combat.training_*` у `CombatConfigKeys` з описами в адмінці. Жодних чисел у коді.

## 5. Клієнт

Пункт меню «Тренування», сторінка `/training`: вибір проєктів і кількостей, трюм, редактор ескадрилей і формації, режим ворога, кнопки «Розпочати», «Повторити», «Перервати»; екран бою 00069 із позначкою «Тренування» і підсумком наприкінці. Усі підписи — `i18n`, назви проєктів і довідників із даних.

## 6. Макет

Окремого макета немає і він не потрібен: екрани налаштування й підсумку зібрано з наявних макетів і компонентів (рішення 18).

## 7. Тести

Сервер: валідація (чужий проєкт, понад ліміт, трюм понад місткість), умовний склад дорівнює проєктам, ворог із того самого зерна однаковий, бій іде повним циклом без жодного запису в таблиці флотів, складу, пошти й уламків, одна сесія на гравця, прибирання. Клієнт: екран налаштування, відсутність опитування, режим «Тренування» на екрані бою.

## 8. Критерії приймання

1. Гравець проводить тренувальний бій від налаштування до підсумку лише з екранів клієнта.
2. Після бою ні флоти, ні склад, ні пошта, ні уламки, ні ремонти не змінились (тест).
3. Склад обох сторін складається лише з проєктів гравця; ворог випадковий, але відтворюється за зерном.
4. Усі числа в налаштуваннях; `dotnet build/test/format`, `npm run lint/build` зелені.

## 9. Промпт для Design: «Тренувальний бій» (англійською, передати як є)

Не потрібен: використано наявні макети (рішення 18). Текст нижче лишено як запис.

```
Design the TRAINING BATTLE screens of an online browser game called "AETHERIS": a new item of the left menu where the player fights a practice battle with imaginary fleets, built from the player's OWN existing ship designs, against a random enemy. Nothing in it is real: no ship is lost, no resource is spent, no letter is sent. It is a set-up form, then the usual battle screen, then a summary. This is an in-game screen, not a landing page.



The left sidebar of this screen has one extra row, "Training" (an icon of a target or crosshair), placed right after "Fleets"; it is the active row. The rest of the shell is unchanged.

WHAT THE SCREENS SHOW
A. SET-UP SCREEN (title "Training battle"). Under the title a lead line: "Fight an imaginary battle with your own ship designs. Nothing is lost and nothing is spent." and an info chip "Training: your fleets, stock and mail stay as they are".
Two columns on desktop (stacked on mobile), each a panel.
 1. Panel "Your side".
   - "Ships": one row per ship design the player owns: the design name, a chip with the hull class (frigate, cruiser, carrier, escort), the hold capacity in tonnes, and a number stepper (0..N) for how many ships. Under the list a total "Ships: 7 of 30" (the limit comes from the settings) that turns warning yellow near the limit and danger red above it.
   - "Hold": a table of the stock put into the common hold of the fleet: rounds (one row per round type the chosen weapons take: name, quantity field) and drones (name, quantity field, and the weight they take against the hold capacity of the fleet, for example "12 t of 40 t").
   - "Formation": a list of squadron cards: a name field (the placeholder says it is named by default), a behavior select, a target-rule select, the place in the deployment zone as two sliders (along the zone, in depth) with a small zone preview, the ships of the squadron as one number per design, and the wanted share of the common hold. Buttons "Add squadron" and "Remove empty squadron". A hint says that by default all ships form one squadron. A line "Every ship must be in exactly one squadron" turns into an error when it is not true.
 2. Panel "Enemy".
   - A segmented control: "Same as mine" / "Choose ships". With "Choose ships" the same list of design rows with number steppers appears.
   - A note: "Squadrons, behaviors, targets, places, hold and scenario of the enemy are chosen by chance." A chip with the number of the random seed ("Seed 482910") that stays the same for a repeat, and a text button "New seed".
 3. Below both panels a sticky action bar: primary button "Start battle", secondary "Repeat last battle" (with the same enemy; disabled when there is no last battle).
B. LAST BATTLE CARD (at the top of the set-up screen when a session exists): "Last training: Victory · 4 cycles" with buttons "View summary" and "Repeat with the same enemy"; for a battle that is still going: "Training battle in progress" with buttons "Continue" and "Abort".
C. VALIDATION AND STATES: the empty state when the player has no ship designs ("You have no ship designs yet. Design a ship in the Shipyard to train with it.", a button to the Shipyard); error states under the fields: too many ships ("Too many ships: 31 of 30. Remove some to start."), a hold that does not fit, squadrons that do not hold every ship once, a design that is no longer available; a loading state.
D. SUMMARY SCREEN (after the battle): a big result word (Victory in success green, Defeat in danger red, Draw in warning yellow), the line "Cycles: 4 of 6", then two tables: "Your ships" and "Enemy ships" with the columns design name, class, total, lost, left the battle alive, damaged; a note "This was a training battle: nothing in the game has changed." Buttons: "Repeat with the same enemy" (primary), "New set-up", "View battle" (the replay without orders), "Open the Shipyard".
E. BATTLE SCREEN IN TRAINING MODE: the existing battle screen with a "Training" badge in the phase bar and an "Abort training" button next to "Ready". No other change. Show only the phase bar and a short note of the panels, not the whole screen again.

SIDE AND STATE COLORS (tokens only, always paired with a shape or a label, never color alone): the player's side uses accent, the enemy uses danger; success, warning and danger are used for results and limits exactly as in the other screens.

ARTBOARDS (desktop 1440x900 unless stated; Ukrainian text, plus one English version)
 1. Set-up, default state with three designs chosen on the left and "Same as mine" on the right.
 2. Set-up, "Hold" and "Formation" sections in detail with two squadrons and the zone previews.
 3. Set-up, "Choose ships" mode for the enemy with the seed chip.
 4. Set-up, validation errors (too many ships, hold too heavy, squadrons that do not hold every ship).
 5. Set-up, empty state (no designs) and loading state side by side.
 6. Last battle card in the three variants: finished (victory), finished (defeat), in progress.
 7. Summary, victory, with both tables.
 8. Summary, defeat, with a fleet fully lost.
 9. Battle screen phase bar in training mode (badge and the abort button), with the abort confirmation dialog.
10. Mobile 390x844: set-up (stacked panels, sticky action bar) and the summary.
11. English version of artboard 1.

All texts in Ukrainian with an English version for artboard 11; numbers with tabular-nums; every control has a visible label or an aria-label; the focus ring is the accent ring of the other screens.
```

## 10. Результат виконання

**Зроблено (сервер):**
- Fleet: функція контракту `IFleetModule.GetTrainingDesignsAsync` і `TrainingDesignDto`.
- Combat: шов `ICombatFleets` (`CombatFleets`, `TrainingStore`, `TrainingIds`) замість прямого `IFleetModule` у `BattleSetupService`, `ShipStateBuilder`, `CombatPlayService`; сутність `CombatTrainingSessionEntity` і міграція `AddTraining` (лише схема: `combat_training_session`, `combat_battle.is_training`); налаштування `combat.training_ship_max`, `training_enemy_hold_share_min`, `training_enemy_formation_max`, `training_ttl_seconds` (з описами в адмінці); `TrainingBuilder` (перевірка налаштування, умовні флоти, випадковий ворог із зерна), `TrainingService` (огляд, старт, повтор, переривання, прибирання), `TrainingKeeper` (продовження сесії, підсумок, ознака ворога), `TrainingExpireHandler`; хуки в `CombatCycleService` (кінець бою тренування без наслідків, ворог не затримує фазу), `ScenarioDriver` (ворог завжди відсутній); `is_training` у відповідях списку боїв і перегляду; API: `GET /api/v1/combat/training`, `POST /api/v1/combat/training/{start,repeat,abort}`.
- Інше: виправлено кількість циклів у листі звіту (рішення 17).

**Тести (нові, сервер):** 8 у `BattleStartTests.Training`: огляд, відмови (чужий проєкт, порожній склад, понад ліміт, трюм, ескадрильї), старт без жодного рядка в таблицях флотів, бій до кінця з підсумком і без змін у флотах, кораблях, листах і складі, ворог не затримує фазу, повтор дає того самого ворога і лишає одну сесію, переривання прибирає всі рядки, прибирання сесії планувальником. Існуючий тест `BattleStartTests` змінено в одному рядку (конструктор `ShipStateBuilder` приймає `ICombatFleets`).

**Клієнт (виконано):**
- `api/trainingApi.ts` (огляд, старт, повтор, переривання; `training: TrainingApi` у `Api`, `App.tsx`, тестових підмінах і `test/trainingFakes.ts`); маршрут `routes.training` і пункт меню «Тренування»; тексти `i18n/trainingTexts.ts` (обидві мови), `config/training.ts`, стилі `styles/training.css`.
- Сторінка `pages/player/TrainingPage.tsx` з частинами `pages/player/training/{trainingDraft.ts,DesignRows,HoldTable,SquadronEditor,TrainingSummaryView}`: панелі «Ваша сторона» (кораблі зі кроками й ліміт, трюм зі снарядами лише від зброї обраних кораблів і дронами з вагою проти місткості, формація з ескадрильями, поведінкою, правилом цілей, місцем на карті розстановки з формацій і кількістю кораблів кожного проєкту) і «Ворог» (такий самий як мій або обрати кораблі, зерно й «Нове зерно»), картка останнього бою, стан без проєктів, стани завантаження й помилки, підсумок із двома таблицями.
- Екран бою 00069: позначка «Тренування» у смузі фази, кнопка «Перервати тренування», після кінця бою посилання на підсумок, а не на лист; назви деталей у панелі трюму беруться з каталогу будь-якого флоту гравця, коли флот тренування не в списку флотів. `isTraining` у типах `BattleView` і `ActiveBattle`.

**Тести (нові, клієнт):** `trainingDraft.test.ts` (8), `TrainingPage.test.tsx` (14: меню, збереження оболонки, список проєктів і одне читання сервера, ліміт і підказки, старт проти дзеркала з тілом запиту, вибір кораблів ворога й зерно, відмова сервера словами, снаряди лише від обраної зброї й вага дронів, ескадрильї, підсумок, нові налаштування з останнього бою, продовження й переривання, стан без проєктів, помилка читання), 3 у `CombatPage.test.tsx` (позначка й переривання, звичайний бій без позначки, підсумок після кінця). Оновлено один рядок у `ShellHeader.test.tsx` (новий пункт меню).

**Команди (клієнт):** `npx tsc -b` і `npm run build` без помилок (сторінка окремим чанком `TrainingPage`); `npm run lint` без нових попереджень (два старі); повний `npx vitest run`: 678 з 685 зелених, 7 червоних із відомого списку (Characteristics×4, OrderQueuesPage, ProductionPanel, ShipyardPage).

**Повний прогін серверних тестів** після сервера й клієнта 00074: 947 тестів, 936 зелених, 11 червоних: усі з відомого списку (NoGameTerms, CharacteristicNameScan, RequestCost, CurrencyDebt, Processes.An_order_keeps_the_real_levels, UpgradedLauncher, TechnologyReference, ChosenSeed, BalancedEconomy×3). Нових червоних немає; `dotnet build -c Release` і `dotnet format --verify-no-changes --no-restore` чисті.

**Дописано після перевірки автором (15.11.2026):** рішення 18–21 вище; сервер: `weapons` у проєктах огляду, перевірка часток у `TrainingBuilder`, наказ-просування ворога (`ScenarioOrders.WithAdvance`), виправлення `LoadDrones`; клієнт: блок «Зброя й підходящі снаряди», частки запасу в кожної ескадрильї, кнопки розподілу. Тести: сервер `A_training_carrier_with_drones_fights_a_whole_battle`, `The_training_enemy_orders_itself_to_go_for_the_player`, `A_training_side_may_take_a_thousand_ships`; клієнт: розподіл за магазинами, розподіл між ескадрильями, відмова за частки понад ціле.
