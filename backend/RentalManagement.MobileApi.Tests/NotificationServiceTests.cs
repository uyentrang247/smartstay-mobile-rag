using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using RentalManagement.MobileApi.Data;
using RentalManagement.MobileApi.Services;

namespace RentalManagement.MobileApi.Tests;

public class NotificationServiceTests
{
    [Fact]
    public async Task UserCannotReadOrMarkAnotherUsersNotification()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options);
        await AppDbSeeder.SeedDevelopmentAsync(db);
        var users = await db.Users.Select(x => x.Id).Take(2).ToListAsync();
        var service = new NotificationService(db);
        var item = await service.CreateAsync(users[0], "Hóa đơn mới", "Kiểm tra hóa đơn", "INVOICE", 42);
        Assert.Equal(1, await service.UnreadCountAsync(users[0]));
        Assert.Empty(await service.ListAsync(users[1]));
        Assert.False(await service.MarkReadAsync(users[1], item.Id));
        Assert.True(await service.MarkReadAsync(users[0], item.Id));
        Assert.Equal(0, await service.UnreadCountAsync(users[0]));
    }
}
