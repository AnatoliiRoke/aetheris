using Aetheris.Combat.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Aetheris.Combat.Data;

/// <summary>
/// The tables of the combat module: the target rules and the behaviors (task 00062).
/// </summary>
public sealed class CombatDbContext : DbContext
{
    private const int CodeLength = 64;

    private const int NameLength = 256;

    /// <summary>The length of the identifier of a player.</summary>
    private const int PlayerIdLength = 450;

    /// <summary>The length of a state, a phase or a role.</summary>
    private const int StateLength = 32;

    /// <summary>
    /// Initializes a new instance of the <see cref="CombatDbContext"/> class.
    /// </summary>
    /// <param name="options">The database options.</param>
    public CombatDbContext(DbContextOptions<CombatDbContext> options)
        : base(options)
    {
    }

    /// <summary>Gets the target rules.</summary>
    public DbSet<TargetRuleEntity> TargetRules => Set<TargetRuleEntity>();

    /// <summary>Gets the behaviors.</summary>
    public DbSet<BehaviorEntity> Behaviors => Set<BehaviorEntity>();

    /// <summary>Gets the battles (task 00064).</summary>
    public DbSet<CombatBattleEntity> Battles => Set<CombatBattleEntity>();

    /// <summary>Gets the sides of the battles (task 00064).</summary>
    public DbSet<CombatSideEntity> Sides => Set<CombatSideEntity>();

    /// <summary>Gets the fleets that are in a battle (task 00064).</summary>
    public DbSet<CombatFleetEntity> CombatFleets => Set<CombatFleetEntity>();

    /// <summary>Gets the objects copied onto a field (task 00064).</summary>
    public DbSet<CombatFieldObjectEntity> FieldObjects => Set<CombatFieldObjectEntity>();

    /// <summary>Gets the squadrons of the battles (task 00065).</summary>
    public DbSet<CombatSquadronEntity> Squadrons => Set<CombatSquadronEntity>();

    /// <summary>Gets the orders of the squadrons (task 00065).</summary>
    public DbSet<CombatOrderEntity> Orders => Set<CombatOrderEntity>();

    /// <summary>Gets the states of the battles at the start of each cycle (task 00065).</summary>
    public DbSet<CombatStateEntity> States => Set<CombatStateEntity>();

    /// <summary>Gets the segments of the cycles (task 00065).</summary>
    public DbSet<CombatSegmentEntity> Segments => Set<CombatSegmentEntity>();

    /// <summary>Gets what the ships carry into the battles (task 00065).</summary>
    public DbSet<CombatShipHoldEntity> ShipHolds => Set<CombatShipHoldEntity>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        Configure(modelBuilder.Entity<TargetRuleEntity>(), "target_rule");
        Configure(modelBuilder.Entity<BehaviorEntity>(), "behavior");
        ConfigureBattles(modelBuilder);
        SnakeCaseNames.Apply(modelBuilder);
    }

    private static void ConfigureBattles(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CombatSquadronEntity>(entity =>
        {
            entity.ToTable("combat_squadron");
            entity.HasIndex(row => row.BattleId);
            entity.HasIndex(row => row.FleetId);
        });

        modelBuilder.Entity<CombatOrderEntity>(entity =>
        {
            entity.ToTable("combat_order");
            entity.Property(row => row.OrderJson).HasColumnType("jsonb");
            entity.HasIndex(row => new { row.BattleId, row.Cycle, row.SquadronId }).IsUnique();
        });

        modelBuilder.Entity<CombatStateEntity>(entity =>
        {
            entity.ToTable("combat_state");
            entity.HasKey(row => new { row.BattleId, row.Cycle });
        });

        modelBuilder.Entity<CombatSegmentEntity>(entity =>
        {
            entity.ToTable("combat_segment");
            entity.HasKey(row => new { row.BattleId, row.Cycle });
            entity.Property(row => row.TracksJson).HasColumnType("jsonb");
            entity.Property(row => row.LogJson).HasColumnType("jsonb");
        });

        modelBuilder.Entity<CombatShipHoldEntity>(entity =>
        {
            entity.ToTable("combat_ship_hold");
            entity.HasKey(row => new { row.BattleId, row.ShipId, row.Kind, row.PartTypeId });
        });

        modelBuilder.Entity<CombatBattleEntity>(entity =>
        {
            entity.ToTable("combat_battle");
            entity.Property(row => row.State).HasMaxLength(StateLength);
            entity.Property(row => row.Phase).HasMaxLength(StateLength);
            entity.HasIndex(row => row.State);
            entity.HasIndex(row => new { row.SectorId, row.State });
            entity.ToTable(table => table.HasCheckConstraint("ck_combat_battle_state", "state IN ('active','finished')"));
            entity.ToTable(table => table.HasCheckConstraint("ck_combat_battle_phase", "phase IN ('deploy','orders','resolve','finished')"));
        });

        modelBuilder.Entity<CombatSideEntity>(entity =>
        {
            entity.ToTable("combat_side");
            entity.Property(row => row.Role).HasMaxLength(StateLength);
            entity.HasIndex(row => row.BattleId);
            entity.ToTable(table => table.HasCheckConstraint("ck_combat_side_role", "role IN ('attacker','defender')"));
        });

        modelBuilder.Entity<CombatFleetEntity>(entity =>
        {
            entity.ToTable("combat_fleet");
            entity.Property(row => row.PlayerId).HasMaxLength(PlayerIdLength);
            entity.HasIndex(row => new { row.BattleId, row.FleetId }).IsUnique();
            entity.HasIndex(row => row.FleetId);
            entity.HasIndex(row => row.PlayerId);
        });

        modelBuilder.Entity<CombatFieldObjectEntity>(entity =>
        {
            entity.ToTable("combat_field_object");
            entity.Property(row => row.Kind).HasMaxLength(StateLength);
            entity.HasIndex(row => row.BattleId);
        });
    }

    private static void Configure<TRow>(EntityTypeBuilder<TRow> entity, string table)
        where TRow : class, ICombatRuleRow
    {
        entity.ToTable(table);
        entity.Property(row => row.Code).HasMaxLength(CodeLength);
        entity.Property(row => row.LogicCode).HasMaxLength(CodeLength);
        entity.Property(row => row.NameKey).HasMaxLength(NameLength);
        entity.Property(row => row.DescriptionKey).HasMaxLength(NameLength);
        entity.Property(row => row.ImageKey).HasMaxLength(CodeLength);
        entity.HasIndex(row => row.Code).IsUnique();
        entity.HasIndex(row => row.LogicCode).IsUnique();
        entity.Property(row => row.IsArchived).HasDefaultValue(false);
    }
}
