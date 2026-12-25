using Microsoft.EntityFrameworkCore;
using RentalManagement.MobileApi.Common;
using RentalManagement.MobileApi.Models.Entities;

namespace RentalManagement.MobileApi.Data;

public static class AppDbSeeder
{
    public const string DemoPassword = "123456";

    public static async Task SeedDevelopmentAsync(AppDbContext db, CancellationToken cancellationToken = default)
    {
        // EnsureCreated skips all EF tables when RagVectorStore has already created its own tables.
        var connection = db.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
            await connection.OpenAsync(cancellationToken);
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT 1 FROM sqlite_master WHERE type='table' AND name='Users' LIMIT 1";
            if (await command.ExecuteScalarAsync(cancellationToken) is null)
                await db.Database.ExecuteSqlRawAsync(db.Database.GenerateCreateScript(), cancellationToken);
        }
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (!await db.Landmarks.AnyAsync(cancellationToken))
        {
            db.Landmarks.Add(new Landmark { Name = "Đại học Quy Nhơn", Latitude = 13.7588, Longitude = 109.2187 });
        }

        if (!await db.Hostels.AnyAsync(cancellationToken))
        {
            var demoHash = BCrypt.Net.BCrypt.HashPassword(DemoPassword);
            var samples = new[]
            {
                ("Chủ trọ An", "0900000001", "an@example.invalid", "Khu trọ An", 13.7600, 109.2170),
                ("Chủ trọ Bình", "0900000002", "binh@example.invalid", "Khu trọ Bình", 13.7550, 109.2220),
                ("Chủ trọ Chi", "0900000003", "chi@example.invalid", "Khu trọ Chi", 13.7650, 109.2300)
            };
            for (var i = 0; i < samples.Length; i++)
            {
                var (owner, phone, email, hostelName, latitude, longitude) = samples[i];
                var user = new User { FullName = owner, Phone = phone, Email = email, PasswordHash = demoHash, Role = UserRoles.Landlord };
                var hostel = new Hostel { LandlordId = 0, Name = hostelName, Address = "Quy Nhơn, Bình Định", Phone = phone, Latitude = latitude, Longitude = longitude, ElectricityPrice = 3500, WaterPrice = 15000, ServiceFee = 50000 };
                db.Users.Add(user);
                await db.SaveChangesAsync(cancellationToken);
                hostel.LandlordId = user.Id;
                db.Hostels.Add(hostel);
                await db.SaveChangesAsync(cancellationToken);
                var occupiedRoom = new RoomEntity { HostelId = hostel.Id, Code = "101", Floor = 1, Area = 20, Rent = 1800000, Deposit = 1800000, Capacity = 2, Status = RoomStatuses.Occupied };
                db.Rooms.AddRange(
                    occupiedRoom,
                    new RoomEntity { HostelId = hostel.Id, Code = "102", Floor = 1, Area = 25, Rent = 2200000, Deposit = 2200000, Capacity = 3, Status = RoomStatuses.Available });
                var tenant = new User { FullName = $"Khách thuê {i + 1}", Phone = $"091000000{i + 1}", Email = $"tenant{i + 1}@example.invalid", PasswordHash = demoHash, Role = UserRoles.Tenant, LandlordId = user.Id };
                db.Users.Add(tenant);
                await db.SaveChangesAsync(cancellationToken);
                db.TenancyContracts.Add(new TenancyContract
                {
                    LandlordId = user.Id, RoomId = occupiedRoom.Id, TenantId = tenant.Id,
                    StartDate = DateTime.UtcNow.Date.AddDays(-1), EndDate = DateTime.UtcNow.Date.AddMonths(6),
                    Rent = occupiedRoom.Rent, Deposit = occupiedRoom.Deposit, Status = ContractStatuses.Active
                });
            }
        }
        else
        {
            var uninitialized = await db.Users.Where(u => u.PasswordHash == "!").ToListAsync(cancellationToken);
            if (uninitialized.Count > 0)
            {
                var demoHash = BCrypt.Net.BCrypt.HashPassword(DemoPassword);
                foreach (var u in uninitialized)
                    u.PasswordHash = demoHash;
            }
        }
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
