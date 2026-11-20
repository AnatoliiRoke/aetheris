using Aetheris.Combat.Engine;
using Aetheris.Combat.Services;
using Aetheris.Fleet.Api;
using Aetheris.Fleet.Data.Entities;
using Aetheris.Production.Api;

namespace Aetheris.Tests.Combat;

/// <summary>The mapper turns catalog rows into a state without the database (task 00063).</summary>
public sealed class ShipStateBuilderTests
{
    private const long CopyStride = 1_000_000_000_000L;

    [Fact]
    public void A_plate_fills_the_armor_and_a_shield_stores_a_percent_as_a_share()
    {
        ShipState ship = Only(Stack(2, false, priority: 10), Plate(2, integrity: 75, weight: 12));
        ShipState shielded = Map(
            new FittedShip(1, 1, 240, [HullStack(), Stack(3, false, priority: 10)]),
            Catalog(hull: Hull(), modules: [Shield(3)]));

        Assert.Equal(ModuleKinds.Armor, ship.Modules[0].Kind);
        Assert.Equal(75, ship.Armor);
        Assert.Equal(1, ship.ArmorShare);
        Assert.Equal(0.6, shielded.EnergyBlock);
        Assert.Equal(0.6, shielded.KineticBlock);
        Assert.Equal(125, shielded.ShieldNow);
        Assert.False(shielded.IsCarrier);
    }

    [Fact]
    public void Quantity_expands_copies_and_a_destroyed_stack_stays_off()
    {
        ShipState copies = Map(
            new FittedShip(1, 1, 0, [HullStack(), Stack(5, false, quantity: 3, priority: 10)]),
            Catalog(hull: Hull(), modules: [Plate(5, integrity: 10)]));
        ShipState destroyed = Map(
            new FittedShip(1, 1, 0, [HullStack(), Stack(5, false, conditionCode: ShipModuleConditions.Destroyed, priority: 10)]),
            Catalog(hull: Hull(), modules: [Plate(5, integrity: 10)]));

        Assert.Equal(3, copies.Modules.Count);
        Assert.Equal(5, copies.Modules[0].ModuleId);
        Assert.Equal(5 + CopyStride, copies.Modules[1].ModuleId);
        Assert.Equal(5 + (CopyStride * 2), copies.Modules[2].ModuleId);
        Assert.Equal(30, copies.Armor);
        Assert.Equal(0, destroyed.Modules[0].Integrity);
        Assert.False(destroyed.Modules[0].On);
        Assert.Equal(0, destroyed.Armor);
    }

    [Fact]
    public void A_launcher_reaches_as_far_as_its_round_and_a_gun_keeps_its_own_range()
    {
        ShipAmmunitionDto torpedo = new(9, 380, PartDamageKinds.Kinetic, 0, 194, 2300);
        ShipState launcher = Map(
            new FittedShip(1, 1, 0, [HullStack(), Stack(8, false, priority: 20)]),
            Catalog(hull: Hull(), modules: [Module(8, launcherSize: 3, priority: 20, ammunitionIds: [9])], ammunition: [torpedo]));
        ShipState gun = Map(
            new FittedShip(1, 1, 0, [HullStack(), Stack(8, false, priority: 20)]),
            Catalog(hull: Hull(), modules: [Module(8, damage: 10, priority: 20, ammunitionIds: [9])], ammunition: [torpedo]));

        Assert.Equal(2300, launcher.Modules[0].Facts.Range);
        Assert.Equal(0, gun.Modules[0].Facts.Range);
    }

    [Fact]
    public void A_weapon_copies_the_lowest_round_and_a_launcher_becomes_a_missile()
    {
        ShipModuleDto weapon = Module(
            8,
            damage: 0,
            launcherSize: 2,
            magazine: 4,
            priority: 20,
            ammunitionIds: [9, 4]);
        ShipState ship = Map(
            new FittedShip(1, 1, 0, [HullStack(), Stack(8, false, priority: 20)]),
            Catalog(
                hull: Hull(),
                modules: [weapon],
                ammunition:
                [
                    new ShipAmmunitionDto(9, 5, PartDamageKinds.Kinetic, 2, 10),
                    new ShipAmmunitionDto(4, 41, PartDamageKinds.Kinetic, 2, 80),
                ]));

        ModuleFacts facts = ship.Modules[0].Facts;

        Assert.Equal(ModuleKinds.Weapon, ship.Modules[0].Kind);
        Assert.Equal(41, facts.Damage);
        Assert.Equal(80, facts.FlightSpeed);
        Assert.Equal(DamageKinds.Missile, facts.DamageKind);
        Assert.Equal(4, facts.AmmoPartTypeId);
    }

    [Fact]
    public void A_missile_count_is_not_a_chance_and_speed_stays_on_the_facts()
    {
        ShipModuleDto stopper = Module(
            6,
            priority: 50,
            facts: [new ShipModuleFactDto(CharacteristicKinds.Missiles, "n", null, 161, 1)]);
        ShipModuleDto computer = Module(
            7,
            priority: 50,
            facts: [new ShipModuleFactDto(CharacteristicKinds.Speed, "n", null, 110, 1)]);
        ShipState ship = Map(
            new FittedShip(1, 1, 0, [HullStack(), Stack(6, false), Stack(7, false)]),
            Catalog(hull: Hull(signature: 0.6m, leash: 800), modules: [stopper, computer]));

        Assert.Equal(ModuleKinds.AntiMissile, ship.Modules[0].Kind);
        Assert.Equal(0, ship.Modules[0].Facts.AntiMissileChance);
        Assert.Equal(161, ship.Modules[0].Facts.Missiles);
        Assert.Equal(ModuleKinds.Other, ship.Modules[1].Kind);
        Assert.Equal(110, ship.Modules[1].Facts.Speed);
        Assert.Equal(0.6, ship.Signature);
        // A hull with a leash radius is a carrier: it can launch the drones of its hold.
        Assert.True(ship.IsCarrier);
    }

    /// <summary>The drives of the ordinary class push a ship in a battle the way they do in a flight: the ordinary and the gravitational drive do, the hyperdrive and the jump drive do not (task 00074).</summary>
    [Fact]
    public void Only_the_drives_of_the_ordinary_class_give_push_in_a_battle()
    {
        ShipState ship = Map(
            new FittedShip(1, 1, 0, [HullStack(), Stack(10, false), Stack(11, false), Stack(12, false), Stack(13, false), Stack(14, false)]),
            Catalog(
                hull: Hull(),
                modules:
                [
                    Module(10, drivePush: 100, engineKind: "normal"),
                    Module(11, drivePush: 500, engineKind: "gravity"),
                    Module(12, drivePush: 1200, engineKind: "hyper"),
                    Module(13, drivePush: 5000, engineKind: "jump"),
                    Module(14, drivePush: 50),
                ]));

        Assert.Equal([100d, 500d, 0d, 0d, 50d], ship.Modules.Select(module => module.Facts.DrivePush));
    }

    [Fact]
    public void Condition_scales_integrity_and_the_hold_maps_are_not_shared()
    {
        ShipState half = Map(
            new FittedShip(1, 1, 10, [HullStack(conditionPercent: 50), Stack(2, false, conditionPercent: 50, priority: 10)]),
            Catalog(hull: Hull(integrity: 1000, weight: 10), modules: [Plate(2, integrity: 100, weight: 30, signatureCut: 60)]));
        ShipState other = Map(
            new FittedShip(2, 1, 0, [HullStack()]),
            Catalog(hull: Hull()));

        Assert.Equal(500, half.Hull);
        Assert.Equal(1000, half.HullMax);
        Assert.Equal(50, half.Armor);
        Assert.Equal(100, half.ArmorMax);
        Assert.Equal(4, half.LoadFactor);
        Assert.Equal(0.6, half.SignatureCut);
        Assert.False(ReferenceEquals(half.Ammo, other.Ammo));
        Assert.False(ReferenceEquals(half.HoldDrones, other.HoldDrones));
    }

    [Fact]
    public void A_missing_part_or_a_missing_shutdown_order_is_refused()
    {
        Assert.Throws<InvalidOperationException>(() => Map(
            new FittedShip(1, 1, 0, [HullStack(), Stack(99, false, priority: 10)]),
            Catalog(hull: Hull())));
        Assert.Throws<InvalidOperationException>(() => Map(
            new FittedShip(1, 1, 0, [HullStack(), Stack(2, false)]),
            Catalog(hull: Hull(), modules: [Plate(2, priority: null)])));
        Assert.Throws<InvalidOperationException>(() => Map(
            new FittedShip(1, 1, 0, [Stack(2, false, priority: 10)]),
            Catalog(hull: Hull(), modules: [Plate(2)])));
    }

    private static ShipState Only(FittedModule stack, ShipModuleDto part) =>
        Map(new FittedShip(1, 1, 0, [HullStack(), stack]), Catalog(hull: Hull(), modules: [part]));

    private static ShipState Map(FittedShip fitted, ShipCatalogDto catalog) =>
        ShipStateBuilder.Map([fitted], catalog)[0];

    private static ShipCatalogDto Catalog(
        ShipHullDto hull,
        IReadOnlyList<ShipModuleDto>? modules = null,
        IReadOnlyList<ShipAmmunitionDto>? ammunition = null) =>
        new([hull], modules ?? [], [], ammunition ?? []);

    [Fact]
    public void A_hull_with_a_leash_is_a_carrier_and_every_drone_hull_gives_a_pattern()
    {
        ShipHullDto carrier = Hull(leash: 1200);
        ShipHullDto strike = DroneHull(5, new DroneFactsDto(9, 1, 50, 0, 0));
        ShipHullDto jammer = DroneHull(6, new DroneFactsDto(0, 0, 0, 0, 0.3m));
        ShipHullDto medic = DroneHull(7, new DroneFactsDto(0, 0, 0, 40, 0));
        ShipCatalogDto catalog = new([carrier, strike, jammer, medic], [], [], []);

        ShipState ship = Map(new FittedShip(1, 1, 0, [HullStack()]), catalog);

        Assert.True(ship.IsCarrier);
        Assert.Equal(3, ship.DronePatterns!.Count);

        DronePattern attack = ship.DronePatterns.Single(pattern => pattern.PartTypeId == 5);
        Assert.Equal(250, attack.Hull);
        Assert.Equal(200, attack.Speed);
        Assert.Equal(0.2, attack.Signature);
        Assert.Equal(1200, attack.LeashRadius);
        Assert.Equal(13, attack.HullGroupId);
        Assert.Equal(9, attack.Weapon.Damage);
        Assert.Equal(1, attack.Weapon.Rate);
        Assert.Equal(50, attack.Weapon.Range);
        Assert.False(attack.RepairDrone);

        Assert.Equal(0.3, ship.DronePatterns.Single(pattern => pattern.PartTypeId == 6).EwMalus);

        DronePattern repair = ship.DronePatterns.Single(pattern => pattern.PartTypeId == 7);
        Assert.True(repair.RepairDrone);
        Assert.Equal(40, repair.Repair);

        ShipState plain = Map(new FittedShip(2, 1, 0, [HullStack()]), new ShipCatalogDto([Hull(), strike], [], [], []));

        Assert.False(plain.IsCarrier);
        Assert.Null(plain.DronePatterns);
    }

    private static ShipHullDto DroneHull(int id, DroneFactsDto facts) =>
        new(id, "d" + id, "n", "d", null, 13, "g13", "gn", "drone", 0, 0, 100, 250, 100, false, Signature: 0.2m, DroneSpeed: 200, Drone: facts);

    private static ShipHullDto Hull(decimal integrity = 1000, decimal weight = 0, decimal signature = 1, decimal leash = 0) =>
        new(1, "h", "n", "d", null, 12, "g", "gn", "combat", 1, 0, 0, integrity, weight, false, Signature: signature, LeashRadius: leash);

    private static FittedModule HullStack(int conditionPercent = 100) =>
        new(1, 1, 1, conditionPercent, ShipModuleConditions.Intact, 1, true, null);

    private static FittedModule Stack(
        long moduleId,
        bool isHull,
        int conditionPercent = 100,
        string conditionCode = ShipModuleConditions.Intact,
        long quantity = 1,
        short? priority = null) =>
        new(moduleId, (int)moduleId, 1, conditionPercent, conditionCode, quantity, isHull, priority);

    private static ShipModuleDto Plate(
        int id,
        decimal integrity = 75,
        decimal weight = 1,
        decimal signatureCut = 0,
        short? priority = 50) =>
        Module(id, integrity: integrity, weight: weight, signatureCut: signatureCut, priority: priority);

    private static ShipModuleDto Shield(int id) =>
        Module(id, shieldCapacity: 125, energyBlock: 60, kineticBlock: 60, integrity: 100, priority: 10);

    private static ShipModuleDto Module(
        int id,
        string? component = null,
        decimal energyUse = 0,
        decimal power = 0,
        decimal drivePush = 0,
        string? engineKind = null,
        decimal damage = 0,
        decimal shieldCapacity = 0,
        decimal weight = 1,
        decimal integrity = 0,
        decimal rate = 0,
        decimal launcherSize = 0,
        decimal signatureCut = 0,
        short? priority = 50,
        decimal magazine = 0,
        decimal energyBlock = 0,
        decimal kineticBlock = 0,
        IReadOnlyList<int>? ammunitionIds = null,
        IReadOnlyList<ShipModuleFactDto>? facts = null) =>
        new(
            id,
            "m",
            "n",
            "d",
            null,
            1,
            "g",
            "gn",
            "role",
            component,
            [],
            [],
            energyUse,
            power,
            0,
            drivePush,
            damage,
            null,
            shieldCapacity,
            weight,
            [1],
            false,
            Integrity: integrity,
            SignatureCut: signatureCut,
            DefaultPowerPriority: priority,
            Rate: rate,
            LauncherSize: launcherSize,
            Magazine: magazine,
            EnergyBlock: energyBlock,
            KineticBlock: kineticBlock,
            AmmunitionIds: ammunitionIds,
            Facts: facts,
            EngineKind: engineKind);
}
