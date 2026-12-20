using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using RentalManagement.MobileApi.Data;
using RentalManagement.MobileApi.Models.Entities;
using RentalManagement.MobileApi.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using RentalManagement.MobileApi.Rag.Data;

namespace RentalManagement.MobileApi.Tests;

public class AppDbSeederTests
{
    [Fact]
    public async Task SeedDevelopment_CreatesThreeIndependentHostels_AndIsIdempotent()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);

        await AppDbSeeder.SeedDevelopmentAsync(db);
        await AppDbSeeder.SeedDevelopmentAsync(db);

        Assert.Equal(6, await db.Users.CountAsync());
        Assert.Equal(3, await db.Hostels.CountAsync());
        Assert.Equal(6, await db.Rooms.CountAsync());
        Assert.Equal(3, await db.TenancyContracts.CountAsync());
        Assert.Equal(3, await db.Rooms.CountAsync(r => r.Status == "OCCUPIED"));
        Assert.Equal(3, await db.Rooms.CountAsync(r => r.Status == "AVAILABLE"));
        Assert.Equal(1, await db.Landmarks.CountAsync());
        Assert.Equal(3, await db.Hostels.Select(x => x.LandlordId).Distinct().CountAsync());
        Assert.All(await db.Hostels.ToListAsync(), h => Assert.Equal(2, db.Rooms.Count(r => r.HostelId == h.Id)));
        Assert.All(await db.TenancyContracts.ToListAsync(), c => Assert.Equal(c.LandlordId, db.Hostels.Single(h => h.Id == db.Rooms.Single(r => r.Id == c.RoomId).HostelId).LandlordId));
    }

    [Fact]
    public async Task DuplicateRoomCodeWithinHostel_IsRejected()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await AppDbSeeder.SeedDevelopmentAsync(db);
        var hostelId = await db.Hostels.Select(x => x.Id).FirstAsync();
        db.Rooms.Add(new RoomEntity { HostelId = hostelId, Code = "101" });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task SeededContract_IsVisibleToActiveContractChecker()
    {
        var path = Path.Combine(Path.GetTempPath(), $"smartstay_seed_{Guid.NewGuid():N}.db");
        try
        {
            var connectionString = $"Data Source={path};Pooling=False";
            var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connectionString).Options;
            long tenantId;
            await using (var db = new AppDbContext(options))
            {
                await AppDbSeeder.SeedDevelopmentAsync(db);
                tenantId = await db.Users.Where(u => u.Role == "TENANT").Select(u => u.Id).FirstAsync();
            }
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = connectionString
            }).Build();
            var checker = new SqliteActiveContractChecker(config, NullLogger<SqliteActiveContractChecker>.Instance);
            Assert.True(await checker.HasActiveContractAsync(tenantId));
            Assert.False(await checker.HasActiveContractAsync(999999));
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public async Task SeedDevelopment_WorksWhenRagTablesAlreadyExist()
    {
        var path = Path.Combine(Path.GetTempPath(), $"smartstay_rag_first_{Guid.NewGuid():N}.db");
        try
        {
            var connectionString = $"Data Source={path};Pooling=False";
            _ = new RagVectorStore(connectionString);
            var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connectionString).Options;
            await using var db = new AppDbContext(options);
            await AppDbSeeder.SeedDevelopmentAsync(db);
            Assert.Equal(3, await db.Hostels.CountAsync());
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }
}
