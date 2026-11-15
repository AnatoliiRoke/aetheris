using Aetheris.Fleet.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Aetheris.Fleet.Data;

/// <summary>
/// The tables of the fleet module: the projects of the ships and their slots (task 00038,
/// section 3.2).
/// </summary>
/// <remarks>
/// The parts live in the tables of the production and the bodies in the tables of the world,
/// so this module keeps only their identifiers and reads them through the contracts of the
/// other modules, and its tables carry no foreign keys into the tables of the other modules.
/// Names are snake_case, and a reference to one row ends with <c>_id</c>
/// (documentation/tech/08, rule 3).
/// </remarks>
public sealed class FleetDbContext : DbContext
{
    /// <summary>
    /// The length of the name of a project.
    /// </summary>
    private const int NameLength = 128;

    /// <summary>
    /// The length of the identifier of a player.
    /// </summary>
    private const int PlayerIdLength = 450;

    /// <summary>
    /// The length of a state or a condition code.
    /// </summary>
    private const int CodeLength = 32;

    /// <summary>
    /// The length of the code of the reason a plan stopped.
    /// </summary>
    private const int PauseCodeLength = 64;

    /// <summary>
    /// The total digits of the speed of a flight.
    /// </summary>
    private const int SpeedPrecision = 18;

    /// <summary>
    /// The digits of the speed of a flight after the point.
    /// </summary>
    private const int SpeedScale = 6;

    /// <summary>
    /// The shutdown order stored when a row is written without the column (task 00062).
    /// A saved project sets its own number. The bounds of a sent number are 0 and 1000.
    /// </summary>
    /// <summary>The shutdown order a slot holds until the group order or the player sets it: the default of the column.</summary>
    public const short SlotPowerPriorityDefault = 100;

    /// <summary>
    /// Initializes a new instance of the <see cref="FleetDbContext"/> class.
    /// </summary>
    /// <param name="options">The database options.</param>
    public FleetDbContext(DbContextOptions<FleetDbContext> options)
        : base(options)
    {
    }

    /// <summary>Gets the projects of the ships.</summary>
    public DbSet<ShipDesignEntity> ShipDesigns => Set<ShipDesignEntity>();

    /// <summary>Gets the slots of the projects.</summary>
    public DbSet<ShipDesignSlotEntity> ShipDesignSlots => Set<ShipDesignSlotEntity>();

    /// <summary>Gets the lock rows of the shipyard queues.</summary>
    public DbSet<ShipyardQueueStateEntity> ShipyardQueueStates => Set<ShipyardQueueStateEntity>();

    /// <summary>Gets the records of the shipyard queues.</summary>
    public DbSet<ShipyardOrderEntity> ShipyardOrders => Set<ShipyardOrderEntity>();

    /// <summary>Gets the costs of the shipyard records.</summary>
    public DbSet<ShipyardOrderCostEntity> ShipyardOrderCosts => Set<ShipyardOrderCostEntity>();

    /// <summary>Gets the parts of the shipyard records.</summary>
    public DbSet<ShipyardOrderPartEntity> ShipyardOrderParts => Set<ShipyardOrderPartEntity>();

    /// <summary>Gets the finished ships.</summary>
    public DbSet<ShipEntity> Ships => Set<ShipEntity>();

    /// <summary>Gets the parts of the finished ships.</summary>
    public DbSet<ShipModuleEntity> ShipModules => Set<ShipModuleEntity>();

    /// <summary>Gets the costs copied onto the finished ships.</summary>
    public DbSet<ShipCostEntity> ShipCosts => Set<ShipCostEntity>();

    /// <summary>Gets the fleets (task 00040).</summary>
    public DbSet<FleetEntity> Fleets => Set<FleetEntity>();

    /// <summary>Gets the ships of the fleets (task 00040).</summary>
    public DbSet<FleetShipEntity> FleetShips => Set<FleetShipEntity>();

    /// <summary>Gets the battle formations of the fleets (task 00071).</summary>
    public DbSet<FleetBattleFormationEntity> BattleFormations => Set<FleetBattleFormationEntity>();

    /// <summary>Gets the squadrons of the battle formations (task 00071).</summary>
    public DbSet<FleetBattleSquadronEntity> BattleSquadrons => Set<FleetBattleSquadronEntity>();

    /// <summary>Gets the ships of the squadrons (task 00071).</summary>
    public DbSet<FleetBattleSquadronShipEntity> BattleSquadronShips => Set<FleetBattleSquadronShipEntity>();

    /// <summary>Gets the wanted shares of the common hold (task 00071).</summary>
    public DbSet<FleetBattleHoldShareEntity> BattleHoldShares => Set<FleetBattleHoldShareEntity>();

    /// <summary>Gets the lock rows of the fleets of the players (task 00040).</summary>
    public DbSet<FleetPlayerStateEntity> FleetPlayerStates => Set<FleetPlayerStateEntity>();

    /// <summary>Gets the flight plans of the fleets (task 00050).</summary>
    public DbSet<FlightPlanEntity> FlightPlans => Set<FlightPlanEntity>();

    /// <summary>Gets the orders of the flight plans (task 00050).</summary>
    public DbSet<FlightPlanOrderEntity> FlightPlanOrders => Set<FlightPlanOrderEntity>();

    /// <summary>Gets the cargo of the ships (task 00050).</summary>
    public DbSet<ShipCargoEntity> ShipCargos => Set<ShipCargoEntity>();

    /// <summary>Gets the parts the ships carry in their holds (task 00057).</summary>
    public DbSet<ShipPartCargoEntity> ShipPartCargos => Set<ShipPartCargoEntity>();

    /// <summary>Gets the cargo of the fleets (task 00050).</summary>
    public DbSet<FleetCargoEntity> FleetCargos => Set<FleetCargoEntity>();

    /// <summary>Gets the flights of the fleets that are under way (task 00053).</summary>
    public DbSet<FleetFlightEntity> FleetFlights => Set<FleetFlightEntity>();

    /// <summary>Gets the attacks that follow another fleet (task 00064).</summary>
    public DbSet<FleetAttackWatchEntity> AttackWatches => Set<FleetAttackWatchEntity>();

    /// <summary>Gets the protection of new players (task 00064).</summary>
    public DbSet<PlayerProtectionEntity> PlayerProtections => Set<PlayerProtectionEntity>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        ConfigureGameTables(modelBuilder);
        SnakeCaseNames.Apply(modelBuilder);
    }

    private static void ConfigureGameTables(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ShipDesignEntity>(entity =>
        {
            entity.ToTable("ship_design");
            entity.Property(e => e.OwnerPlayerId).HasMaxLength(PlayerIdLength);
            entity.Property(e => e.Name).HasMaxLength(NameLength);
            entity.HasIndex(e => e.OwnerPlayerId);
            entity.HasIndex(e => new { e.OwnerPlayerId, e.IsArchived });
            entity.HasIndex(e => e.PlanetId);
            entity.HasIndex(e => e.CreatedAt);
        });

        modelBuilder.Entity<ShipDesignSlotEntity>(entity =>
        {
            entity.ToTable("ship_design_slot");
            entity.HasIndex(e => e.DesignId);
            entity.HasIndex(e => new { e.DesignId, e.SlotIndex }).IsUnique();
            entity.HasOne<ShipDesignEntity>().WithMany().HasForeignKey(e => e.DesignId).OnDelete(DeleteBehavior.Cascade);
            // Zero is a real order: that slot turns off last. The database default covers a row
            // written without the column. EF must still store an explicit zero, so the column is
            // not treated as generated.
            entity.Property(e => e.PowerPriority)
                .HasDefaultValue(SlotPowerPriorityDefault)
                .ValueGeneratedNever();
            entity.ToTable(table => table.HasCheckConstraint(
                "ck_ship_design_slot_power_priority",
                "power_priority >= 0 AND power_priority <= 1000"));
        });

        modelBuilder.Entity<ShipyardQueueStateEntity>(entity =>
        {
            entity.ToTable("shipyard_queue_state");
            entity.HasKey(e => e.PlanetId);
            entity.Property(e => e.PlanetId).ValueGeneratedNever();
        });

        modelBuilder.Entity<ShipyardOrderEntity>(entity =>
        {
            entity.ToTable("shipyard_order");
            entity.Property(e => e.PlayerId).HasMaxLength(PlayerIdLength);
            entity.HasIndex(e => new { e.PlanetId, e.Position }).IsUnique();
            entity.HasIndex(e => e.PlayerId);
            entity.HasIndex(e => e.ShipDesignId);
            entity.Property(e => e.Kind).HasMaxLength(CodeLength).HasDefaultValue(ShipyardOrderKinds.Build);
            entity.HasIndex(e => e.RepairShipId).IsUnique().HasFilter("repair_ship_id IS NOT NULL");
            entity.HasOne<ShipDesignEntity>().WithMany().HasForeignKey(e => e.ShipDesignId).OnDelete(DeleteBehavior.Restrict);
            entity.ToTable(table => table.HasCheckConstraint("ck_shipyard_order_kind", "kind IN ('build', 'repair')"));
            entity.ToTable(table => table.HasCheckConstraint("ck_shipyard_order_repair_ship", "(kind = 'repair') = (repair_ship_id IS NOT NULL)"));
            entity.ToTable(table => table.HasCheckConstraint("ck_shipyard_order_position", "position >= 1"));
            entity.ToTable(table => table.HasCheckConstraint("ck_shipyard_order_duration", "base_duration_seconds >= 1"));
            entity.ToTable(table => table.HasCheckConstraint("ck_shipyard_order_crew", "crew >= 0"));
            entity.ToTable(table => table.HasCheckConstraint("ck_shipyard_order_quantity", "quantity >= 1"));
            entity.ToTable(table => table.HasCheckConstraint("ck_shipyard_order_produced", "produced_quantity >= 0"));
            entity.ToTable(table => table.HasCheckConstraint("ck_shipyard_order_produced_within", "produced_quantity <= quantity"));
        });

        modelBuilder.Entity<ShipyardOrderCostEntity>(entity =>
        {
            entity.ToTable("shipyard_order_cost");
            entity.HasIndex(e => new { e.OrderId, e.ResourceTypeId }).IsUnique();
            entity.HasOne<ShipyardOrderEntity>().WithMany(e => e.CostIds).HasForeignKey(e => e.OrderId).OnDelete(DeleteBehavior.Cascade);
            entity.ToTable(table => table.HasCheckConstraint("ck_shipyard_order_cost_amount", "amount >= 0"));
        });

        modelBuilder.Entity<ShipyardOrderPartEntity>(entity =>
        {
            entity.ToTable("shipyard_order_part");
            entity.HasIndex(e => e.OrderId);
            entity.HasOne<ShipyardOrderEntity>().WithMany(e => e.PartIds).HasForeignKey(e => e.OrderId).OnDelete(DeleteBehavior.Cascade);
            entity.ToTable(table => table.HasCheckConstraint("ck_shipyard_order_part_quantity", "quantity >= 0"));
        });

        modelBuilder.Entity<ShipEntity>(entity =>
        {
            entity.ToTable("ship");
            entity.Property(e => e.PlayerId).HasMaxLength(PlayerIdLength);
            entity.Property(e => e.StateCode).HasMaxLength(CodeLength);
            entity.HasIndex(e => e.PlayerId);
            entity.HasIndex(e => new { e.PlayerId, e.PlanetId });
            entity.HasIndex(e => e.ShipDesignId);
            entity.HasOne<ShipDesignEntity>().WithMany().HasForeignKey(e => e.ShipDesignId).OnDelete(DeleteBehavior.Restrict);
            entity.ToTable(table => table.HasCheckConstraint("ck_ship_crew", "crew >= 0"));
            entity.ToTable(table => table.HasCheckConstraint("ck_ship_hull_points", "hull_points IS NULL OR hull_points >= 0"));
            entity.ToTable(table => table.HasCheckConstraint("ck_ship_armor_points", "armor_points IS NULL OR armor_points >= 0"));
        });

        modelBuilder.Entity<ShipModuleEntity>(entity =>
        {
            entity.ToTable("ship_module");
            entity.Property(e => e.ConditionCode).HasMaxLength(CodeLength);
            entity.HasIndex(e => e.ShipId);
            entity.HasOne<ShipEntity>().WithMany(e => e.ModuleIds).HasForeignKey(e => e.ShipId).OnDelete(DeleteBehavior.Cascade);
            entity.ToTable(table => table.HasCheckConstraint("ck_ship_module_quantity", "quantity >= 0"));
        });

        modelBuilder.Entity<ShipCostEntity>(entity =>
        {
            entity.ToTable("ship_cost");
            entity.HasIndex(e => new { e.ShipId, e.ResourceTypeId }).IsUnique();
            entity.HasOne<ShipEntity>().WithMany(e => e.CostIds).HasForeignKey(e => e.ShipId).OnDelete(DeleteBehavior.Cascade);
            entity.ToTable(table => table.HasCheckConstraint("ck_ship_cost_amount", "amount >= 0"));
        });

        modelBuilder.Entity<FleetPlayerStateEntity>(entity =>
        {
            entity.ToTable("fleet_player_state");
            entity.HasKey(e => e.PlayerId);
            entity.Property(e => e.PlayerId).HasMaxLength(PlayerIdLength).ValueGeneratedNever();
        });

        modelBuilder.Entity<FleetEntity>(entity =>
        {
            entity.ToTable("fleet");
            entity.Property(e => e.PlayerId).HasMaxLength(PlayerIdLength);
            entity.Property(e => e.Name).HasMaxLength(NameLength);
            entity.Property(e => e.StateCode).HasMaxLength(CodeLength);
            entity.HasIndex(e => e.PlayerId);
            entity.HasIndex(e => new { e.PlayerId, e.PlanetId });
            entity.HasIndex(e => e.HomePlanetId);
            entity.HasIndex(e => e.ObjectId);
        });

        modelBuilder.Entity<FleetBattleFormationEntity>(entity =>
        {
            entity.ToTable("fleet_battle_formation");
            entity.Property(e => e.Name).HasMaxLength(Aetheris.Fleet.Services.BattleFormationValidator.NameMaxLength);
            entity.HasIndex(e => new { e.FleetId, e.Position }).IsUnique();
            // Exactly one default formation of a fleet: a second default is refused by the database.
            entity.HasIndex(e => e.FleetId).IsUnique().HasDatabaseName("ux_fleet_battle_formation_default").HasFilter("is_default");
            entity.HasOne<FleetEntity>().WithMany().HasForeignKey(e => e.FleetId).OnDelete(DeleteBehavior.Cascade);
            entity.ToTable(table => table.HasCheckConstraint("ck_fleet_battle_formation_position", "position >= 1"));
        });

        modelBuilder.Entity<FleetBattleSquadronEntity>(entity =>
        {
            entity.ToTable("fleet_battle_squadron");
            entity.Property(e => e.Name).HasMaxLength(Aetheris.Fleet.Services.BattleFormationValidator.NameMaxLength);
            entity.HasIndex(e => new { e.FormationId, e.Position }).IsUnique();
            entity.HasOne<FleetBattleFormationEntity>().WithMany(e => e.SquadronIds).HasForeignKey(e => e.FormationId).OnDelete(DeleteBehavior.Cascade);
            entity.ToTable(table => table.HasCheckConstraint("ck_fleet_battle_squadron_deploy", "deploy_x >= 0 AND deploy_x <= 1 AND deploy_y >= 0 AND deploy_y <= 1"));
        });

        modelBuilder.Entity<FleetBattleSquadronShipEntity>(entity =>
        {
            entity.ToTable("fleet_battle_squadron_ship");
            entity.HasKey(e => new { e.SquadronId, e.ShipId });
            // A ship is in one squadron of a formation: the pair of the formation and the ship is unique.
            entity.HasIndex(e => new { e.FormationId, e.ShipId }).IsUnique();
            entity.HasIndex(e => e.ShipId);
            entity.HasOne<FleetBattleSquadronEntity>().WithMany(e => e.ShipIds).HasForeignKey(e => e.SquadronId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<ShipEntity>().WithMany().HasForeignKey(e => e.ShipId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<FleetBattleHoldShareEntity>(entity =>
        {
            entity.ToTable("fleet_battle_hold_share");
            entity.HasKey(e => new { e.SquadronId, e.CargoKind, e.PartTypeId });
            entity.HasOne<FleetBattleSquadronEntity>().WithMany(e => e.HoldShareIds).HasForeignKey(e => e.SquadronId).OnDelete(DeleteBehavior.Cascade);
            entity.ToTable(table => table.HasCheckConstraint("ck_fleet_battle_hold_share_share", "share >= 0 AND share <= 1"));
        });

        modelBuilder.Entity<FleetShipEntity>(entity =>
        {
            entity.ToTable("fleet_ship");
            entity.HasIndex(e => e.ShipId).IsUnique();
            entity.HasIndex(e => new { e.FleetId, e.Position }).IsUnique();
            entity.HasOne<FleetEntity>().WithMany(e => e.ShipIds).HasForeignKey(e => e.FleetId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<ShipEntity>().WithMany().HasForeignKey(e => e.ShipId).OnDelete(DeleteBehavior.Restrict);
            entity.ToTable(table => table.HasCheckConstraint("ck_fleet_ship_position", "position >= 1"));
        });

        modelBuilder.Entity<FlightPlanEntity>(entity =>
        {
            entity.ToTable("flight_plan");
            entity.Property(e => e.PlayerId).HasMaxLength(PlayerIdLength);
            entity.Property(e => e.StateCode).HasMaxLength(CodeLength);
            entity.Property(e => e.PauseCode).HasMaxLength(PauseCodeLength);
            entity.Property(e => e.Intercept).HasDefaultValue(false);
            entity.HasIndex(e => e.PlayerId);
            entity.HasIndex(e => e.FleetId).IsUnique();
            entity.HasOne<FleetEntity>().WithMany().HasForeignKey(e => e.FleetId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<FlightPlanOrderEntity>(entity =>
        {
            entity.ToTable("flight_plan_order");
            entity.Property(e => e.TypeCode).HasMaxLength(CodeLength);
            entity.Property(e => e.TargetKind).HasMaxLength(CodeLength);
            entity.Property(e => e.Command).HasMaxLength(CodeLength);
            entity.Property(e => e.Leg).HasMaxLength(CodeLength);
            entity.HasIndex(e => e.FlightPlanId);
            entity.HasIndex(e => new { e.FlightPlanId, e.Position }).IsUnique();
            entity.HasIndex(e => e.GroupKey);
            entity.HasOne<FlightPlanEntity>().WithMany(e => e.OrderIds).HasForeignKey(e => e.FlightPlanId).OnDelete(DeleteBehavior.Cascade);
            entity.ToTable(table => table.HasCheckConstraint("ck_flight_plan_order_position", "position >= 1"));
            entity.ToTable(table => table.HasCheckConstraint("ck_flight_plan_order_duration", "duration_seconds >= 0"));
            entity.ToTable(table => table.HasCheckConstraint("ck_flight_plan_order_leg", "leg IS NULL OR leg IN ('normal','to_edge','ftl','from_edge')"));
        });

        modelBuilder.Entity<ShipCargoEntity>(entity =>
        {
            entity.ToTable("ship_cargo");
            entity.HasIndex(e => e.ShipId);
            entity.HasIndex(e => new { e.ShipId, e.ResourceId }).IsUnique();
            entity.HasOne<ShipEntity>().WithMany().HasForeignKey(e => e.ShipId).OnDelete(DeleteBehavior.Cascade);
            entity.ToTable(table => table.HasCheckConstraint("ck_ship_cargo_amount", "amount >= 0"));
        });

        modelBuilder.Entity<ShipPartCargoEntity>(entity =>
        {
            entity.ToTable("ship_part_cargo");
            entity.HasIndex(e => e.ShipId);
            entity.HasIndex(e => new { e.ShipId, e.PartTypeId, e.MarkLevel, e.HasRaceBonus }).IsUnique();
            entity.HasOne<ShipEntity>().WithMany().HasForeignKey(e => e.ShipId).OnDelete(DeleteBehavior.Cascade);
            entity.ToTable(table => table.HasCheckConstraint("ck_ship_part_cargo_quantity", "quantity >= 0"));
        });

        modelBuilder.Entity<FleetCargoEntity>(entity =>
        {
            entity.ToTable("fleet_cargo");
            entity.HasIndex(e => e.FleetId);
            entity.HasIndex(e => new { e.FleetId, e.ResourceId }).IsUnique();
            entity.HasOne<FleetEntity>().WithMany().HasForeignKey(e => e.FleetId).OnDelete(DeleteBehavior.Cascade);
            entity.ToTable(table => table.HasCheckConstraint("ck_fleet_cargo_amount", "amount >= 0"));
        });

        modelBuilder.Entity<FleetFlightEntity>(entity =>
        {
            entity.ToTable("fleet_flight");
            entity.Property(e => e.Speed).HasPrecision(SpeedPrecision, SpeedScale);
            entity.Property(e => e.LegKind).HasMaxLength(CodeLength);
            entity.HasIndex(e => e.FleetId).IsUnique();
            entity.HasOne<FleetEntity>().WithMany().HasForeignKey(e => e.FleetId).OnDelete(DeleteBehavior.Cascade);
            entity.ToTable(table => table.HasCheckConstraint("ck_fleet_flight_distance", "distance >= 0"));
            entity.ToTable(table => table.HasCheckConstraint("ck_fleet_flight_time", "arrives_at >= started_at"));
            entity.ToTable(table => table.HasCheckConstraint("ck_fleet_flight_leg_kind", "leg_kind IN ('normal','hyper','jump')"));
        });

        modelBuilder.Entity<FleetAttackWatchEntity>(entity =>
        {
            entity.ToTable("fleet_attack_watch");
            entity.HasIndex(e => e.TargetFleetId);
            entity.HasIndex(e => new { e.AttackerFleetId, e.TargetFleetId }).IsUnique();
        });

        modelBuilder.Entity<PlayerProtectionEntity>(entity =>
        {
            entity.ToTable("player_protection");
            entity.HasKey(e => e.PlayerId);
            entity.Property(e => e.PlayerId).HasMaxLength(PlayerIdLength);
        });
    }
}
