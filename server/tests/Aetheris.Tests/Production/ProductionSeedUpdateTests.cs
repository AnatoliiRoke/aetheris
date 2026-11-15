using Aetheris.Production;
using Aetheris.Production.Data;
using Aetheris.Production.Services;
using Aetheris.Tests.Infrastructure;
using Aetheris.Tests.Planets;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Aetheris.Tests.Production;

/// <summary>
/// What the start of the server writes into a database that was filled by an older seed (tasks 00061, 00072, 00073):
/// the data lives in the seed, not in scripts for the author and not in migrations.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class ProductionSeedUpdateTests
{
    private const string FuelUseCode = "char_fuel_use";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private readonly AetherisTestFactory _factory;

    /// <summary>
    /// Initializes a new instance of the <see cref="ProductionSeedUpdateTests"/> class.
    /// </summary>
    /// <param name="factory">The factory of the tests.</param>
    public ProductionSeedUpdateTests(AetherisTestFactory factory)
    {
        _factory = factory;
    }

    /// <summary>
    /// A characteristic that has no unit gets the unit of the starting data at the next start, and a unit that
    /// the admin panel has set stays.
    /// </summary>
    /// <returns>A task that completes when the assertion has been evaluated.</returns>
    [Fact]
    public async Task The_start_fills_an_empty_unit_and_keeps_a_unit_that_was_set()
    {
        await PlanetsTestData.ResetAsync(_factory);

        await using (AsyncServiceScope first = _factory.Services.CreateAsyncScope())
        {
            await first.ServiceProvider.GetRequiredService<IProductionModule>().EnsureAsync(Token);

            ProductionDbContext database = first.ServiceProvider.GetRequiredService<ProductionDbContext>();
            string expected = ProductionTextKeys.CharacteristicUnit(FuelUseCode);

            Assert.Equal(expected, await UnitAsync(database));

            // The state an older seed left: no unit.
            await database.Characteristics.Where(characteristic => characteristic.Code == FuelUseCode)
                .ExecuteUpdateAsync(setters => setters.SetProperty(characteristic => characteristic.UnitKey, (string?)null), Token);
        }

        await using (AsyncServiceScope second = _factory.Services.CreateAsyncScope())
        {
            await second.ServiceProvider.GetRequiredService<IProductionModule>().EnsureAsync(Token);

            ProductionDbContext database = second.ServiceProvider.GetRequiredService<ProductionDbContext>();

            Assert.Equal(ProductionTextKeys.CharacteristicUnit(FuelUseCode), await UnitAsync(database));

            // A unit set by hand is not replaced.
            await database.Characteristics.Where(characteristic => characteristic.Code == FuelUseCode)
                .ExecuteUpdateAsync(setters => setters.SetProperty(characteristic => characteristic.UnitKey, "custom.unit"), Token);
        }

        await using AsyncServiceScope third = _factory.Services.CreateAsyncScope();
        await third.ServiceProvider.GetRequiredService<IProductionModule>().EnsureAsync(Token);

        Assert.Equal("custom.unit", await UnitAsync(third.ServiceProvider.GetRequiredService<ProductionDbContext>()));
    }

    private static Task<string?> UnitAsync(ProductionDbContext database) =>
        database.Characteristics.AsNoTracking()
            .Where(characteristic => characteristic.Code == FuelUseCode)
            .Select(characteristic => characteristic.UnitKey)
            .SingleAsync(Token);
}
