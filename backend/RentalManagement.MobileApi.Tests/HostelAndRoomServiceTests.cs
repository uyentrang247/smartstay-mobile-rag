using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using RentalManagement.MobileApi.Common;
using RentalManagement.MobileApi.Data;
using RentalManagement.MobileApi.Models.DTOs;
using RentalManagement.MobileApi.Models.Entities;
using RentalManagement.MobileApi.Services;

namespace RentalManagement.MobileApi.Tests;

public class HostelAndRoomServiceTests
{
    private sealed class FakeFileStorageService : IFileStorageService
    {
        public List<string> DeletedPaths { get; } = [];

        public Task<string> SaveRoomImageAsync(IFormFile file, CancellationToken cancellationToken = default) =>
            Task.FromResult($"/uploads/rooms/{Guid.NewGuid():N}.jpg");

        public void DeletePublicFile(string? relativeUrl)
        {
            if (!string.IsNullOrWhiteSpace(relativeUrl))
                DeletedPaths.Add(relativeUrl);
        }
    }

    private static async Task<(AppDbContext Db, SqliteConnection Conn, long LandlordId, long HostelId)> CreateSeededDbAsync()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        await conn.OpenAsync();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(conn)
            .Options;

        var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var landlord = new User
        {
            FullName = "Chủ trọ A",
            Phone = "0901000001",
            Email = "landlorda@test.local",
            PasswordHash = "hash",
            Role = UserRoles.Landlord
        };
        var tenant = new User
        {
            FullName = "Khách thuê A",
            Phone = "0902000001",
            Email = "tenanta@test.local",
            PasswordHash = "hash",
            Role = UserRoles.Tenant
        };
        db.Users.AddRange(landlord, tenant);
        await db.SaveChangesAsync();

        var hostel = new Hostel
        {
            LandlordId = landlord.Id,
            Name = "Trọ gần ĐH Quy Nhơn",
            Address = "170 An Dương Vương, Quy Nhơn",
            Phone = "0901000001",
            Latitude = 13.7595,
            Longitude = 109.2195,
            ElectricityPrice = 3500,
            WaterPrice = 15000,
            ServiceFee = 100000
        };
        db.Hostels.Add(hostel);
        await db.SaveChangesAsync();

        return (db, conn, landlord.Id, hostel.Id);
    }

    [Fact]
    public async Task GetNearbyHostelsAsync_FiltersByRadiusAndSortsNearestFirst()
    {
        var (db, conn, _, _) = await CreateSeededDbAsync();
        await using var _ = conn;
        await using var __ = db;

        var landlord2 = new User
        {
            FullName = "Chủ trọ B",
            Phone = "0901000002",
            Email = "landlordb@test.local",
            PasswordHash = "hash",
            Role = UserRoles.Landlord
        };
        db.Users.Add(landlord2);
        await db.SaveChangesAsync();

        // ~3.5 km away from 13.7590, 109.2190
        db.Hostels.Add(new Hostel
        {
            LandlordId = landlord2.Id,
            Name = "Trọ xa 3.5km",
            Address = "Quy Nhơn",
            Phone = "0901000002",
            Latitude = 13.7905,
            Longitude = 109.2190
        });
        await db.SaveChangesAsync();

        var service = new HostelService(db);

        var within1Km = await service.GetNearbyHostelsAsync(13.7590, 109.2190, 1);
        Assert.Single(within1Km);
        Assert.Equal("Trọ gần ĐH Quy Nhơn", within1Km[0].Name);

        var within5Km = await service.GetNearbyHostelsAsync(13.7590, 109.2190, 5);
        Assert.Equal(2, within5Km.Count);
        Assert.True(within5Km[0].DistanceKm <= within5Km[1].DistanceKm);
    }

    [Fact]
    public async Task CreateRoomAsync_DuplicateCodeInSameHostel_Returns409()
    {
        var (db, conn, landlordId, _) = await CreateSeededDbAsync();
        await using var _ = conn;
        await using var __ = db;

        var service = new RoomService(db, new FakeFileStorageService());
        var req = new UpsertRoomRequest
        {
            Code = "P101",
            Floor = 1,
            Area = 22,
            Rent = 2200000,
            Deposit = 2200000,
            Capacity = 2,
            Amenities = "Máy lạnh, Wi-Fi"
        };

        var first = await service.CreateRoomAsync(landlordId, req);
        Assert.Equal(201, first.StatusCode);

        var duplicate = await service.CreateRoomAsync(landlordId, req);
        Assert.Equal(409, duplicate.StatusCode);
        Assert.NotNull(duplicate.Error);
    }

    [Fact]
    public async Task UpdateRoomStatusAsync_TogglesAvailableMaintenance_AndBlocksOccupied()
    {
        var (db, conn, landlordId, hostelId) = await CreateSeededDbAsync();
        await using var _ = conn;
        await using var __ = db;

        var room = new RoomEntity
        {
            HostelId = hostelId,
            Code = "P102",
            Floor = 1,
            Area = 20,
            Rent = 2000000,
            Deposit = 2000000,
            Capacity = 2,
            Status = RoomStatuses.Available
        };
        db.Rooms.Add(room);
        await db.SaveChangesAsync();

        var service = new RoomService(db, new FakeFileStorageService());

        var toMaintenance = await service.UpdateRoomStatusAsync(landlordId, room.Id, RoomStatuses.Maintenance);
        Assert.Equal(200, toMaintenance.StatusCode);
        Assert.Equal(RoomStatuses.Maintenance, toMaintenance.Data!.Status);

        var backToAvailable = await service.UpdateRoomStatusAsync(landlordId, room.Id, RoomStatuses.Available);
        Assert.Equal(200, backToAvailable.StatusCode);
        Assert.Equal(RoomStatuses.Available, backToAvailable.Data!.Status);

        room.Status = RoomStatuses.Occupied;
        await db.SaveChangesAsync();

        var blocked = await service.UpdateRoomStatusAsync(landlordId, room.Id, RoomStatuses.Maintenance);
        Assert.Equal(400, blocked.StatusCode);
    }

    [Fact]
    public async Task DeleteRoomAsync_BlocksWhenRoomHasAnyContract_AndDeletesWhenUnused()
    {
        var (db, conn, landlordId, hostelId) = await CreateSeededDbAsync();
        await using var _ = conn;
        await using var __ = db;

        var tenantId = await db.Users.Where(u => u.Role == UserRoles.Tenant).Select(u => u.Id).FirstAsync();

        var roomWithEndedContract = new RoomEntity
        {
            HostelId = hostelId,
            Code = "P201",
            Floor = 2,
            Area = 24,
            Rent = 2500000,
            Deposit = 2500000,
            Capacity = 2,
            Status = RoomStatuses.Available
        };
        var unusedRoom = new RoomEntity
        {
            HostelId = hostelId,
            Code = "P202",
            Floor = 2,
            Area = 24,
            Rent = 2500000,
            Deposit = 2500000,
            Capacity = 2,
            Status = RoomStatuses.Available
        };
        db.Rooms.AddRange(roomWithEndedContract, unusedRoom);
        await db.SaveChangesAsync();

        db.TenancyContracts.Add(new TenancyContract
        {
            LandlordId = landlordId,
            RoomId = roomWithEndedContract.Id,
            TenantId = tenantId,
            StartDate = DateTime.UtcNow.AddMonths(-6),
            EndDate = DateTime.UtcNow.AddMonths(-1),
            Rent = 2500000,
            Deposit = 2500000,
            Status = ContractStatuses.Ended
        });
        db.RoomImages.Add(new RoomImage { RoomId = unusedRoom.Id, Path = "/uploads/rooms/test.jpg", SortOrder = 1 });
        await db.SaveChangesAsync();

        var fakeStorage = new FakeFileStorageService();
        var service = new RoomService(db, fakeStorage);

        var blocked = await service.DeleteRoomAsync(landlordId, roomWithEndedContract.Id);
        Assert.False(blocked.Ok);
        Assert.Equal(409, blocked.StatusCode);

        var deleted = await service.DeleteRoomAsync(landlordId, unusedRoom.Id);
        Assert.True(deleted.Ok);
        Assert.Contains("/uploads/rooms/test.jpg", fakeStorage.DeletedPaths);
    }
}
