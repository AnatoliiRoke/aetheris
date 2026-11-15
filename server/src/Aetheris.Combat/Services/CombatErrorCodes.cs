namespace Aetheris.Combat.Services;

/// <summary>
/// The codes of the errors of the battles (task 00065). A code is a short logical name, not a text.
/// </summary>
public static class CombatErrorCodes
{
    /// <summary>The battle does not exist.</summary>
    public const string Unknown = "combat_unknown";

    /// <summary>The action is not allowed in the phase the battle is in.</summary>
    public const string PhaseInvalid = "combat_phase_invalid";

    /// <summary>An order breaks a rule: a squadron that is not the player's, a point off the field, too many points.</summary>
    public const string OrderInvalid = "combat_order_invalid";

    /// <summary>The target of the focus is not visible to the side of the player.</summary>
    public const string TargetNotVisible = "combat_target_not_visible";

    /// <summary>A squadron is placed outside the zone of its side.</summary>
    public const string OutsideZone = "combat_outside_zone";

    /// <summary>The split of the hold gives a ship more than its hold takes or more than the fleet carries.</summary>
    public const string HoldOverCapacity = "combat_hold_over_capacity";

    /// <summary>A split or a merge of squadrons is wrong.</summary>
    public const string SquadronInvalid = "combat_squadron_invalid";

    /// <summary>The segment of the cycle does not exist yet.</summary>
    public const string SegmentUnknown = "combat_segment_unknown";

    /// <summary>The player has no fleet in the battle.</summary>
    public const string NotParticipant = "combat_not_participant";

    /// <summary>The player gives orders more often than the settings allow.</summary>
    public const string OrderTooSoon = "combat_order_too_soon";

    /// <summary>A rule of a scenario names a condition, an action, a parameter or a number that cannot be used (task 00067).</summary>
    public const string ScenarioRuleInvalid = "combat_scenario_rule_invalid";

    /// <summary>The scenario has more rules than the settings allow (task 00067).</summary>
    public const string ScenarioRuleLimit = "combat_scenario_rule_limit";

    /// <summary>The scenario was saved by someone else since the player read it (task 00067).</summary>
    public const string ScenarioConflict = "combat_scenario_conflict";

    /// <summary>The template of a scenario does not exist or is archived (task 00067).</summary>
    public const string ScenarioTemplateUnknown = "combat_scenario_template_unknown";

    /// <summary>The scenario was checked a moment ago; the next check waits (task 00067).</summary>
    public const string ScenarioCheckTooSoon = "combat_scenario_check_too_soon";

    /// <summary>The fleet cannot be checked: it has no ships (task 00067).</summary>
    public const string ScenarioFleetEmpty = "combat_scenario_fleet_empty";

    public const string TrainingEmpty = "combat_training_empty";

    public const string TrainingShipLimit = "combat_training_ship_limit";

    public const string TrainingDesignUnknown = "combat_training_design_unknown";

    public const string TrainingHoldInvalid = "combat_training_hold_invalid";

    public const string TrainingSquadronInvalid = "combat_training_squadron_invalid";

    public const string TrainingSessionUnknown = "combat_training_session_unknown";
}
