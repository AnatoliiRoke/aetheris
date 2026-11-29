/**
 * Ukrainian descriptions of the configuration parameters (task 00009, decision 13), by the
 * localisation key `config.<parameter key>.description`. The English description of the seed
 * stays the fallback. A new parameter brings its Ukrainian description here; a server test
 * checks that every parameter of the seed has one.
 */
export const configDescriptionsUk: Record<string, string> = {
  'config.test.hello_multiplier.description': 'Нейтральний приклад параметра для тестів конфігурації.',
  'config.test.echo.max_length.description': 'Найбільша довжина повідомлення нейтральної команди «echo».',

  'config.security.password.min_length.description': 'Найменша довжина пароля.',
  'config.security.password.max_length.description': 'Найбільша довжина пароля.',
  'config.security.password.min_unique_chars.description': 'Найменша кількість різних символів у паролі.',
  'config.security.password.require_digit.description': 'Чи має пароль містити цифру: 1 або 0.',
  'config.security.password.require_uppercase.description': 'Чи має пароль містити велику літеру: 1 або 0.',
  'config.security.password.hash_iterations.description': 'Кількість ітерацій PBKDF2 для хешу пароля; читається під час старту.',
  'config.security.account.email_max_length.description': 'Найбільша довжина адреси email.',
  'config.security.account.token_max_length.description': 'Найбільша довжина токена підтвердження чи скидання пароля.',
  'config.security.login.max_failed_attempts.description': 'Невдалі входи поспіль, після яких акаунт блокується.',
  'config.security.login.ip_max_failed_attempts.description': 'Невдалі входи поспіль з однієї IP-адреси, після яких вона блокується.',
  'config.security.login.lockout_minutes.description': 'Скільки хвилин заблокований акаунт чи IP-адреса лишаються заблокованими.',
  'config.security.session.access_minutes.description': 'Тривалість життя cookie сесії, у хвилинах.',
  'config.security.session.refresh_days.description': 'Тривалість життя токена оновлення, у днях.',
  'config.security.session.remember_days.description': 'Тривалість сесії з «запам’ятати мене», у днях.',
  'config.security.session.stamp_check_seconds.description': 'Як часто cookie сесії звіряється з акаунтом, у секундах; читається під час старту.',
  'config.security.account.nickname_min_length.description': 'Найменша довжина нікнейму.',
  'config.security.account.nickname_max_length.description': 'Найбільша довжина нікнейму.',
  'config.security.account.nickname_characters.description':
    'Символи, дозволені в нікнеймі: перелічені як є, a-z означає діапазон, дефіс у кінці означає сам дефіс.',
  'config.security.account.nickname_change_days.description': 'Днів між двома змінами нікнейму.',
  'config.security.account.require_confirmed_email.description': '1: акаунт має підтвердити адресу пошти, перш ніж виконувати дії гри; 0: грає без підтвердження (так на час розробки). Щоб повернути обов’язкове підтвердження, поставте 1.',
  'config.security.account.confirmation_hours.description': 'Тривалість дії посилання підтвердження email, у годинах; читається під час старту.',
  'config.security.account.confirmation_resend_minutes.description': 'Найменша пауза між двома листами підтвердження, у хвилинах.',
  'config.security.account.reset_minutes.description': 'Тривалість дії посилання скидання пароля, у хвилинах; читається під час старту.',
  'config.security.account.unconfirmed_days.description': 'Скільки днів живе акаунт без підтвердженого email.',
  'config.security.account.deletion_days.description': 'Днів між запитом на видалення та видаленням акаунта.',
  'config.security.registration.ip_limit.description': 'Реєстрацій з однієї IP-адреси за вікно.',
  'config.security.registration.ip_window_hours.description': 'Вікно ліміту реєстрацій, у годинах.',
  'config.security.registration.captcha_enabled.description': 'Чи просити капчу при підозрі: 1 або 0.',
  'config.security.registration.captcha_after.description': 'Реєстрацій з однієї IP-адреси за вікно, після яких просимо капчу.',

  'config.security.admin.session_minutes.description': 'Хвилин без активності, після яких сесія адміністратора завершується.',
  'config.security.admin.session_max_hours.description': 'Найдовше життя сесії адміністратора незалежно від активності, у годинах.',
  'config.admin.require_totp.description':
    'Чи входить адміністратор з одноразовим кодом застосунку-автентифікатора; на публічному сервері має бути true.',
  'config.security.admin.login_max_failed_attempts.description': 'Невдалі входи адміністратора поспіль, після яких акаунт блокується.',
  'config.security.admin.login_lockout_minutes.description': 'Скільки хвилин заблокований акаунт адміністратора лишається заблокованим.',
  'config.security.admin.page_size.description': 'Найбільша кількість рядків таблиці адмінки за один запит.',
  'config.security.admin.search_max_length.description': 'Найбільша довжина тексту пошуку в таблиці адмінки.',
  'config.security.admin.reason_min_length.description': 'Найменша довжина причини зміни адміністратором.',
  'config.security.admin.reason_max_length.description': 'Найбільша довжина причини зміни адміністратором.',
  'config.security.admin.max_clock_multiplier.description': 'Найбільший множник часу, який може встановити адміністратор.',
  'config.security.admin.audit_page_size.description': 'Найбільша кількість записів журналу за один запит.',

  'config.security.rate_limit.ip.permit_limit.description': 'Запитів за вікно з однієї IP-адреси.',
  'config.security.rate_limit.ip.window_seconds.description': 'Вікно ліміту за IP-адресою, у секундах.',
  'config.security.rate_limit.auth.permit_limit.description': 'Запитів входу, реєстрації та скидання пароля за вікно з однієї IP-адреси.',
  'config.security.rate_limit.auth.window_seconds.description': 'Вікно ліміту входу, у секундах.',
  'config.security.rate_limit.admin_auth.permit_limit.description': 'Запитів входу адміністратора за вікно з однієї IP-адреси.',
  'config.security.rate_limit.admin_auth.window_seconds.description': 'Вікно ліміту входу адміністратора, у секундах.',
  'config.security.rate_limit.command.permit_limit.description': 'Команд за вікно від одного гравця.',
  'config.security.rate_limit.command.window_seconds.description': 'Вікно ліміту команд, у секундах.',
  'config.security.rate_limit.read.permit_limit.description': 'Читань гри (карта, флоти, планети) за вікно від одного гравця; команди мають свій окремий ліміт.',
  'config.security.rate_limit.read.window_seconds.description': 'Вікно ліміту читань, у секундах.',
  'config.security.rate_limit.admin.permit_limit.description': 'Запитів адміністратора за вікно від одного адміністратора.',
  'config.security.rate_limit.admin.window_seconds.description': 'Вікно ліміту адміністратора, у секундах.',
  'config.security.request.max_body_bytes.description': 'Найбільший розмір тіла запиту, у байтах.',
  'config.security.signalr.max_message_bytes.description': 'Найбільше повідомлення SignalR, у байтах; читається під час старту.',
  'config.security.idempotency.max_key_length.description': 'Найбільша довжина ідентифікатора запиту.',
  'config.security.idempotency.retention_hours.description': 'Скільки годин памʼятаємо ідентифікатор запиту.',
  'config.security.idempotency.cleanup_interval_minutes.description': 'Інтервал очищення старих ідентифікаторів запитів, у хвилинах.',
  'config.security.alerts.failed_sign_in_threshold.description': 'Невдалих входів за вікно, після яких здіймається тривога.',
  'config.security.alerts.failed_sign_in_window_minutes.description': 'Вікно тривоги про невдалі входи, у хвилинах.',
  'config.security.hsts.max_age_days.description': 'HSTS max-age, у днях; читається під час старту.',

  'config.scheduler.poll_seconds.description': 'Інтервал перевірки запланованих подій, у секундах.',
  'config.scheduler.batch_size.description': 'Найбільша кількість подій, оброблених за один прохід.',

  'config.observability.http_trace.enabled.description': 'Чи ввімкнено трасування запитів: ідентифікатор запиту, заголовки X-Request-Id, X-Trace-Id і Server-Timing, облік SQL-команд.',
  'config.observability.http_trace.request_id_max_length.description': 'Найбільша довжина ідентифікатора запиту, який може надіслати клієнт; довший або некоректний замінюється.',
  'config.observability.http_trace.allowed_headers.description': 'Заголовки через кому, значення яких можна писати в лог; значення решти заголовків приховуються.',
  'config.observability.slow_request_ms.description': 'Тривалість, від якої запит пишеться в лог як попередження, у мілісекундах.',
  'config.observability.http_bodies.enabled.description': 'Чи писати в лог JSON-тіла запитів і відповідей; вмикається лише в режимі розробки.',
  'config.observability.http_bodies.max_bytes.description': 'Найбільша кількість байтів одного тіла в лозі; решта обрізається.',
  'config.observability.http_bodies.masked_fields.description': 'Частини назв JSON-полів через кому, значення яких приховуються в лозі.',
  'config.observability.http_bodies.excluded_paths.description': 'Початки шляхів через кому, тіла яких ніколи не пишуться в лог.',
  'config.observability.sql.slow_ms.description': 'Тривалість, від якої SQL-команда, транзакція або збереження пишуться в лог як попередження, у мілісекундах.',
  'config.observability.sql.verbose.description': 'Чи писати в лог кожну SQL-команду з її тривалістю; значення параметрів не пишуться ніколи.',
  'config.observability.sql.max_text_length.description': 'Найбільша кількість символів тексту SQL-команди в лозі.',

  'config.admin.texts.languages.description': 'Мови текстів ігрових даних через кому; перша з них запасна.',
  'config.admin.texts.max_length.description': 'Найбільша довжина одного тексту ігрових даних.',
  'config.texts.pack_cache_seconds.description': 'Скільки секунд сервер тримає зібраний пакет текстів у пам’яті перед повторним читанням з бази; 0 вимикає кеш.',
  'config.admin.reference.image_types.description': 'Дозволені типи зображення запису довідника через кому: image/png, image/webp.',
  'config.admin.reference.image_max_bytes.description': 'Найбільший розмір зображення запису довідника, у байтах.',
  'config.admin.reference.image_directory.description': 'Каталог зображень довідників на сервері; відносний шлях рахується від каталогу сервера.',

  'config.world.galaxy.seed.description': 'Зерно галактики; з нього виводяться зерна секторів.',
  'config.world.galaxy.initial_sector_count.description': 'Секторів, створених під час першого старту.',
  'config.world.galaxy.newbie_sector_count.description': 'Скільки перших секторів позначаються для новачків.',
  'config.world.galaxy.sector_spacing.description': 'Відстань між початками сусідніх секторів.',
  'config.world.sector.size.description': 'Ширина й висота сектора.',
  'config.world.sector.depth.description': 'Глибина сектора по осі z; нуль лишає карту пласкою.',
  'config.world.sector.systems_min.description': 'Найменша кількість зоряних систем у секторі.',
  'config.world.sector.systems_max.description': 'Найбільша кількість зоряних систем у секторі.',
  'config.world.sector.min_system_distance.description': 'Найменша відстань між двома зоряними системами.',
  'config.world.sector.placement_attempts.description': 'Скільки випадкових позицій пробуємо для однієї зоряної системи.',
  'config.world.sector.nebula_count.description': 'Туманностей у секторі.',
  'config.world.sector.free_fields_min.description': 'Найменша кількість вільних полів у новому секторі.',
  'config.world.sector.free_fields_max.description': 'Найбільша кількість вільних полів у новому секторі.',
  'config.world.sector.min_fields.description': 'Кількість полів, нижче якої сектор надовго не опускається.',
  'config.world.system.orbit_count.description': 'Орбіт у зоряній системі; найдальша лишається для поля.',
  'config.world.system.bodies_min.description': 'Найменша кількість тіл на орбітах системи.',
  'config.world.system.bodies_max.description': 'Найбільша кількість тіл на орбітах системи.',
  'config.world.system.gas_giant_probability.description': 'Імовірність, що в системі є газові гіганти.',
  'config.world.system.gas_giant_max.description': 'Найбільша кількість газових гігантів у системі.',
  'config.world.system.field_probability.description': 'Імовірність поля на найдальшій орбіті нової системи.',
  'config.world.nebula.radius_min.description': 'Найменший радіус туманності.',
  'config.world.nebula.radius_max.description': 'Найбільший радіус туманності.',
  'config.world.nebula.radar_multiplier.description': 'Множник дальності радара всередині туманності.',
  'config.world.nebula.blocks_jump_drive.description': 'Чи забороняє туманність стрибковий двигун.',
  'config.world.field.max_composition_share.description': 'Найбільша сумарна частка ресурсів у складі поля; решта завжди порожня порода.',
  'config.world.planet.rich_probability.description': 'Імовірність, що нова планета багата: усі її родовища беруть «багатий» діапазон правила.',
  'config.world.planet.deposit_coefficient_min.description':
    'Найменший множник багатства родовища тіла; перевіряється в правилах генерації та в адмінці.',
  'config.world.planet.deposit_coefficient_max.description':
    'Найбільший множник багатства родовища тіла; перевіряється в правилах генерації та в адмінці.',
  'config.world.field.respawn_delay_seconds.description': 'Затримка перед заміною вичерпаного поля, в ігрових секундах.',
  'config.world.field.respawn_in_system_probability.description': 'Імовірність, що нове поле замість вичерпаного зʼявиться на найдальшій орбіті системи.',
  'config.world.gas_giant.station_limit.description': 'Найбільша кількість станцій на одному газовому гіганті.',
  'config.world.travel.seconds_per_distance.description': 'Час польоту між двома зоряними системами на одиницю відстані, у ігрових секундах.',
  'config.world.map.orbit_distance_step.description': 'Відстань між двома сусідніми орбітами зоряної системи в одиницях карти.',
  'config.world.map.snap_radius.description': 'На якій відстані від зоряної системи або поля точка карти ще вважається ними, в одиницях карти.',
  'config.world.radar.range_per_level.description': 'Дальність, яку додає один рівень радара, в одиницях карти; дальність радара це його рівень, помножений на це число.',
  'config.world.radar.stub_enabled.description': 'Заглушка для перевірки: кожна планета має радар рівня заглушки, тож відкрита вся карта навколо неї; вимкнена, діє рівень справжнього радара.',
  'config.world.radar.stub_level.description': 'Рівень радара, який заглушка дає кожній планеті.',
  'config.world.map.search_limit.description': 'Найбільше число результатів пошуку на карті.',
  'config.world.travel.in_system_seconds.description': 'Фіксований час польоту всередині зоряної системи, в ігрових секундах.',
  'config.world.start.max_newbies_per_system.description': 'Найбільша кількість новачків, які стартують в одній зоряній системі.',
  'config.world.visibility.reveal_all.description': 'Перемикач для розробки: кожен гравець бачить усю карту.',
  'config.world.query.free_page_size.description': 'Найбільша кількість вільних тіл за один запит.',
  'config.world.civilization.home_name_min_length.description': 'Найменша довжина назви, яку гравець дає рідній планеті.',
  'config.world.civilization.home_name_max_length.description': 'Найбільша довжина назви, яку гравець дає рідній планеті.',
  'config.world.civilization.home_name_characters.description':
    'Символи, дозволені в назві рідної планети: перелічені як є, a-z означає діапазон, дефіс у кінці означає сам дефіс.',
  'config.world.civilization.start_storage_capacity.description':
    'Місткість складу нової рідної планети на кожен ресурс; стартові ресурси ніколи її не перевищують.',
  'config.world.resource.default_weight.description':
    'Вага однієї одиниці ресурсу в тоннах, для ресурсів, у яких ще немає власної ваги.',
  'config.world.seed.cost.base.description': 'Базова ціна руди на першому рівні будівлі сиду; ціни інших ресурсів беруться частками від неї.',
  'config.world.seed.cost.growth.description': 'Частка, на яку ціна будівлі зростає з кожним наступним рівнем.',
  'config.world.seed.duration.base_seconds.description': 'Базовий час першого рівня будівлі сиду, у секундах; множник її групи множить його.',
  'config.world.seed.duration.cap_seconds.description':
    'Найдовший час рівня сиду, у секундах; зростання часу кожного рівня рахується так, щоб останній рівень не перевищив цю межу.',
  'config.world.seed.duration.group.main.description': 'Множник часу будівель групи «Головні й населення».',
  'config.world.seed.duration.group.storage.description': 'Множник часу будівель групи «Склади».',
  'config.world.seed.duration.group.science.description': 'Множник часу будівель групи «Наука».',
  'config.world.seed.duration.group.extraction.description': 'Множник часу будівель групи «Видобуток на планеті».',
  'config.world.seed.duration.group.power.description': 'Множник часу будівель групи «Енергетика».',
  'config.world.seed.duration.group.resource_production.description': 'Множник часу будівель групи «Виробництво ресурсів».',
  'config.world.seed.duration.group.module_production.description': 'Множник часу будівель групи «Виробництво модулів».',
  'config.world.seed.duration.group.fleet.description': 'Множник часу будівель групи «Флот і оборона».',
  'config.world.seed.duration.group.trade.description': 'Множник часу будівель групи «Торгівля й логістика».',
  'config.world.seed.duration.branch.branch_1.description': 'Множник часу технологій першої гілки.',
  'config.world.seed.duration.branch.branch_2.description': 'Множник часу технологій другої гілки.',
  'config.world.seed.duration.branch.branch_3.description': 'Множник часу технологій третьої гілки.',
  'config.world.seed.duration.branch.branch_4.description': 'Множник часу технологій четвертої гілки.',
  'config.world.field.min_composition_share.description': 'Найменша сумарна частка ресурсів у складі поля; порожньої породи не більше за решту.',
  'config.world.field.fixed_share_groups.description': 'Коди груп ресурсів (через кому), частки яких у полі не змінюються під час підгонки сумарної частки.',
  'config.world.seed.cost.technology_growth.description': 'Частка, на яку ціна технології зростає з кожним наступним рівнем.',
  'config.world.seed.cost.significant_digits.description': 'Скільки цифр ціни, часу чи ефекту сиду лишається значущими; решта округлюється, щоб числа були круглими.',
  'config.world.seed.cost.scale.group_1.description': 'Частка базової ціни, яку складає руда.',
  'config.world.seed.cost.scale.group_2.description': 'Частка базової ціни, яку складає мінерал.',
  'config.world.seed.cost.scale.group_4.description': 'Частка базової ціни, яку складає кристал.',
  'config.world.seed.cost.scale.group_3.description': 'Частка базової ціни, яку складає пальне.',
  'config.world.seed.cost.scale.group_5.description': 'Частка базової ціни, яку складає вироблений ресурс.',
  'config.world.seed.cost.scale.building_materials.description': 'Частка базової ціни, яку складають будматеріали.',
  'config.world.seed.cost.scale.credits.description': 'Частка базової ціни, яку складають кредити.',
  'config.world.seed.cost.group.main.description': 'Множник ціни будівель групи «Головні й населення».',
  'config.world.seed.cost.group.storage.description': 'Множник ціни будівель групи «Склади».',
  'config.world.seed.cost.group.science.description': 'Множник ціни будівель групи «Наука».',
  'config.world.seed.cost.group.extraction.description': 'Множник ціни будівель групи «Видобуток на планеті».',
  'config.world.seed.cost.group.power.description': 'Множник ціни будівель групи «Енергетика».',
  'config.world.seed.cost.group.resource_production.description': 'Множник ціни будівель групи «Виробництво ресурсів».',
  'config.world.seed.cost.group.module_production.description': 'Множник ціни будівель групи «Виробництво модулів».',
  'config.world.seed.cost.group.fleet.description': 'Множник ціни будівель групи «Флот і оборона».',
  'config.world.seed.cost.group.trade.description': 'Множник ціни будівель групи «Торгівля й логістика».',
  'config.world.seed.cost.technology.description': 'Множник ціни технології.',
  'config.world.seed.duration.technology_seconds.description': 'Час першого рівня технології сиду, у секундах; множник її гілки множить його.',
  'config.world.seed.duration.batch_seconds.description': 'Час однієї партії виробленого ресурсу, у секундах.',
  'config.world.seed.duration.part_seconds.description': 'Час першої деталі групи модулів або корпусів, у секундах.',
  'config.world.seed.duration.part_growth.description': 'Частка, на яку час деталі зростає за кожну попередню деталь її групи.',
  'config.world.seed.production.batch_quantity.description': 'Скільки одиниць виробленого ресурсу дає одна партія.',
  'config.world.seed.production.ingredient.description': 'Скільки одиниць кожного складника йде в одну партію виробленого ресурсу.',
  'config.world.seed.part.ingredient_growth.description': 'Частка, на яку складники деталі зростають за кожну попередню деталь її групи.',
  'config.world.seed.storage.base.description': 'Місткість складу на першому рівні для кожної групи ресурсів, у тоннах.',
  'config.world.seed.storage.growth.description': 'Частка, на яку місткість складу зростає з кожним наступним рівнем.',
  'config.world.seed.storage.part_base.description': 'Місткість сховища деталей на першому рівні складу, для кожного виду.',
  'config.world.seed.mine.base.description': 'Видобуток шахти руди за годину на першому рівні.',
  'config.world.seed.mine.growth.description': 'Частка, на яку видобуток шахти зростає з кожним наступним рівнем.',
  'config.world.seed.mine.scale.group_2.description': 'Частка видобутку шахти руди, яку дає кар’єр мінералу.',
  'config.world.seed.mine.scale.group_4.description': 'Частка видобутку шахти руди, яку дає копальня кристалу.',
  'config.world.seed.mine.scale.group_3.description': 'Частка видобутку шахти руди, яку дає станція пального.',
  'config.world.seed.power.solar.description': 'Енергія сонячної станції на першому рівні.',
  'config.world.seed.power.thermal.description': 'Енергія теплової станції на першому рівні.',
  'config.world.seed.power.nuclear.description': 'Енергія ядерної станції на першому рівні.',
  'config.world.seed.power.fusion.description': 'Енергія термоядерної станції на першому рівні.',
  'config.world.seed.power.growth.description': 'Частка, на яку енергія станції зростає з кожним наступним рівнем.',
  'config.world.seed.energy.consumption.description': 'Енергія, яку споживач витрачає на першому рівні.',
  'config.world.seed.energy.growth.description': 'Частка, на яку споживання енергії зростає з кожним наступним рівнем.',
  'config.world.seed.population.admin.description': 'Населення, яке вміщує адміністративний центр на першому рівні.',
  'config.world.seed.population.housing.description': 'Населення, яке вміщує житловий комплекс на першому рівні.',
  'config.world.seed.population.growth.description': 'Частка, на яку вмістимість населення зростає з кожним наступним рівнем.',
  'config.world.seed.population.bonus.description': 'Частка, на яку медичний центр прискорює ріст населення за кожен рівень.',
  'config.world.seed.start.iron_ore.description': 'Залізна руда нової цивілізації.',
  'config.world.seed.start.building_materials.description': 'Будматеріали нової цивілізації.',
  'config.world.seed.start.credits.description': 'Кредити нової цивілізації.',
  'config.world.seed.technology.bonus.description': 'Частка, на яку технологія з бонусом збільшує свій множник за кожен рівень.',
  'config.world.seed.technology.shortening.description':
    'Частка, на яку технологія скорочує час будівництва чи виробництва за кожен рівень; на останньому рівні технології час у п\'ять разів коротший.',
  'config.world.seed.part.growth.description': 'Частка, на яку характеристики й вага деталі зростають за кожну попередню деталь її групи.',
  'config.world.seed.capsule.inhabitants.description': 'Скільки мешканців одна кріокапсула додає до населення планети.',
  'config.world.seed.field.group_4_total_min.description': 'Найменша сумарна частка трьох кристалів у астероїдному полі.',
  'config.world.seed.field.group_4_total_max.description': 'Найбільша сумарна частка трьох кристалів у астероїдному полі.',
  'config.world.seed.cost.building_scale.description': 'Множник ціни будівель: будівля будується один раз, тому коштує третину бази.',
  'config.world.seed.part.cost_scale.description': 'Множник складників модулів і корпусів: деталі виробляють регулярно й у великих кількостях, тому вони коштують удвічі більше бази.',
  'config.world.seed.race.bonus.description': 'Частка бойового бонусу раси до модулів своєї групи.',
  'config.world.seed.level_cap.base.description': 'База формули межі рівнів стартової будівлі.',
  'config.world.seed.level_cap.growth.description': 'Множник формули межі рівнів стартової будівлі.',
  'config.world.seed.level_cap.step.description': 'Крок формули межі рівнів стартової будівлі.',
  'config.world.seed.market.lot_limit.base.description':
    'Кількість лотів ринку цивілізації на першому рівні торгового центру.',
  'config.world.seed.market.lot_limit.step.description':
    'Кількість лотів ринку, яку додає кожен наступний рівень торгового центру.',
  'config.world.naming.sector_template.description': 'Шаблон назви сектора: {index}.',
  'config.world.naming.system_template.description': 'Шаблон назви зоряної системи: {sector}, {number}.',
  'config.world.naming.body_template.description': 'Шаблон назви тіла: {system}, {orbit}.',
  'config.world.naming.field_template.description': 'Шаблон назви астероїдного поля: {sector}, {number}.',
  'config.world.naming.nebula_template.description': 'Шаблон назви туманності: {sector}, {number}.',
  'config.world.admin.max_sectors_per_run.description': 'Найбільша кількість секторів, яку адміністратор додає за один запуск генерації.',
  'config.world.admin.max_systems_per_run.description':
    'Найбільша очікувана кількість зоряних систем за один запуск: сектори, помножені на середнє systems_min і systems_max.',
  'config.world.admin.status_poll_seconds.description': 'Як часто адмінка питає стан запущеної генерації, у секундах.',
  'config.world.catalog.cache_seconds.description': 'Скільки секунд довідник ресурсів тримається в пам’яті сервера до повторного читання; зміна ресурсів в адмінці скидає його одразу.',

  'config.planets.building.max_level.description': 'Найбільший рівень будь-якої будівлі на планеті.',
  'config.planets.queue.base_slots.description': 'Місць у черзі будівництва планети, разом з будівлею, що будується.',
  'config.planets.queue.max_extra_slots.description': 'Найбільше платних місць, які можна додати до черги будівництва планети.',
  'config.planets.catalog.cache_seconds.description': 'Скільки секунд таблиці будівель тримаються в пам’яті сервера до повторного читання.',
  'config.planets.start.building_level.description': 'Рівень стартової будівлі.',

  'config.research.queue.base_slots.description': 'Місць у черзі досліджень гравця, разом із тим, що досліджується.',
  'config.research.queue.max_extra_slots.description': 'Найбільше платних місць, які можна додати до черзі досліджень гравця.',
  'config.research.catalog.cache_seconds.description': 'Скільки секунд таблиці технологій тримаються в пам’яті сервера до повторного читання.',
  'config.research.colony.base_limit.description':
    'Скільки планет гравець може мати без вивченого «Колоніального управління»; домашня планета входить.',

  'config.production.queue.base_slots.description': 'Місць у черзі заводу, разом із тим, що виробляється.',
  'config.production.queue.max_extra_slots.description': 'Найбільше платних місць, які можна додати до черги заводу.',
  'config.production.catalog.cache_seconds.description': 'Скільки секунд таблиці виробництва тримаються в пам’яті сервера до повторного читання.',
  'config.production.part.default_weight.description':
    'Вага однієї деталі в тоннах, для деталей, у яких ще немає власної ваги.',
  'config.production.hull.default_slots.description':
    'Кількість слотів корпусу, для корпусів, у яких ще немає власної кількості слотів.',

  'config.processes.queue.base_slots.description': 'Місць у черзі процесу, разом із тим, що виконується.',
  'config.processes.queue.max_extra_slots.description': 'Найбільше платних місць, які можна додати до черги процесу.',
  'config.processes.catalog.cache_seconds.description': 'Скільки секунд таблиці процесів тримаються в пам’яті сервера до повторного читання.',
  'config.fleet.hold.minimum_ammunition.description':
    'Найменший боєкомплект, який має вмістити базовий трюм корпусу.',
  'config.fleet.design.name_max_length.description':
    'Найбільша кількість символів у назві проєкту корабля.',
  'config.fleet.formation.name_max_length.description':
    'Найбільша кількість символів у назві флоту.',
  'config.fleet.flight_plan.max_orders.description':
    'Найбільша кількість наказів у політному листі флоту.',
  'config.fleet.scan.snapshot_lifetime_seconds.description': 'Термін зберігання знімка сканування, у секундах ігрового часу.',
  'config.fleet.extraction.cycle_seconds.description':
    'Тривалість одного циклу видобування, у секундах ігрового часу: раз на цикл видобуток потрапляє в трюми флоту. Орієнтир — 15 хвилин.',
  'config.fleet.extraction.place_tolerance.description':
    'Допуск збігу координат флоту з точкою вільного астероїдного поля, в одиницях карти: видобування бере місце з позиції флоту, і поле вважається тим, де стоїть флот, коли відстань до його точки не більша за допуск.',
  'config.fleet.speed.reference_push.description':
    'Опорна тяга для швидкості перельоту, у кН. Разом з опорною масою й опорною швидкістю задає сталу формули швидкості v = K·√(F/m): корабель із цією тягою й цією масою летить з опорною швидкістю.',
  'config.fleet.speed.reference_mass.description':
    'Опорна маса для швидкості перельоту, у тоннах (корпус разом із вантажем).',
  'config.fleet.speed.reference_speed.description':
    'Опорна швидкість для швидкості перельоту, у світлових роках за годину: стільки літає корабель з опорною тягою й опорною масою.',
  'config.fleet.shipyard.queue_base_slots.description':
    'Місця черги верфі, коли в будівлі ще немає ефекту місць.',
  'config.fleet.shipyard.queue_max_slots.description':
    'Найбільша кількість місць у черзі однієї верфі.',
  'config.fleet.shipyard.assembly_min_seconds.description':
    'Найкоротший час складання корабля, у секундах ігрового часу. Орієнтир — десять хвилин.',
  'config.fleet.shipyard.assembly_max_seconds.description':
    'Найдовший час складання корабля, у секундах ігрового часу. Орієнтир — шість годин.',
  'config.fleet.shipyard.size_min.description':
    'Розмір проєкту в слотах, якому дістається найкоротший час складання.',
  'config.fleet.shipyard.size_max.description':
    'Розмір проєкту в слотах, якому дістається найдовший час складання.',
  'config.fleet.shipyard.mass_per_slot.description':
    'Скільки тонн маси рахуються як один слот розміру при складанні.',
  'config.fleet.shipyard.credits_per_slot.description':
    'Кредити складання за один слот корпусу.',
  'config.fleet.shipyard.credits_per_tonne.description':
    'Кредити складання за одну тонну проєкту.',
  'config.fleet.shipyard.credit_share.description':
    'Частка кредитів, витрачених на модулі проєкту, яку складання бере кредитами.',
  'config.fleet.shipyard.material_share.description':
    'Частка ресурсів, витрачених на модулі проєкту, яку складання бере матеріалами планети.',
  'config.fleet.shipyard.upkeep_share.description':
    'Частка кредитної ціни модулів проєкту, яку готовий корабель бере кредитами за годину. Корпус не входить.',
  'config.fleet.shipyard.repair_base.description':
    'Базова частка вартості складання, яку коштує вихід на ремонт.',
  'config.fleet.shipyard.repair_hull_weight.description':
    'Вага втраченого корпусу й броні у вартості ремонту.',
  'config.fleet.shipyard.repair_module_weight.description':
    'Вага замінених модулів у вартості ремонту.',
  'config.fleet.shipyard.repair_time_base.description':
    'Базова частка часу складання, яку займає ремонт.',
  'config.fleet.shipyard.repair_time_weight.description':
    'Вага втрат у часі ремонту.',
  'config.fleet.shipyard.hull_return_share.description':
    'Не застосовується. Розбір повертає всі компоненти проєкту й екіпаж і не повертає ресурси на склад.',
  'config.fleet.hyper.speed_multiplier.description':
    'Множник швидкості гіперперельоту: швидкість гіпердвигунів кораблів, помножена на це число.',
  'config.fleet.jump.reference_distance.description':
    'Відстань в одиницях карти, до якої підготовка стрибка триває однаково; далі вона росте пропорційно відстані.',
  'config.fleet.propellant.check_return_home.description':
    'Чи додає перевірка палива перед відправкою флоту політ додому до потреби в паливі.',

  'config.combat.deploy_seconds.description':
    'Тривалість фази розстановки, ігрові секунди.',
  'config.combat.pause_seconds.description':
    'Тривалість паузи на накази, ігрові секунди.',
  'config.combat.segment_seconds.description':
    'Тривалість відрізку, що рахує рушій, ігрові секунди.',
  'config.combat.tick_ms.description':
    'Крок розрахунку, мілісекунди.',
  'config.combat.track_step_seconds.description':
    'Крок точок сліду руху для клієнта, ігрові секунди.',
  'config.combat.max_cycles.description':
    'Ліміт циклів.',
  'config.combat.shield_restore_share.description':
    'Частка насичення щита, що повертається в кінці циклу.',
  'config.combat.module_damage_share.description':
    'Частка шкоди, що після броні йде в модуль.',
  'config.combat.field_width.description':
    'Ширина поля.',
  'config.combat.field_height.description':
    'Висота поля.',
  'config.combat.deploy_zone_depth.description':
    'Глибина зони розстановки.',
  'config.combat.asteroid_detection_mult.description':
    'Множник виявлення в астероїдному полі.',
  'config.combat.asteroid_hit_mult.description':
    'Множник влучання в астероїдному полі.',
  'config.combat.asteroid_speed_mult.description':
    'Множник швидкості в астероїдному полі.',
  'config.combat.accuracy_default.description':
    'Влучність по групі без рядка.',
  'config.combat.distance_falloff.description':
    'Спад влучності на межі дальності.',
  'config.combat.target_speed_falloff.description':
    'Спад влучності від швидкості цілі.',
  'config.combat.squadron_max.description':
    'Ескадрилей у флоті.',
  'config.combat.formation_max.description':
    'Формацій у флоті.',
  'config.combat.debris_share.description':
    'Частка ресурсів знищеного корабля в уламках.',
  'config.combat.scenario_check_interval_seconds.description':
    'Мінімум між двома перевірками сценарію одного флоту, ігрові секунди.',
  'config.combat.scenario_check_weaker_share.description':
    'Частка кораблів флоту, яку має слабший супротивник перевірки сценарію.',
  'config.combat.scenario_check_stronger_share.description':
    'Частка кораблів флоту, яку має сильніший супротивник перевірки сценарію.',
  'config.combat.speed_reference_push.description':
    'Опорна тяга швидкості в бою, у кН.',
  'config.combat.speed_reference_mass.description':
    'Опорна маса швидкості в бою, у тоннах.',
  'config.combat.speed_reference_speed.description':
    'Швидкість корабля в опорній точці в бою, одиниць поля за секунду.',
  'config.combat.anti_missile_chance.description':
    'Шанс, що одну ракету, яка летить в ескадрилью з працюючою протиракетною системою, збито. Кидок окремий для кожної ракети.',
  'config.combat.masking_stack_factor.description':
    'Яку частку попереднього внеску дає кожен наступний пристрій маскування: другий знімає ще половину від того, що зняв перший, і так далі.',
  'config.combat.masking_floor_share.description':
    'Найменша частка дальності радара, з якої замаскований корабель ще видно: при 0.3 і радарі 4000 видно з 1200.',
  'config.combat.training_ship_max.description':
    'Найбільше кораблів на одній стороні тренувального бою.',
  'config.combat.training_enemy_hold_share_min.description':
    'Найменша частка запасу, до якої випадково наповнюється трюм ворога в тренувальному бою.',
  'config.combat.training_enemy_formation_max.description':
    'Скільки формацій найбільше випадково отримує ворог у тренувальному бою.',
  'config.combat.training_ttl_seconds.description':
    'Скільки тренувальний бій, якого ніхто не торкається, зберігається, ігрові секунди.',
  'config.combat.debris_collect_radius.description':
    'Відстань до уламків, з якої збирач їх підбирає, одиниці поля.',
  'config.combat.commander_xp_per_battle.description':
    'Досвід командира за бій.',
  'config.combat.order_interval_seconds.description':
    'Мінімум між наказами одного гравця, ігрові секунди.',
  'config.combat.scenario_rule_max.description':
    'Правил «якщо → то» у сценарії.',
  'config.combat.force_damage_weight.description':
    'Вага шкоди в силі сторони.',
  'config.combat.force_defense_weight.description':
    'Вага захисту в силі сторони.',
  'config.combat.newbie_protection_hours.description':
    'Година захисту новачка від нападів',
  'config.combat.world_to_field_scale.description':
    'Масштаб світових координат у одиниці поля',
  'config.combat.join_radius.description':
    'Радіус пошуку бою для підкріплення',
  'config.combat.route_points_max.description':
    'Найбільше точок маршруту ескадрильї',
  'config.combat.ship_spacing.description':
    'Відстань між кораблями ескадрильї при розстановці',

  'config.mail.letter.body_max_length.description':
    'Найбільша кількість символів у тексті листа, який гравець пише іншому гравцеві.',
  'config.mail.letter.subject_max_length.description':
    'Найбільша кількість символів у темі листа, який гравець пише іншому гравцеві.',
  'config.mail.letter.send_limit_per_hour.description':
    'Скільки листів гравець може надіслати за одну годину ігрового часу.',
  'config.mail.trash.days.description':
    'Скільки днів ігрового часу лежать видалені листи в кошику, перш ніж зникнуть назавжди.',
  'config.mail.draft.limit.description':
    'Скільки чернеток листів гравець може тримати в пошті одночасно.',
  'config.mail.complaint.limit.description':
    'Скільки скарг на один лист гравця може подати гравець.',

  'config.economy.population.growth_percent.description':
    'Відсоток від найбільшого населення, на який населення зростає за годину.',
  'config.economy.population.decline_per_hour.description':
    'Скільки мешканців зменшується за годину, коли населення вище за найбільше.',
  'config.economy.population.initial.description':
    'Стартове населення: скільки мешканців має перша планета гравця в момент заснування цивілізації (частина обов’язкового стартового капіталу) і кожна нова колонія.',
  'config.economy.credits.per_inhabitant.description':
    'Скільки кредитів приносить один мешканець цивілізації за годину.',
  'config.processes.terraforming.multiplier_min.description':
    'Нижня межа множника родовища після тераформінгу: кожне родовище отримує власний випадковий множник між цією та верхньою межею.',
  'config.processes.terraforming.multiplier_max.description':
    'Верхня межа множника родовища після тераформінгу: кожне родовище отримує власний випадковий множник між нижньою та цією межею.',
  'config.market.price.reference_band_percent.description': 'На скільки відсотків ціна лота може відхилятися від еталонної, поки угод мало.',
  'config.market.price.deal_threshold.description': 'Скільки угод за вікно потрібно, щоб межею ціни стала середня ціна угод замість еталонної.',
  'config.market.price.average_min_percent.description': 'Найнижча ціна лота у відсотках від середньої ціни угод.',
  'config.market.price.average_max_percent.description': 'Найвища ціна лота у відсотках від середньої ціни угод.',
  'config.market.price.average_window_days.description': 'За скільки днів рахується середня ціна угод.',
  'config.market.list.page_size.description': 'Найбільше рядків, які повертає одне читання ринку.',
  'config.market.exchange.base_rate.description': 'Курс обміну за рівного потоку: скільки кредитів коштує одна одиниця торгової валюти.',
  'config.market.exchange.min_rate.description': 'Найнижчий курс обміну.',
  'config.market.exchange.max_rate.description': 'Найвищий курс обміну.',
  'config.market.exchange.sensitivity_percent.description': 'На скільки відсотків від базового курс зсувається, коли весь потік іде в один бік.',
  'config.market.exchange.window_hours.description': 'За скільки годин рахується потік обмінів, що рухає курс.',
  'config.market.exchange.commission_percent.description': 'Комісія обміну у відсотках; вона зникає й нікому не йде.',
  'config.market.delivery.recent_hours.description':
    'Скільки годин доставка, що вже прибула, лишається в списку доставок.',
  'config.market.exchange.history_days.description': 'Скільки днів історії курсу показує графік обміну.',
};
