using Aetheris.Core.Configuration;

namespace Aetheris.Combat.Configuration;

/// <summary>
/// The configuration keys of the combat module with their starting values (task 00062).
/// </summary>
/// <remarks>
/// The host adds these definitions to its seed. The numbers live here as text, and
/// <see cref="CombatSettings"/> refuses a stored value that is outside the bounds.
/// </remarks>
public static class CombatConfigKeys
{
    /// <summary>How long the deployment phase lasts, in game seconds.</summary>
    public const string DeploySeconds = "combat.deploy_seconds";

    /// <summary>How long the pause for orders lasts, in game seconds.</summary>
    public const string PauseSeconds = "combat.pause_seconds";

    /// <summary>How long one segment the engine counts lasts, in game seconds.</summary>
    public const string SegmentSeconds = "combat.segment_seconds";

    /// <summary>The calculation step, in milliseconds.</summary>
    public const string TickMilliseconds = "combat.tick_ms";

    /// <summary>The step of the track points sent to the client, in game seconds.</summary>
    public const string TrackStepSeconds = "combat.track_step_seconds";

    /// <summary>The limit of the cycles.</summary>
    public const string MaxCycles = "combat.max_cycles";

    /// <summary>The share of the shield saturation restored at the end of a cycle.</summary>
    public const string ShieldRestoreShare = "combat.shield_restore_share";

    /// <summary>The share of the damage that goes into a module after the armor.</summary>
    public const string ModuleDamageShare = "combat.module_damage_share";

    /// <summary>The width of the field.</summary>
    public const string FieldWidth = "combat.field_width";

    /// <summary>The height of the field.</summary>
    public const string FieldHeight = "combat.field_height";

    /// <summary>The depth of the deployment zone.</summary>
    public const string DeployZoneDepth = "combat.deploy_zone_depth";

    /// <summary>The detection multiplier inside an asteroid field.</summary>
    public const string AsteroidDetectionMultiplier = "combat.asteroid_detection_mult";

    /// <summary>The hit multiplier inside an asteroid field.</summary>
    public const string AsteroidHitMultiplier = "combat.asteroid_hit_mult";

    /// <summary>The speed multiplier inside an asteroid field.</summary>
    public const string AsteroidSpeedMultiplier = "combat.asteroid_speed_mult";

    /// <summary>The accuracy used when a group has no row.</summary>
    public const string AccuracyDefault = "combat.accuracy_default";

    /// <summary>How much the accuracy falls at the edge of the range.</summary>
    public const string DistanceFalloff = "combat.distance_falloff";

    /// <summary>How much the accuracy falls with the speed of the target.</summary>
    public const string TargetSpeedFalloff = "combat.target_speed_falloff";

    /// <summary>How many squadrons one fleet may hold.</summary>
    public const string SquadronMax = "combat.squadron_max";

    /// <summary>How many formations one fleet may hold.</summary>
    public const string FormationMax = "combat.formation_max";

    /// <summary>The share of the resources of a destroyed hull that becomes debris.</summary>
    public const string DebrisShare = "combat.debris_share";

    /// <summary>How near to a piece of debris a collector must be to pick it up, in field units.</summary>
    public const string DebrisCollectRadius = "combat.debris_collect_radius";

    /// <summary>The experience a commander gains for one engagement. Zero until the academy exists.</summary>
    public const string CommanderExperience = "combat.commander_xp_per_battle";

    /// <summary>The least time between two orders of one player, in game seconds.</summary>
    public const string OrderIntervalSeconds = "combat.order_interval_seconds";

    /// <summary>How many if-then rules one scenario may hold.</summary>
    public const string ScenarioRuleMax = "combat.scenario_rule_max";

    /// <summary>The weight of the damage in the strength of a side.</summary>
    public const string ForceDamageWeight = "combat.force_damage_weight";

    /// <summary>The weight of the defense in the strength of a side.</summary>
    public const string ForceDefenseWeight = "combat.force_defense_weight";

    /// <summary>How many hours a new player is protected from attacks.</summary>
    public const string NewbieProtectionHours = "combat.newbie_protection_hours";

    /// <summary>How many field units one world unit becomes.</summary>
    public const string WorldToFieldScale = "combat.world_to_field_scale";

    /// <summary>How far from a battle a fleet still joins it.</summary>
    public const string JoinRadius = "combat.join_radius";

    /// <summary>How many points the route of a squadron may have.</summary>
    public const string RoutePointsMax = "combat.route_points_max";

    /// <summary>How far apart the ships of a squadron stand at the deployment.</summary>
    public const string ShipSpacing = "combat.ship_spacing";

    /// <summary>The least time between two checks of the scenario of one fleet, in game seconds (task 00067).</summary>
    public const string ScenarioCheckIntervalSeconds = "combat.scenario_check_interval_seconds";

    /// <summary>The share of the ships of the fleet the weaker test opponent has (task 00067).</summary>
    public const string ScenarioCheckWeakerShare = "combat.scenario_check_weaker_share";

    /// <summary>The share of the ships of the fleet the stronger test opponent has, above one (task 00067).</summary>
    public const string ScenarioCheckStrongerShare = "combat.scenario_check_stronger_share";

    /// <summary>The push of the reference point of the speed in a battle, in kilonewtons (task 00074).</summary>
    public const string SpeedReferencePush = "combat.speed_reference_push";

    /// <summary>The mass of the reference point of the speed in a battle, in tonnes.</summary>
    public const string SpeedReferenceMass = "combat.speed_reference_mass";

    /// <summary>The speed of a ship at the reference point in a battle, in units of the field per second.</summary>
    public const string SpeedReferenceSpeed = "combat.speed_reference_speed";

    /// <summary>The most ships a side of a training battle may have (task 00074).</summary>
    public const string TrainingShipMax = "combat.training_ship_max";

    /// <summary>The least share of the stock the hold of the training enemy is filled to, from zero to one (task 00074).</summary>
    public const string TrainingEnemyHoldShareMin = "combat.training_enemy_hold_share_min";

    /// <summary>The most formations the training enemy gets by chance (task 00074).</summary>
    public const string TrainingEnemyFormationMax = "combat.training_enemy_formation_max";

    /// <summary>How long a training battle that nobody touches is kept, in game seconds (task 00074).</summary>
    public const string TrainingTtlSeconds = "combat.training_ttl_seconds";

    /// <summary>The chance that one missile flying at a squadron with a working anti-missile system is shot down (task 00074).</summary>
    public const string AntiMissileChance = "combat.anti_missile_chance";

    /// <summary>The share of the cut every next masking device adds compared with the one before it (task 00074).</summary>
    public const string MaskingStackFactor = "combat.masking_stack_factor";

    /// <summary>The least share of its reach a masked ship keeps against a radar (task 00074).</summary>
    public const string MaskingFloorShare = "combat.masking_floor_share";

    /// <summary>
    /// The keys whose stored text is a fraction. The other keys are whole numbers.
    /// </summary>
    public static IReadOnlySet<string> FractionalKeys { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        ShieldRestoreShare,
        ModuleDamageShare,
        AsteroidDetectionMultiplier,
        AsteroidHitMultiplier,
        AsteroidSpeedMultiplier,
        AccuracyDefault,
        DistanceFalloff,
        TargetSpeedFalloff,
        DebrisShare,
        DebrisCollectRadius,
        ForceDamageWeight,
        ForceDefenseWeight,
        WorldToFieldScale,
        ScenarioCheckWeakerShare,
        ScenarioCheckStrongerShare,
        TrainingEnemyHoldShareMin,
        SpeedReferencePush,
        SpeedReferenceMass,
        SpeedReferenceSpeed,
        AntiMissileChance,
        MaskingStackFactor,
        MaskingFloorShare,
    };

    /// <summary>
    /// Gets the definitions of the parameters with their starting values and bounds.
    /// </summary>
    public static IReadOnlyList<ConfigParameterDefinition> Definitions { get; } =
    [
        new(DeploySeconds, "300", "30", "3600", "Тривалість фази розстановки, ігрові секунди."),
        new(PauseSeconds, "420", "60", "1800", "Тривалість паузи на накази, ігрові секунди."),
        new(SegmentSeconds, "60", "10", "300", "Тривалість відрізку, що рахує рушій, ігрові секунди."),
        new(TickMilliseconds, "250", "50", "1000", "Крок розрахунку, мілісекунди."),
        new(TrackStepSeconds, "10", "1", "60", "Крок точок сліду руху для клієнта, ігрові секунди."),
        new(MaxCycles, "10", "1", "50", "Ліміт циклів."),
        new(ShieldRestoreShare, "0.30", "0", "1", "Частка насичення щита, що повертається в кінці циклу."),
        new(ModuleDamageShare, "0.25", "0", "1", "Частка шкоди, що після броні йде в модуль."),
        new(FieldWidth, "8000", "2000", "200000", "Ширина поля."),
        new(FieldHeight, "4800", "2000", "200000", "Висота поля."),
        new(DeployZoneDepth, "1200", "100", "50000", "Глибина зони розстановки."),
        new(AsteroidDetectionMultiplier, "0.6", "0.05", "1", "Множник виявлення в астероїдному полі."),
        new(AsteroidHitMultiplier, "0.7", "0.05", "1", "Множник влучання в астероїдному полі."),
        new(AsteroidSpeedMultiplier, "0.5", "0.05", "1", "Множник швидкості в астероїдному полі."),
        new(AccuracyDefault, "0.5", "0", "1", "Влучність по групі без рядка."),
        new(DistanceFalloff, "0.5", "0", "1", "Спад влучності на межі дальності."),
        new(TargetSpeedFalloff, "0.5", "0", "1", "Спад влучності від швидкості цілі."),
        new(SquadronMax, "12", "1", "50", "Ескадрилей у флоті."),
        new(FormationMax, "5", "1", "20", "Формацій у флоті."),
        new(DebrisShare, "0.20", "0", "1", "Частка ресурсів знищеного корабля в уламках."),
        new(DebrisCollectRadius, "40", "0", "5000", "Відстань до уламків, з якої збирач їх підбирає, одиниці поля."),
        new(CommanderExperience, "0", "0", "1000", "Досвід командира за бій."),
        new(OrderIntervalSeconds, "2", "0", "60", "Мінімум між наказами одного гравця, ігрові секунди."),
        new(ScenarioRuleMax, "12", "1", "50", "Правил «якщо → то» у сценарії."),
        new(ForceDamageWeight, "1.0", "0", "100", "Вага шкоди в силі сторони."),
        new(ForceDefenseWeight, "1.0", "0", "100", "Вага захисту в силі сторони."),
        new(NewbieProtectionHours, "72", "0", "720", "Година захисту новачка від нападів"),
        new(WorldToFieldScale, "1.0", "0.01", "100", "Масштаб світових координат у одиниці поля"),
        new(JoinRadius, "2000", "100", "100000", "Радіус пошуку бою для підкріплення"),
        new(RoutePointsMax, "32", "2", "256", "Найбільше точок маршруту ескадрильї"),
        new(ShipSpacing, "40", "1", "1000", "Відстань між кораблями ескадрильї при розстановці"),
        new(ScenarioCheckIntervalSeconds, "10", "0", "3600", "Мінімум між двома перевірками сценарію одного флоту, ігрові секунди."),
        new(ScenarioCheckWeakerShare, "0.6", "0.1", "1", "Частка кораблів флоту, яку має слабший супротивник перевірки сценарію."),
        new(ScenarioCheckStrongerShare, "1.5", "1", "10", "Частка кораблів флоту, яку має сильніший супротивник перевірки сценарію."),
        new(SpeedReferencePush, "100", "0.000001", "1000000000", "Опорна тяга швидкості в бою, у кН. Разом з опорною масою й опорною швидкістю задає сталу тієї самої форми, що й для перельоту."),
        new(SpeedReferenceMass, "1000", "0.000001", "1000000000", "Опорна маса швидкості в бою, у тоннах."),
        new(SpeedReferenceSpeed, "20", "0.000001", "100000", "Швидкість корабля в опорній точці в бою, одиниць поля за секунду: v = v0 · √((тяга / маса) / (опорна тяга / опорна маса))."),
        new(TrainingShipMax, "1000", "1", "100000", "Найбільше кораблів на одній стороні тренувального бою."),
        new(TrainingEnemyHoldShareMin, "0.5", "0", "1", "Найменша частка запасу, до якої випадково наповнюється трюм ворога в тренувальному бою."),
        new(TrainingEnemyFormationMax, "2", "1", "10", "Скільки формацій найбільше випадково отримує ворог у тренувальному бою."),
        new(AntiMissileChance, "0.33", "0", "1", "Шанс, що одну ракету, яка летить в ескадрилью з працюючою протиракетною системою, збито. Кидок окремий для кожної ракети."),
        new(MaskingStackFactor, "0.5", "0", "1", "Яку частку попереднього внеску дає кожен наступний пристрій маскування: другий знімає ще половину від того, що зняв перший, і так далі."),
        new(MaskingFloorShare, "0.3", "0", "1", "Найменша частка дальності радара, з якої замаскований корабель ще видно: при 0.3 і радарі 4000 видно з 1200."),
        new(TrainingTtlSeconds, "3600", "60", "86400", "Скільки тренувальний бій, якого ніхто не торкається, зберігається, ігрові секунди."),
    ];

    private static readonly Dictionary<string, ConfigParameterDefinition> DefinitionsByKey =
        Definitions.ToDictionary(definition => definition.Key, StringComparer.Ordinal);

    /// <summary>
    /// Finds the definition of a key.
    /// </summary>
    /// <param name="key">The parameter key.</param>
    /// <returns>The definition.</returns>
    /// <exception cref="InvalidOperationException">The key is not one of the combat parameters.</exception>
    public static ConfigParameterDefinition Require(string key)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);

        return DefinitionsByKey.TryGetValue(key, out ConfigParameterDefinition? definition)
            ? definition
            : throw new InvalidOperationException($"The configuration '{key}' is not a combat parameter.");
    }
}
