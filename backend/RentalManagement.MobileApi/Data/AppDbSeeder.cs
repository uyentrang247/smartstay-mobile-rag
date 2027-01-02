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

        await EnsureInvoiceSnapshotColumnsAsync(db, cancellationToken);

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
                ("Chủ trọ An", "0900000001", "chutro1@gmail.com", "Khu trọ An", 13.7600, 109.2170),
                ("Chủ trọ Bình", "0900000002", "chutro2@gmail.com", "Khu trọ Bình", 13.7550, 109.2220),
                ("Chủ trọ Chi", "0900000003", "chutro3@gmail.com", "Khu trọ Chi", 13.7650, 109.2300)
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
                var tenant = new User { FullName = $"Khách thuê {i + 1}", Phone = $"091000000{i + 1}", Email = $"khach{i + 1}@gmail.com", PasswordHash = demoHash, Role = UserRoles.Tenant, LandlordId = user.Id };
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

            var legacyEmailMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["an@example.invalid"] = "chutro1@gmail.com",
                ["binh@example.invalid"] = "chutro2@gmail.com",
                ["chi@example.invalid"] = "chutro3@gmail.com",
                ["tenant1@example.invalid"] = "khach1@gmail.com",
                ["tenant2@example.invalid"] = "khach2@gmail.com",
                ["tenant3@example.invalid"] = "khach3@gmail.com"
            };
            var legacyUsers = await db.Users
                .Where(u => u.Email != null && legacyEmailMap.Keys.Contains(u.Email))
                .ToListAsync(cancellationToken);
            if (legacyUsers.Count > 0)
            {
                var existingEmails = new HashSet<string>(
                    await db.Users.Where(u => u.Email != null).Select(u => u.Email!).ToListAsync(cancellationToken),
                    StringComparer.OrdinalIgnoreCase);
                foreach (var u in legacyUsers)
                {
                    if (u.Email is not null && legacyEmailMap.TryGetValue(u.Email, out var nextEmail) && existingEmails.Add(nextEmail))
                        u.Email = nextEmail;
                }
            }
        }
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static async Task EnsureInvoiceSnapshotColumnsAsync(AppDbContext db, CancellationToken ct)
    {
        var conn = db.Database.GetDbConnection();
        if (conn.State != System.Data.ConnectionState.Open)
            await conn.OpenAsync(ct);

        var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "PRAGMA table_info(Invoices);";
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
                existing.Add(reader.GetString(1));
        }

        if (existing.Count == 0)
            return;

                if (!existing.Contains("RoomRent"))
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE Invoices ADD COLUMN RoomRent TEXT NOT NULL DEFAULT '0';", ct);
        if (!existing.Contains("ElectricityPrice"))
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE Invoices ADD COLUMN ElectricityPrice TEXT NOT NULL DEFAULT '0';", ct);
        if (!existing.Contains("WaterPrice"))
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE Invoices ADD COLUMN WaterPrice TEXT NOT NULL DEFAULT '0';", ct);
        if (!existing.Contains("ServiceFee"))
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE Invoices ADD COLUMN ServiceFee TEXT NOT NULL DEFAULT '0';", ct);
    }
}