# Задача 00068 — Дизайн екрана бою, сценарію бою і звіту

> **Статус:** ✅ ВИКОНАНО 15.11.2026 (промпти в розділах 5–8; макети готові: `documentation/design/aetheris-battle-formations-scenario-report-html`)
> **Запит автора (12.11.2026):** задачі боїв з узгодженої логіки. Ця — макети до перенесення в клієнт.
> **Доповнення автора (20.11.2026):** поле бою має **3D-вигляд з-за корми**, кораблі — **псевдо-3D зображення** (кадри за ракурсами), не маркери; логіка бою лишається 2D (площина Z=0). Макети екрана бою переробляються під цей вигляд ([ui-art/03 §3.1](../ui-art/03-interfeis-boiu.md)).
> **Інструмент:** Claude Design (тип «Design»; візуальний макет на полотні). Чотири промпти; макети кладуться в `documentation/design/aetheris-combat`, `documentation/design/aetheris-combat-order`, `documentation/design/aetheris-combat-scenario`, `documentation/design/aetheris-combat-report`.
> **Спільно з:** та сама оболонка й стиль, що в [00016](00016-dyzain-storinky-planety.md)–[00019](00019-dyzain-ekrana-skladu.md), [00033](00033-dyzain-storinky-karty.md), [00044](00044-dyzain-storinok-verfi-ta-flotiv.md).
> **Основа правил:** [game-design/06](../game-design/06-kosmichni-boi.md) v1.0, [ui-art/03 Інтерфейс бою](../ui-art/03-interfeis-boiu.md) v0.3.
> **Документи стилю:** [ui-art/05 Єдиний стиль](../ui-art/05-yedynyi-styl-interfeisu.md), [ui-art/01 Візуальний стиль](../ui-art/01-vizualnyi-styl.md) (мальований 2D).
> **Макет-джерело оболонки:** `documentation/design/AETHERIS_4_pages`, `documentation/design/aetheris-map-html`, `documentation/design/AETHERIS_fleets`.

## 1. Мета

Макети чотирьох екранів:
1. **Екран бою** — поле, ескадрильї, накази на паузі, результат циклу (нові позиції, шар руху ворога), журнал.
2. **Сценарій бою флоту** — розстановка, поведінка ескадрилей, правила «якщо → то», шаблони.
3. **Формації флоту** — вкладка сторінки «Флоти» (див. [00071](00071-boiovyi-poriadok-flotu.md)): кілька формацій з перемикачем, у кожній ескадрильї, склад, розстановка в зоні, розподіл дронів і боєприпасів по кораблях; а на екрані бою у фазі розстановки — швидкий перемикач формацій.
4. **Звіт бою** — підсумок і перегляд бою (з листа).

## 2. Правила гри, які показує макет (✅ рішення автора 12.11.2026)

- Поле — **простір з вільними координатами (площина Z=0)** без клітинок і ліній; на ньому **планети** (закривають огляд і постріли) й **астероїдні поля** (зона, знижує виявлення, влучність і швидкість).
- **Вигляд 3D з-за корми** (✅ автор, 20.11.2026): камера позаду й вище своїх ескадрилей дивиться до ворожої зони, площина в перспективі; кораблі — **псевдо-3D зображення** за ракурсом (не маркери), далі — силует, ще далі — значок групи; кола дальності на площині — еліпси; режим «зверху» для тактичного огляду; логіка бою 2D, без відео й анімацій.
- **Зони розстановки** сторін; у фазі розстановки гравець перетягує свої ескадрильї в межах своєї зони.
- **Цикл:** пауза на накази (таймер 5–10 хв, кнопка «Готово») → розрахунок → поле показує нові позиції (**без відео й анімації**) → наступна пауза. На полі видно накази: стрілки маршрутів, лінії до цілей, значки поведінки й завдань. Шар «рух ворога» (перемикач) — сліди видимих ворожих ескадрилей за цикл. Лічильник «Цикл N з M».
- Гравець керує **ескадрильями** (поділ і об'єднання, ескадрилья з одного корабля можлива). Наказ ескадрильї: **маршрут з точок**, **поведінка** (зближатися / тримати дистанцію / стояти / супроводжувати), **правило пріоритету цілей**, **ціль фокусу**, **дрони** (запустити / відкликати).
- **Туман війни:** видно лише в дальності виявлення своїх кораблів; невидима зона затемнена; останні відомі позиції ворога — напівпрозорі.
- На ескадрильї: щит (насичення), броня/корпус, боєкомплект, кількість кораблів; для обраної — кола дальності зброї й радара.
- **Дрони** — рій біля носія.
- **Спільний трюм флоту** розкладається по кораблях автоматично; у фазі розстановки — панель зміни розподілу (дрони й боєприпаси по кораблях, зайнято / місткість).
- **Відступ** — маршрут за край поля.
- Звіт: втрати по проєктах, пошкоджені кораблі, зібрані уламки, переможець, «Переглянути бій».

## 3. Перелік полотен (artboards) і елементів

Розміри: ПК 1440×900, планшет 1024×768, мобільний 390×844. Кожне полотно — окремий стан.

На **всіх** полотнах екрана бою (і `report-view`) поле в перспективі з-за корми, кожен корабель — зображенням корпусу за ракурсом (LOD: зображення → силует → значок групи). Кожен стан бою (`combat-deploy`, `combat-orders`, `combat-result`, `combat-end`) має ще одне полотно в режимі «зверху» з суфіксом `-top` (`combat-deploy-top` тощо).

**Екран бою (ПК):**
1. `combat-deploy` — фаза розстановки: поле, зона своєї сторони (підсвічена), зона ворога (контур), ескадрильї як значки з числом кораблів; праворуч `FormationSwitcher` (кнопки-назви формацій, типова позначена) і `HoldPanel` (таблиця корабель × дрони/боєприпаси, «зайнято / місткість», «Автоматично»); вгорі `PhaseBar` (фаза, «Цикл 0 з 6», таймер, «Готово»).
2. `combat-orders` — фаза наказів: обрана ескадрилья з колами дальності зброї й радара, маршрут з точок (нумеровані), стрілка, лінія до цілі фокусу, значок поведінки; `SquadronPanel` (поведінка, правило, фокус, дрони, відступ, розділити/об'єднати).
3. `combat-result` — результат циклу: нові позиції, «мій рух» і «рух ворога» (перемикачі шарів), ослаблені «останні відомі» позиції, затемнений туман, значки знищень, `LogPanel` (текстовий журнал), `CycleBrowser` ◀ ▶.
4. `combat-end` — кінець бою: підсумок, кнопки «Звіт», «Повернутися на карту».
5. Стани компонентів ескадрильї: звичайна, обрана, пошкоджена (щит 0), ворожа видима, ворожа остання відома, відступаюча.

**Формації (вкладка флоту, ПК + мобільний):** `formations-list` (вкладки формацій, «+ Нова», «Копіювати…», «Зробити типовою», «Видалити»), `formations-squadrons` (список ескадрилей із кораблями, перетягування), `formations-zone` (міні-карта зони розстановки), `formations-hold` (повзунки розподілу).

**Сценарій (вкладка флоту):** `scenario-rules` (рядки «якщо → то», перетягування порядку), `scenario-templates`, `scenario-check` (результат перевірки).

**Звіт (лист):** `report-mail` (підсумок, таблиця втрат, уламки, кнопка «Переглянути бій»), `report-view` (екран бою в режимі перегляду).

**Мобільні:** `m-combat-orders` (поле на весь екран, нижня шухляда з вкладками «Накази / Формації / Трюм / Журнал»), `m-combat-result`.

## 4. Що зробити

0. **Набір зображень кораблів:** по одному кораблю кожного класу корпусу, 8–16 ракурсів навколо вертикалі, мальований 2D (ui-art/01), без нових кольорів; специфікація ракурсів (кількість, крок кута, напрям нульового ракурсу, розмір кадру, точка опори на площині) — у `documentation/design/aetheris-combat/README.md`.
1. Чотири промпти для Claude Design (по одному на: екран бою, формації, сценарій, звіт) уже в розділах 5–8, англійською, передати як є. Кожен самодостатній: містить правила розділу 2, перелік полотен розділу 3, оболонку без змін (точні значення шапки, меню, нижньої смужки, як у промптах 00016, 00044), токени й компоненти ui-art/05 і вимогу «жодної анімації й відео, лише статичні стани».
2. Для кожного промпта є блок «SIDE AND STATE COLORS»: кольори сторін і станів лише з наявних токенів (див. розділ 9).
3. Макети покласти в `documentation/design/aetheris-combat*` (HTML + zip), як попередні дизайни; додати файл `README.md` зі списком полотен і відповідністю компонентам клієнта 00069/00070 (імена з §2.1 00069). Це робить автор після Design.

## 5. Промпт 1 для Design: «Екран бою» (англійською, передати як є)

```
Design the BATTLE SCREEN of an online browser game called "AETHERIS" — the tactical screen a logged-in player opens when one of their fleets is in a battle (from the battle badge on a fleet, from the fleet page or from the list of battles). It is a static tactical map with panels: the player places squadrons, gives orders during the pause, and reads the result of every cycle. This is an in-game screen, not a landing page.

IMPORTANT: this screen shares its frame with the existing designs of the game (empire overview, planet, construction, research, storage, market, map, shipyard, fleets). Reuse the same shell exactly: the same top bar, the same left sidebar, the same bottom bar, the same panel, card, tab, dialog, table, chip and button components, the same spacing, radii, shadows and icon style. Only the middle area changes. The shell is described below so you match it precisely. Use ONLY the existing tokens: no new colors, fonts, radii, spacings or shadows.

CONTEXT OF THE GAME
AETHERIS is a free-to-play online 2D space strategy game in real time, with one shared universe for all players. The player develops planets, mines resources, designs and assembles spaceships, forms fleets and fights in tactical battles that are played in cycles: every cycle is a pause of 5-10 minutes in which both sides give orders, then the server calculates a segment of the battle and the field shows the NEW POSITIONS. There is NO video and NO animation in the battle: the field is a static tactical map. Timers run while the player is offline. Four playable races: Terran (gray metal and blue), Litari (amber and terracotta), Drakkuri (red and black), Veirani (white and cyan). Tone: light, with a military flavor.

THE SHELL (reproduce exactly, do not redesign)
TOP BAR, 64 px tall, sticky, background rgba(7,11,22,0.92) with a 1 px bottom border of rgba(160,190,255,0.16). From left to right: a small square brand mark plus the word "AETHERIS" in Inter Bold 18 px with +4% letter spacing; the player nickname in a rounded pill with a small race-colored glyph; a chip that reads "Standard" (or "Premium"); a centered row of resource counters, each a small icon plus a number in tabular-nums: Credits, Trade Currency, Energy; on the right three alert pills (incoming attack in danger red, battle in progress in danger red, storage full in warning yellow), a 44x44 mail icon button with a small accent badge, a 44x44 settings icon button and a 44x44 sign-out icon button, a 1 px vertical separator before the icon buttons.
LEFT SIDEBAR, 220 px wide, sticky under the top bar, background rgba(11,16,32,0.6) with a 1 px right border. Thirteen rows, 44 px tall, each with a 24x24 line icon and a label: Overview, Planet, Storage, Production, Shipyard, Fleets, Map, Research, Market, Ranking, Mail, Help, Settings. The active row ("Fleets" on this screen) gets an accent-tinted background, an accent-colored icon and label and a 3 px accent bar on its left edge. The rows for Battle and Clan do not exist yet: do not show them.
BOTTOM BAR, thin, full width: on the left a scrollable strip of small planet thumbnails (the current planet outlined in accent), on the right a chat text field with a 44x44 send button.
Icon style everywhere: line icons, 1.5 px stroke, 24x24 grid, color inherited from the text, always paired with a label or an aria-label.

STYLE TOKENS TO USE (the project tokens, do not invent others)
Backgrounds: bg-0 #070B16, bg-1 #0B1020, bg-2 #141B33 (cards, panels), bg-3 #1C2544 (raised, inputs), bg-card-in #0F1529. Borders: border rgba(160,190,255,0.16), border-strong rgba(160,190,255,0.28). Text: text-1 #E8EEFF, text-soft #C3CCE4, text-2 #9AA7C7 (never for important data). Accent #2EC4C4 (hover #4FDADA, text on accent #070B16). Danger #FF6B3D (text #FF8A66), success #4CD08A, warning #F2C14E. Resource and status colors that already exist: research #7FE0EE, energy #FFD84D, group-metal #A7B1C2, trade #B79CFF, nebula-label #C9B8FF. Font: Inter (Roboto, system-ui, Arial as fallbacks), headings 600/700, numbers with tabular-nums; sizes H1 56/34, H2 36/26, H3 22/20, body 16, small 13 (never smaller than 13). Spacing multiples of 4: 4, 8, 12, 16, 24, 32, 48, 64, 96. Radii: 6 (fields, chips), 10 (buttons), 12 (cards), 14 (large panels, modals), 999 (badges). Shadows: sm 0 1px 2px rgba(0,0,0,0.4), cta 0 8px 24px rgba(46,196,196,0.25), lg 0 24px 64px rgba(0,0,0,0.5). Buttons 44 px high (primary: accent fill; secondary: border only; ghost; danger only for irreversible actions), one primary button per screen. Inputs 44 px high on bg-3. Modals on bg-2 with radius 14, shadow lg, backdrop bg-0 at 70%, Esc and a close button, focus kept inside.

SIDE AND STATE COLORS (tokens only, always paired with a shape or a label, never color alone)
own side = accent; enemy side, visible now = danger; enemy, last known position = danger at 45% opacity with a dashed outline and a small hourglass glyph and the caption "seen in cycle N"; allied fleet that fights on my side = success; third party or neutral object = warning; unseen area (fog of war) = bg-0 at about 60% overlay with a soft edge; planet = bg-3 fill with a border-strong ring (it blocks sight and shots); asteroid field = a dotted border-strong ring with a faint text-2 speckle (it lowers detection, accuracy and speed); own deployment zone = accent at 10% fill with a 1 px dashed accent outline; enemy deployment zone = a danger outline only, no fill. Bars on a squadron: shield = research #7FE0EE, armor = group-metal #A7B1C2, hull = success, turning warning below 50% and danger below 25% (plus the number, so color is not the only carrier). Marker of a destroyed ship = a small danger cross icon.

REQUIREMENTS AND BEHAVIOR
- WCAG AA contrast for all text. Color is never the only carrier of information: always pair color with an icon shape or a text label.
- All numbers, timers and counters use tabular-nums, thousands separated by a thin space ("12 400").
- Every interactive element has visible states: hover, focus (a 2 px accent ring with 2 px offset), pressed, disabled (opacity 0.45 with the reason in a tooltip).
- Respect reduced motion. NO animation, NO video: draw only static states of the screen; do not draw motion trails other than the static track lines described.
- Loading is a skeleton, never an empty screen; every empty state has a short explanation and an action; errors say what happened in plain words and what to do, with no technical codes.
- Long English labels must not break the layout: columns grow, text wraps, nothing is truncated without a tooltip.
- UI copy in Ukrainian, short and clear for a newcomer, with an English variant of every heading, label and button; check that the English strings fit.
- All data are made-up placeholders: ship names, squadron names, numbers. No real people or brands.
- Two main layouts: desktop 1440-1920 px and mobile 360-430 px (plus a tablet 1024x768 where the canvas list says so). On mobile the left sidebar becomes a bottom tab bar. No horizontal page scrolling; tap targets at least 44x44 px.

Output a design-tokens table (colors, fonts, spacing, radii, shadows) and a list of the components you used with their states.

THE MAIN AREA (this is what you design)
A "phase bar" across the top of the main area: the phase name ("Deployment", "Orders", "Result"), "Cycle 2 of 6", a countdown timer in tabular-nums (for example "04:12") with a thin progress line, a "Ready" primary button (it turns into "Not ready" once pressed; when both sides are ready the pause ends at once) and a small "Leave to the map" ghost button.
Under it three columns on desktop: LEFT RAIL (about 280 px) "My squadrons": a card per squadron with a group icon, the name, the number of ships, three thin bars (shield, armor, hull) with numbers, an ammunition chip ("Rounds 62%") and a drones chip ("Drones 4/6") on carriers, and a status chip (Advancing / Keeping distance / Standing / Escorting / Retreating). CENTER: the BATTLE FIELD. RIGHT RAIL (about 280 px) "Visible enemies": rows with a hull-group icon, "Enemy ship #14", the position, and "seen now" or "seen in cycle 2"; clicking a row selects it on the field. Under the field a collapsible LOG PANEL, and a collapsible ORDERS PANEL for the selected squadron.

THE FIELD
The battle logic is flat (a plane), but the field is SHOWN IN 3D PERSPECTIVE FROM BEHIND THE STERN: the camera stands behind and above the player's own squadrons and looks toward the enemy zone, so the player sees the sterns of their own ships in the foreground and the enemy in the depth; far objects are smaller and closer to the horizon. NO grid cells and NO grid lines: a dark space background with a soft horizon and a few faint perspective reference marks on the plane only. On it: planets in the depth (they block sight and shots and hide the ships behind them), asteroid fields (zones on the plane that lower detection, accuracy and speed), the two deployment zones on the plane (own near the camera, enemy far away), and the SHIPS AS PAINTED PSEUDO-3D IMAGES of their hulls seen from the camera angle (not markers; level of detail by distance: image, then silhouette, then a group icon with a ship count badge), the three bars and an ammo mark on each squadron, a commander mark, and the fog of war (darkened unseen area; a previously seen enemy stays as a translucent "last known" image). Camera controls sit in a small cluster at the corner of the field: orbit (limited angle), zoom, pan, "Follow squadron", "Fit field", and a view switch "Stern view / Top view" (the top view looks almost straight down for a tactical overview). A small legend explains the side colors, the fog and the last-known icon. Everything is a static frame: NO animation.
When a squadron is selected: the weapon range and the radar range lie on the plane, so they are drawn as ELLIPSES in perspective (two different outlines with labels "Weapons 80" and "Radar 120"), its route as numbered points on the plane connected by a line with an arrow at the end, a line to the focus target, and a behavior badge near the ship.
ORDERS shown on the field for every own squadron: route arrows, lines to focus targets, behavior and task badges. Retreat is a route that leaves the field through its edge.

PANELS
DEPLOYMENT phase: the own zone is highlighted, the enemy zone is outlined; the player drags squadron icons inside the own zone (show the clamp at the zone edge). On the right a "FORMATION SWITCHER" (buttons with the names of the saved formations of every own fleet, the default one marked, "Save as the fleet order") and a "HOLD PANEL": a table of ships by columns (drones, each type of ammunition) with "used / capacity" per ship and for the fleet, a stepper in every cell, an "Automatic" button and an over-capacity error state.
ORDERS phase: a "SQUADRON PANEL": behavior (segmented control: Approach, Keep distance, Stand, Escort), target priority (select: Nearest, Weakest, Carriers, Drones, Strongest), focus target (shows the chosen enemy with a clear button, or "Click a visible enemy"), drones ("Launch" / "Recall" on carrier squadrons), "Retreat", "Split" and "Merge". Short note: "If you give no new orders, the previous ones stay in force."
RESULT phase (after the calculation): the field shows the new positions at once; two layer toggles "My movement" and "Enemy movement" draw the static track lines of the cycle (own in the own color, enemy in the enemy color, dashed), small danger cross marks show where ships were destroyed, a "LOG PANEL" lists text lines ("Squadron A -> Kraken: 4 torpedoes, 3 hit, shield -30%"), and a CYCLE BROWSER with "back" and "forward" arrows and "Cycle 2 of 6" lets the player look at earlier cycles (orders are locked in a past cycle). Layer toggles and the legend live in a "Layers" popover.
BATTLE END: a summary card over the field: winner or "Draw", losses of both sides (only what the player saw of the enemy), the collected debris, buttons "Report" (primary) and "Back to the map", and a note "The report is in your mail".

ARTBOARDS (each a separate static state)
1. combat-deploy (desktop 1440x900): deployment phase as above.
2. combat-orders (desktop): orders phase with one squadron selected, range circles, a route of four numbered points, a focus line, behavior badge, the squadron panel.
3. combat-result (desktop): result of cycle 2: new positions, last-known enemies, darkened fog, destruction marks, enemy movement layer on, log panel, cycle browser.
4. combat-end (desktop): the end-of-battle summary.
5. squadron-states (a sheet of the squadron component): normal, selected, damaged (shield 0), enemy visible, enemy last known, retreating.
6. combat-orders-tablet (1024x768): the same as 2 with the rails collapsed into tabs.
7. m-combat-orders (mobile 390x844): the field fills the screen, a bottom drawer with the tabs "Orders / Formations / Hold / Log"; the route is made by taps on the field.
8. m-combat-result (mobile): result of a cycle with the cycle browser and the layers toggle.
9. combat-deploy-top, combat-orders-top, combat-result-top, combat-end-top (desktop): the same four states in the top view (camera almost straight down), the ships as their images seen from above.
10. ship-angles (a sheet): one ship of every hull class drawn from 8 to 16 angles around the vertical, painted 2D in the game style, no new colors; label every frame with its angle.
```

## 6. Промпт 2 для Design: «Формації флоту» (англійською, передати як є)

```
Design the BATTLE FORMATIONS window of an online browser game called "AETHERIS". It is opened with the "Formations" button on the fleet panel of the FLEETS screen. A formation is a saved battle order of one fleet: how its ships are split into squadrons, where the squadrons stand in the deployment zone, their behavior, and what share of the common hold of drones and ammunition each squadron gets. The default formation is applied automatically when a battle starts. This is an in-game window over the fleets screen, not a battle screen.

IMPORTANT: this screen shares its frame with the existing designs of the game (empire overview, planet, construction, research, storage, market, map, shipyard, fleets). Reuse the same shell exactly: the same top bar, the same left sidebar, the same bottom bar, the same panel, card, tab, dialog, table, chip and button components, the same spacing, radii, shadows and icon style. Only the middle area changes. The shell is described below so you match it precisely. Use ONLY the existing tokens: no new colors, fonts, radii, spacings or shadows.

CONTEXT OF THE GAME
AETHERIS is a free-to-play online 2D space strategy game in real time, with one shared universe for all players. The player develops planets, mines resources, designs and assembles spaceships, forms fleets and fights in tactical battles that are played in cycles: every cycle is a pause of 5-10 minutes in which both sides give orders, then the server calculates a segment of the battle and the field shows the NEW POSITIONS. There is NO video and NO animation in the battle: the field is a static tactical map. Timers run while the player is offline. Four playable races: Terran (gray metal and blue), Litari (amber and terracotta), Drakkuri (red and black), Veirani (white and cyan). Tone: light, with a military flavor.

THE SHELL (reproduce exactly, do not redesign)
TOP BAR, 64 px tall, sticky, background rgba(7,11,22,0.92) with a 1 px bottom border of rgba(160,190,255,0.16). From left to right: a small square brand mark plus the word "AETHERIS" in Inter Bold 18 px with +4% letter spacing; the player nickname in a rounded pill with a small race-colored glyph; a chip that reads "Standard" (or "Premium"); a centered row of resource counters, each a small icon plus a number in tabular-nums: Credits, Trade Currency, Energy; on the right three alert pills (incoming attack in danger red, battle in progress in danger red, storage full in warning yellow), a 44x44 mail icon button with a small accent badge, a 44x44 settings icon button and a 44x44 sign-out icon button, a 1 px vertical separator before the icon buttons.
LEFT SIDEBAR, 220 px wide, sticky under the top bar, background rgba(11,16,32,0.6) with a 1 px right border. Thirteen rows, 44 px tall, each with a 24x24 line icon and a label: Overview, Planet, Storage, Production, Shipyard, Fleets, Map, Research, Market, Ranking, Mail, Help, Settings. The active row ("Fleets" on this screen) gets an accent-tinted background, an accent-colored icon and label and a 3 px accent bar on its left edge. The rows for Battle and Clan do not exist yet: do not show them.
BOTTOM BAR, thin, full width: on the left a scrollable strip of small planet thumbnails (the current planet outlined in accent), on the right a chat text field with a 44x44 send button.
Icon style everywhere: line icons, 1.5 px stroke, 24x24 grid, color inherited from the text, always paired with a label or an aria-label.

STYLE TOKENS TO USE (the project tokens, do not invent others)
Backgrounds: bg-0 #070B16, bg-1 #0B1020, bg-2 #141B33 (cards, panels), bg-3 #1C2544 (raised, inputs), bg-card-in #0F1529. Borders: border rgba(160,190,255,0.16), border-strong rgba(160,190,255,0.28). Text: text-1 #E8EEFF, text-soft #C3CCE4, text-2 #9AA7C7 (never for important data). Accent #2EC4C4 (hover #4FDADA, text on accent #070B16). Danger #FF6B3D (text #FF8A66), success #4CD08A, warning #F2C14E. Resource and status colors that already exist: research #7FE0EE, energy #FFD84D, group-metal #A7B1C2, trade #B79CFF, nebula-label #C9B8FF. Font: Inter (Roboto, system-ui, Arial as fallbacks), headings 600/700, numbers with tabular-nums; sizes H1 56/34, H2 36/26, H3 22/20, body 16, small 13 (never smaller than 13). Spacing multiples of 4: 4, 8, 12, 16, 24, 32, 48, 64, 96. Radii: 6 (fields, chips), 10 (buttons), 12 (cards), 14 (large panels, modals), 999 (badges). Shadows: sm 0 1px 2px rgba(0,0,0,0.4), cta 0 8px 24px rgba(46,196,196,0.25), lg 0 24px 64px rgba(0,0,0,0.5). Buttons 44 px high (primary: accent fill; secondary: border only; ghost; danger only for irreversible actions), one primary button per screen. Inputs 44 px high on bg-3. Modals on bg-2 with radius 14, shadow lg, backdrop bg-0 at 70%, Esc and a close button, focus kept inside.

SIDE AND STATE COLORS (tokens only, always paired with a shape or a label, never color alone)
own side = accent; enemy side, visible now = danger; enemy, last known position = danger at 45% opacity with a dashed outline and a small hourglass glyph and the caption "seen in cycle N"; allied fleet that fights on my side = success; third party or neutral object = warning; unseen area (fog of war) = bg-0 at about 60% overlay with a soft edge; planet = bg-3 fill with a border-strong ring (it blocks sight and shots); asteroid field = a dotted border-strong ring with a faint text-2 speckle (it lowers detection, accuracy and speed); own deployment zone = accent at 10% fill with a 1 px dashed accent outline; enemy deployment zone = a danger outline only, no fill. Bars on a squadron: shield = research #7FE0EE, armor = group-metal #A7B1C2, hull = success, turning warning below 50% and danger below 25% (plus the number, so color is not the only carrier). Marker of a destroyed ship = a small danger cross icon.

REQUIREMENTS AND BEHAVIOR
- WCAG AA contrast for all text. Color is never the only carrier of information: always pair color with an icon shape or a text label.
- All numbers, timers and counters use tabular-nums, thousands separated by a thin space ("12 400").
- Every interactive element has visible states: hover, focus (a 2 px accent ring with 2 px offset), pressed, disabled (opacity 0.45 with the reason in a tooltip).
- Respect reduced motion. NO animation, NO video: draw only static states of the screen; do not draw motion trails other than the static track lines described.
- Loading is a skeleton, never an empty screen; every empty state has a short explanation and an action; errors say what happened in plain words and what to do, with no technical codes.
- Long English labels must not break the layout: columns grow, text wraps, nothing is truncated without a tooltip.
- UI copy in Ukrainian, short and clear for a newcomer, with an English variant of every heading, label and button; check that the English strings fit.
- All data are made-up placeholders: ship names, squadron names, numbers. No real people or brands.
- Two main layouts: desktop 1440-1920 px and mobile 360-430 px (plus a tablet 1024x768 where the canvas list says so). On mobile the left sidebar becomes a bottom tab bar. No horizontal page scrolling; tap targets at least 44x44 px.

Output a design-tokens table (colors, fonts, spacing, radii, shadows) and a list of the components you used with their states.

THE WINDOW (this is what you design)
A large modal on desktop (about 860 px wide, scrollable inside), a full-screen sheet on mobile. Title "Fleet formations" with a counter "Formations: 2 of 3" (the limit comes from the settings) and a close button; a primary "Save" button in the footer.
TABS OF FORMATIONS: a tab per formation with its name, the default one marked with a chip "default"; a formation without a name shows the text "Main" (an unnamed formation is stored with an empty name and the client shows the default text). Under the tabs a row of secondary buttons: "New", "Copy", "Copy from another fleet" (a select of the player's other fleets, then buttons with the names of their formations), "Make default", "Delete" (disabled for the default one, with the reason).
FORMATION NAME: a field with the placeholder "Main" (40 characters at most).
DEPLOYMENT MAP: a compact 2:1 map of the deployment zone of the fleet. The horizontal axis is the edge the fleet stands at, the vertical axis is the depth with the OWN EDGE AT THE BOTTOM (marked with an accent line). Every squadron is a numbered round marker that the player drags; the markers can also be moved with the arrow keys (draw the focus ring). Next to the map the same place as two number fields per squadron ("across" and "depth", 0 to 1).
SQUADRONS: a card (fieldset) per squadron, titled "Squadron 1" etc., with: a name field (placeholder "Squadron 1"); a select "Behavior" (Approach, Keep distance, Stand, Escort); a select "Target priority" (Nearest, Weakest, Carriers, Drones, Strongest); the two deployment fields; the list "Ships of the squadron" where every ship is a row with a drag handle, the ship name and a small select "Move to squadron…" (drag and drop between the squadron cards, and the select as the keyboard alternative; show the drop highlight on the target card); buttons "Split" (the second half of the ships goes to a new squadron), "Merge into the previous one", "Remove the empty squadron"; the block "Share of the common hold": a row per drone type and per ammunition type of the fleet hold with a percent field and a thin bar. Under all the cards an error banner "The shares of one kind of stock in all the squadrons together are more than the whole stock" (shown when the sum is over 100%), a counter of the stock used, and a button "Add a squadron" (disabled with the reason at the squadron limit).
A conflict banner: "The formation was changed elsewhere. Close the window and open it again." A hint line: "A ship can be dragged into another squadron." Every ship of the fleet must be in exactly one squadron; the Save button is disabled with the reason when it is not so.

ARTBOARDS (each a separate static state)
1. formations-list (desktop): the tabs, the buttons row, the name field, the map and one squadron collapsed.
2. formations-squadrons (desktop): three squadrons with ships, one ship being dragged over another card (drop highlight).
3. formations-zone (desktop): the deployment map with three markers, one focused, plus the number fields.
4. formations-hold (desktop): the hold shares of two squadrons, drone and ammo rows with percent fields, the over-100% error state.
5. formations-states: the window with an unnamed formation ("Main"), the conflict banner, the disabled Save with a reason, the loading skeleton.
6. m-formations (mobile 390x844): the full-screen sheet with the tabs as horizontally scrollable chips, the squadron cards stacked, the map above them.
```

## 7. Промпт 3 для Design: «Сценарій бою» (англійською, передати як є)

```
Design the BATTLE SCENARIO tab of an online browser game called "AETHERIS". It is a tab of the FLEETS screen: "Battle scenario". It tells the server how the fleet fights when the player is OFFLINE. The scenario is the default battle formation of the fleet (set in the Formations window, not here) PLUS ordered rules of the form "IF condition THEN action". The rules are checked in turn at the start of every orders phase for a side that gave no orders; the first rule that fires acts, and the same rule does not fire twice in one cycle. A player who appears takes control from the next pause. This is an in-game screen part, not a battle screen.

IMPORTANT: this screen shares its frame with the existing designs of the game (empire overview, planet, construction, research, storage, market, map, shipyard, fleets). Reuse the same shell exactly: the same top bar, the same left sidebar, the same bottom bar, the same panel, card, tab, dialog, table, chip and button components, the same spacing, radii, shadows and icon style. Only the middle area changes. The shell is described below so you match it precisely. Use ONLY the existing tokens: no new colors, fonts, radii, spacings or shadows.

CONTEXT OF THE GAME
AETHERIS is a free-to-play online 2D space strategy game in real time, with one shared universe for all players. The player develops planets, mines resources, designs and assembles spaceships, forms fleets and fights in tactical battles that are played in cycles: every cycle is a pause of 5-10 minutes in which both sides give orders, then the server calculates a segment of the battle and the field shows the NEW POSITIONS. There is NO video and NO animation in the battle: the field is a static tactical map. Timers run while the player is offline. Four playable races: Terran (gray metal and blue), Litari (amber and terracotta), Drakkuri (red and black), Veirani (white and cyan). Tone: light, with a military flavor.

THE SHELL (reproduce exactly, do not redesign)
TOP BAR, 64 px tall, sticky, background rgba(7,11,22,0.92) with a 1 px bottom border of rgba(160,190,255,0.16). From left to right: a small square brand mark plus the word "AETHERIS" in Inter Bold 18 px with +4% letter spacing; the player nickname in a rounded pill with a small race-colored glyph; a chip that reads "Standard" (or "Premium"); a centered row of resource counters, each a small icon plus a number in tabular-nums: Credits, Trade Currency, Energy; on the right three alert pills (incoming attack in danger red, battle in progress in danger red, storage full in warning yellow), a 44x44 mail icon button with a small accent badge, a 44x44 settings icon button and a 44x44 sign-out icon button, a 1 px vertical separator before the icon buttons.
LEFT SIDEBAR, 220 px wide, sticky under the top bar, background rgba(11,16,32,0.6) with a 1 px right border. Thirteen rows, 44 px tall, each with a 24x24 line icon and a label: Overview, Planet, Storage, Production, Shipyard, Fleets, Map, Research, Market, Ranking, Mail, Help, Settings. The active row ("Fleets" on this screen) gets an accent-tinted background, an accent-colored icon and label and a 3 px accent bar on its left edge. The rows for Battle and Clan do not exist yet: do not show them.
BOTTOM BAR, thin, full width: on the left a scrollable strip of small planet thumbnails (the current planet outlined in accent), on the right a chat text field with a 44x44 send button.
Icon style everywhere: line icons, 1.5 px stroke, 24x24 grid, color inherited from the text, always paired with a label or an aria-label.

STYLE TOKENS TO USE (the project tokens, do not invent others)
Backgrounds: bg-0 #070B16, bg-1 #0B1020, bg-2 #141B33 (cards, panels), bg-3 #1C2544 (raised, inputs), bg-card-in #0F1529. Borders: border rgba(160,190,255,0.16), border-strong rgba(160,190,255,0.28). Text: text-1 #E8EEFF, text-soft #C3CCE4, text-2 #9AA7C7 (never for important data). Accent #2EC4C4 (hover #4FDADA, text on accent #070B16). Danger #FF6B3D (text #FF8A66), success #4CD08A, warning #F2C14E. Resource and status colors that already exist: research #7FE0EE, energy #FFD84D, group-metal #A7B1C2, trade #B79CFF, nebula-label #C9B8FF. Font: Inter (Roboto, system-ui, Arial as fallbacks), headings 600/700, numbers with tabular-nums; sizes H1 56/34, H2 36/26, H3 22/20, body 16, small 13 (never smaller than 13). Spacing multiples of 4: 4, 8, 12, 16, 24, 32, 48, 64, 96. Radii: 6 (fields, chips), 10 (buttons), 12 (cards), 14 (large panels, modals), 999 (badges). Shadows: sm 0 1px 2px rgba(0,0,0,0.4), cta 0 8px 24px rgba(46,196,196,0.25), lg 0 24px 64px rgba(0,0,0,0.5). Buttons 44 px high (primary: accent fill; secondary: border only; ghost; danger only for irreversible actions), one primary button per screen. Inputs 44 px high on bg-3. Modals on bg-2 with radius 14, shadow lg, backdrop bg-0 at 70%, Esc and a close button, focus kept inside.

SIDE AND STATE COLORS (tokens only, always paired with a shape or a label, never color alone)
own side = accent; enemy side, visible now = danger; enemy, last known position = danger at 45% opacity with a dashed outline and a small hourglass glyph and the caption "seen in cycle N"; allied fleet that fights on my side = success; third party or neutral object = warning; unseen area (fog of war) = bg-0 at about 60% overlay with a soft edge; planet = bg-3 fill with a border-strong ring (it blocks sight and shots); asteroid field = a dotted border-strong ring with a faint text-2 speckle (it lowers detection, accuracy and speed); own deployment zone = accent at 10% fill with a 1 px dashed accent outline; enemy deployment zone = a danger outline only, no fill. Bars on a squadron: shield = research #7FE0EE, armor = group-metal #A7B1C2, hull = success, turning warning below 50% and danger below 25% (plus the number, so color is not the only carrier). Marker of a destroyed ship = a small danger cross icon.

REQUIREMENTS AND BEHAVIOR
- WCAG AA contrast for all text. Color is never the only carrier of information: always pair color with an icon shape or a text label.
- All numbers, timers and counters use tabular-nums, thousands separated by a thin space ("12 400").
- Every interactive element has visible states: hover, focus (a 2 px accent ring with 2 px offset), pressed, disabled (opacity 0.45 with the reason in a tooltip).
- Respect reduced motion. NO animation, NO video: draw only static states of the screen; do not draw motion trails other than the static track lines described.
- Loading is a skeleton, never an empty screen; every empty state has a short explanation and an action; errors say what happened in plain words and what to do, with no technical codes.
- Long English labels must not break the layout: columns grow, text wraps, nothing is truncated without a tooltip.
- UI copy in Ukrainian, short and clear for a newcomer, with an English variant of every heading, label and button; check that the English strings fit.
- All data are made-up placeholders: ship names, squadron names, numbers. No real people or brands.
- Two main layouts: desktop 1440-1920 px and mobile 360-430 px (plus a tablet 1024x768 where the canvas list says so). On mobile the left sidebar becomes a bottom tab bar. No horizontal page scrolling; tap targets at least 44x44 px.

Output a design-tokens table (colors, fonts, spacing, radii, shadows) and a list of the components you used with their states.

THE TAB (this is what you design)
Header: the fleet name, a short explanation "The fleet fights by these rules when you are not in the game" and a link-button "Edit formations" that opens the formations window. A counter "Rules: 3 of 8" (the limit comes from the settings) and the name of the applied template as a chip ("Cautious" or "Own rules").
RULE LIST: an ordered list of rows with a drag handle on the left and the number of the rule. A row is: a select "Condition" (Force ratio, Own losses %, Cycle number, Carriers visible, Drones visible, Squadron shield below %), a select "Operator" (<, <=, >, >=, =), a number field "Value" (with its unit shown: x, %, cycle), an arrow glyph and the word "then", a select "Action" (Apply formation, Retreat the whole fleet, Retreat a squadron, Set behavior, Set target priority, Launch or recall drones) and, depending on the action, one or two more selects (a formation of this fleet, a squadron, a behavior, a target priority). Every row has "Remove". The rows can be reordered by dragging (show the dragged state and the drop line). A line of text under each row spells the rule in words: "If own losses are more than 50% — retreat the whole fleet". The action "Apply formation" is allowed only in the deployment phase: show it with a small note. A button "Add a rule" (disabled with the reason at the limit).
TEMPLATES: a button "Template…" opens a picker of ready templates ("Aggressive", "Cautious", "Save the fleet") as cards with a name, a one-line description and the list of the rules they contain; applying one copies the rules into the list and asks for confirmation when the list is not empty. A new fleet starts with "Cautious".
CHECK: a button "Check" runs the scenario on the server against a test opponent (a select: "Mirror", "Weaker", "Stronger"); the result panel shows the outcome (Victory / Defeat / Draw chip), "Own losses 34%", "Cycles: 4", and a short note about the limit "One check in a few minutes". While running: a spinner state; too early: a disabled state with the reason.
SAVE: a primary "Save" button, the "unsaved changes" chip, a conflict banner ("The scenario was changed elsewhere") and validation errors under the faulty rows ("The value is out of range", "The formation does not belong to this fleet", "Too many rules").
EMPTY STATE: no rules yet — a short explanation and the button "Choose a template".

ARTBOARDS (each a separate static state)
1. scenario-rules (desktop 1440x900): the tab with the "Cautious" template: three rules, one row in the dragged state, the counter and Save.
2. scenario-templates (desktop): the template picker over the tab, the confirmation to replace the rules.
3. scenario-check (desktop): the result panel after a check, plus the running and the too-early states.
4. scenario-errors (desktop): validation errors, the conflict banner, the empty state.
5. m-scenario (mobile 390x844): the rows become cards with the fields stacked, the drag handle on the card header, a sticky bottom bar with "Save".
```

## 8. Промпт 4 для Design: «Звіт бою» (англійською, передати як є)

```
Design the BATTLE REPORT of an online browser game called "AETHERIS": the system letter that both sides of a battle receive in the MAIL screen, and the view mode of the battle opened from it. The letter summarizes what happened and what is left: losses, damaged ships (which can be repaired in the shipyard), debris the squadrons collected, the winner. The view mode is the battle screen without orders and without a timer, where the player steps through the cycles of a finished battle. This is an in-game screen, not a landing page.

IMPORTANT: this screen shares its frame with the existing designs of the game (empire overview, planet, construction, research, storage, market, map, shipyard, fleets). Reuse the same shell exactly: the same top bar, the same left sidebar, the same bottom bar, the same panel, card, tab, dialog, table, chip and button components, the same spacing, radii, shadows and icon style. Only the middle area changes. The shell is described below so you match it precisely. Use ONLY the existing tokens: no new colors, fonts, radii, spacings or shadows.

CONTEXT OF THE GAME
AETHERIS is a free-to-play online 2D space strategy game in real time, with one shared universe for all players. The player develops planets, mines resources, designs and assembles spaceships, forms fleets and fights in tactical battles that are played in cycles: every cycle is a pause of 5-10 minutes in which both sides give orders, then the server calculates a segment of the battle and the field shows the NEW POSITIONS. There is NO video and NO animation in the battle: the field is a static tactical map. Timers run while the player is offline. Four playable races: Terran (gray metal and blue), Litari (amber and terracotta), Drakkuri (red and black), Veirani (white and cyan). Tone: light, with a military flavor.

THE SHELL (reproduce exactly, do not redesign)
TOP BAR, 64 px tall, sticky, background rgba(7,11,22,0.92) with a 1 px bottom border of rgba(160,190,255,0.16). From left to right: a small square brand mark plus the word "AETHERIS" in Inter Bold 18 px with +4% letter spacing; the player nickname in a rounded pill with a small race-colored glyph; a chip that reads "Standard" (or "Premium"); a centered row of resource counters, each a small icon plus a number in tabular-nums: Credits, Trade Currency, Energy; on the right three alert pills (incoming attack in danger red, battle in progress in danger red, storage full in warning yellow), a 44x44 mail icon button with a small accent badge, a 44x44 settings icon button and a 44x44 sign-out icon button, a 1 px vertical separator before the icon buttons.
LEFT SIDEBAR, 220 px wide, sticky under the top bar, background rgba(11,16,32,0.6) with a 1 px right border. Thirteen rows, 44 px tall, each with a 24x24 line icon and a label: Overview, Planet, Storage, Production, Shipyard, Fleets, Map, Research, Market, Ranking, Mail, Help, Settings. The active row ("Mail" on this screen) gets an accent-tinted background, an accent-colored icon and label and a 3 px accent bar on its left edge. The rows for Battle and Clan do not exist yet: do not show them.
BOTTOM BAR, thin, full width: on the left a scrollable strip of small planet thumbnails (the current planet outlined in accent), on the right a chat text field with a 44x44 send button.
Icon style everywhere: line icons, 1.5 px stroke, 24x24 grid, color inherited from the text, always paired with a label or an aria-label.

STYLE TOKENS TO USE (the project tokens, do not invent others)
Backgrounds: bg-0 #070B16, bg-1 #0B1020, bg-2 #141B33 (cards, panels), bg-3 #1C2544 (raised, inputs), bg-card-in #0F1529. Borders: border rgba(160,190,255,0.16), border-strong rgba(160,190,255,0.28). Text: text-1 #E8EEFF, text-soft #C3CCE4, text-2 #9AA7C7 (never for important data). Accent #2EC4C4 (hover #4FDADA, text on accent #070B16). Danger #FF6B3D (text #FF8A66), success #4CD08A, warning #F2C14E. Resource and status colors that already exist: research #7FE0EE, energy #FFD84D, group-metal #A7B1C2, trade #B79CFF, nebula-label #C9B8FF. Font: Inter (Roboto, system-ui, Arial as fallbacks), headings 600/700, numbers with tabular-nums; sizes H1 56/34, H2 36/26, H3 22/20, body 16, small 13 (never smaller than 13). Spacing multiples of 4: 4, 8, 12, 16, 24, 32, 48, 64, 96. Radii: 6 (fields, chips), 10 (buttons), 12 (cards), 14 (large panels, modals), 999 (badges). Shadows: sm 0 1px 2px rgba(0,0,0,0.4), cta 0 8px 24px rgba(46,196,196,0.25), lg 0 24px 64px rgba(0,0,0,0.5). Buttons 44 px high (primary: accent fill; secondary: border only; ghost; danger only for irreversible actions), one primary button per screen. Inputs 44 px high on bg-3. Modals on bg-2 with radius 14, shadow lg, backdrop bg-0 at 70%, Esc and a close button, focus kept inside.

SIDE AND STATE COLORS (tokens only, always paired with a shape or a label, never color alone)
own side = accent; enemy side, visible now = danger; enemy, last known position = danger at 45% opacity with a dashed outline and a small hourglass glyph and the caption "seen in cycle N"; allied fleet that fights on my side = success; third party or neutral object = warning; unseen area (fog of war) = bg-0 at about 60% overlay with a soft edge; planet = bg-3 fill with a border-strong ring (it blocks sight and shots); asteroid field = a dotted border-strong ring with a faint text-2 speckle (it lowers detection, accuracy and speed); own deployment zone = accent at 10% fill with a 1 px dashed accent outline; enemy deployment zone = a danger outline only, no fill. Bars on a squadron: shield = research #7FE0EE, armor = group-metal #A7B1C2, hull = success, turning warning below 50% and danger below 25% (plus the number, so color is not the only carrier). Marker of a destroyed ship = a small danger cross icon.

REQUIREMENTS AND BEHAVIOR
- WCAG AA contrast for all text. Color is never the only carrier of information: always pair color with an icon shape or a text label.
- All numbers, timers and counters use tabular-nums, thousands separated by a thin space ("12 400").
- Every interactive element has visible states: hover, focus (a 2 px accent ring with 2 px offset), pressed, disabled (opacity 0.45 with the reason in a tooltip).
- Respect reduced motion. NO animation, NO video: draw only static states of the screen; do not draw motion trails other than the static track lines described.
- Loading is a skeleton, never an empty screen; every empty state has a short explanation and an action; errors say what happened in plain words and what to do, with no technical codes.
- Long English labels must not break the layout: columns grow, text wraps, nothing is truncated without a tooltip.
- UI copy in Ukrainian, short and clear for a newcomer, with an English variant of every heading, label and button; check that the English strings fit.
- All data are made-up placeholders: ship names, squadron names, numbers. No real people or brands.
- Two main layouts: desktop 1440-1920 px and mobile 360-430 px (plus a tablet 1024x768 where the canvas list says so). On mobile the left sidebar becomes a bottom tab bar. No horizontal page scrolling; tap targets at least 44x44 px.

Output a design-tokens table (colors, fonts, spacing, radii, shadows) and a list of the components you used with their states.

THE LETTER (this is what you design, in the mail screen: the folders and the list on the left, the letter on the right, as in the existing mail design)
The letter title "Battle report" with the place and time ("Sector 3 · System Lyra, 14 Nov 2026, 18:42") and a chip with the category "Reports". A result banner: "Victory" (success) / "Defeat" (danger) / "Draw" (warning) with an icon and the text, "You fought as the attacker" or "...as the defender", "Cycles: 4 of 6".
TABLE OF YOUR LOSSES: rows by ship design: design name, hull class chip, count lost, crew lost; a total row. Under it the line "Destroyed ships are lost for good together with their crew."
DAMAGED SHIPS: a list of ships that survived with damage: ship name, design, a hull bar with percent and a small chips row (modules destroyed: 2). A button "Repair in the shipyard" that opens the shipyard screen. A note "Repair costs a share of the assembly cost and takes time; destroyed modules are replaced with whole ones from the parts storage."
DEBRIS COLLECTED: resource rows with an icon, a name and an amount (only what the "Debris collector" modules picked up during the battle); an empty state "No debris was collected". A note "Debris that was not collected is gone after the battle."
ENEMY LOSSES (only what you saw): counts by hull type with the caption "Only ships you saw are counted."; no details about invisible enemy ships.
FLEET RESULT: the fleets that left the battle and where they stand now; a fleet that was destroyed is marked (a danger cross and the text "Fleet lost").
Buttons: "View the battle" (primary), "Open the fleets", and "Back to mail".

THE VIEW MODE (the battle screen, same as the live battle screen but read-only)
A banner "Viewing a finished battle: orders are not available". The phase bar shows "Cycle 3 of 4" and the cycle browser with back and forward arrows over cycles 0..N, no timer and no Ready button. The field shows the positions of the chosen cycle, the layers "My movement" and "Enemy movement" as static track lines, the fog and the last-known enemies, destruction marks, and the log panel with the text lines of that cycle. Only what the player's side could see is drawn. The side and state colors are the same as in the live screen.

ARTBOARDS (each a separate static state)
1. report-mail (desktop 1440x900): the mail screen with the report letter open: victory, a losses table, two damaged ships, debris rows, enemy losses, fleet result.
2. report-mail-states (desktop): defeat with a lost fleet, a draw, no debris, no damaged ships.
3. report-view (desktop): the view mode at cycle 2 with the enemy movement layer on and the log panel. The field is the same as on the battle screen: 3D perspective from behind the stern, ships as painted pseudo-3D images, range circles as ellipses on the plane, no animation.
4. m-report-mail (mobile 390x844): the letter as one column with the tables turned into cards.
5. m-report-view (mobile): the view mode with the cycle browser and the layers toggle.
```

## 9. Рішення

1. **Кольори сторін лише з наявних токенів** (ui-art/05 §3, `client/src/styles/tokens.css`): своя сторона `accent`; ворог, якого видно, `danger`; ворог за останньою відомою позицією `danger` з прозорістю 45 %, пунктирним контуром і підписом «seen in cycle N»; союзник `success`; нейтральне й третя сторона `warning`; туман `bg-0` із прозорістю близько 60 %; планета `bg-3` із кільцем `border-strong`; астероїдне поле пунктирне кільце `border-strong`; своя зона розстановки `accent` 10 % із пунктиром, ворожа лише контур `danger`. Смуги ескадрильї: щит `research`, броня `group-metal`, корпус `success` → `warning` нижче 50 % → `danger` нижче 25 % (з числом). Колір ніколи не єдиний носій.
2. **Назви компонентів у промптах збігаються з 00069 §2.1:** `PhaseBar`, `FormationSwitcher`, `HoldPanel`, `SquadronPanel`, `LogPanel`, `CycleBrowser`, `LayerToggles`; формації відповідають уже зробленому вікну 00071 (`FormationsDialog`, `DeploymentMap`), сценарій і звіт — 00070.
3. **Оболонка:** активний пункт меню на екрані бою, формаціях і сценарії «Fleets» (бій відкривається з флоту), на звіті «Mail»; рядків «Battle» і «Clan» у меню немає (як у 00016).
4. **Формації:** промпт описує те, що вже працює в клієнті (вкладки, нова, копія, копія з іншого флоту, типова, видалення, карта зони з перетягуванням і клавішами, ескадрильї з перетягуванням кораблів, «Розділити», «Об’єднати», частки трюму); формація й ескадрилья без назви показують текст за замовчуванням, бо сервер зберігає порожню назву.
5. **Звіт:** показує те, що дає задача 00066: втрати за проєктами й екіпаж, пошкоджені кораблі (з кнопкою «Ремонт на верфі»), зібрані уламки, втрати ворога лише з видимого, долю флотів.
6. **Полотна:** розміри ПК 1440×900, планшет 1024×768 (лише для бою), мобільний 390×844; на кожен промпт свій перелік полотен.

## 10. Критерії приймання

1. Макети показують усі елементи розділів 2 і 3 та полотна кожного з чотирьох промптів.
2. Стиль і оболонка збігаються з попередніми макетами (00016, 00017, 00018, 00019, 00033, 00044); нових кольорів, шрифтів і відступів немає.
3. Кожне полотно відповідає компоненту клієнта за списком у `README.md`.
4. Екран бою показаний з-за корми в перспективі, кораблі — псевдо-3D зображення за ракурсом (LOD до силуету й значка групи), кожен стан має полотно в режимі «зверху» (`*-top`), набір ракурсів кораблів описаний у `documentation/design/aetheris-combat/README.md`.

## 11. Результат виконання

Промпти підготовлено (розділи 5–8), автор зробив макети в Claude Design і поклав їх в одну папку `documentation/design/aetheris-battle-formations-scenario-report-html` (замість чотирьох папок `aetheris-combat*` із розділу 4): `index.html` з переліком і чотири групи з власним CSS і токенами в `:root`.

| Група | Полотна |
|---|---|
| `battle/` (бій) | розстановка, накази, результат циклу, завершення, планшет (накази), мобільний (накази, результат), англійська (накази) |
| `formations/` (формації) | список і копіювання, ескадрильї з перетягуванням, карта розстановки, частки трюму, конфлікт і безіменна формація, завантаження, мобільний (список, ескадрильї), англійська (трюм) |
| `scenario/` (сценарій) | правила, шаблони, перевірка (звичайна, триває, зарано), помилки, порожній сценарій, мобільний (огляд, правила), англійська (помилки) |
| `report/` (звіт у пошті й перегляд бою) | перемога, поразка (флот втрачено, без уламків), нічия (без пошкоджених), англійська, мобільний, перегляд бою (ПК і мобільний) |

Макети додано в репозиторій комітом `593f55f`. Задачі 00069 і 00070 більше не чекають макетів: залежність від 00068 знято.
