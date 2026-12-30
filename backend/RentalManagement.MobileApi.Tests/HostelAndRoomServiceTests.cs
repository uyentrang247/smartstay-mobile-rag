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

        // Xác nhận xóa mềm (IsDeleted = true) đồng bộ với HostelService
        var softDeletedRoom = await db.Rooms.AsNoTracking().FirstOrDefaultAsync(r => r.Id == unusedRoom.Id);
        Assert.NotNull(softDeletedRoom);
        Assert.True(softDeletedRoom!.IsDeleted);
        var visibleRooms = await service.GetMyRoomsAsync(landlordId);
        Assert.DoesNotContain(visibleRooms, r => r.Id == unusedRoom.Id);
    }

    [Fact]
    public async Task MultiLandlordIsolation_ThreeLandlordsSeeOnlyOwnData_AndGuestSeesAllThree()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        await conn.OpenAsync();
        await using var _ = conn;

        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
        await using var db = new AppDbContext(options);
        await AppDbSeeder.SeedDevelopmentAsync(db);

        var hostelService = new HostelService(db);
        var roomService = new RoomService(db, new FakeFileStorageService());

        // Guest xem bản đồ quanh ĐH Quy Nhơn (bán kính 5km) phải thấy đủ 3 khu trọ
        var guestVisible = await hostelService.GetNearbyHostelsAsync(13.7588, 109.2187, 5);
        Assert.Equal(3, guestVisible.Count);

        var landlords = await db.Users
            .Where(u => u.Role == UserRoles.Landlord)
            .OrderBy(u => u.Id)
            .ToListAsync();
        Assert.Equal(3, landlords.Count);

        // Chuyển qua lại giữa 3 tài khoản chủ trọ: mỗi chủ chỉ thấy đúng khu trọ & phòng của mình
        var seenHostelIds = new HashSet<long>();
        foreach (var landlord in landlords)
        {
            var myHostel = await hostelService.GetMyHostelAsync(landlord.Id);
            Assert.NotNull(myHostel);
            Assert.Equal(landlord.Id, myHostel!.LandlordId);
            Assert.True(seenHostelIds.Add(myHostel.Id));

            var myRooms = await roomService.GetMyRoomsAsync(landlord.Id);
            Assert.Equal(2, myRooms.Count);
            Assert.All(myRooms, r => Assert.Equal(myHostel.Id, r.HostelId));
        }
    }

    [Fact]
    public async Task CrossLandlordWriteAndDelete_HostelsAndRooms_Returns403()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        await conn.OpenAsync();
        await using var _ = conn;

        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
        await using var db = new AppDbContext(options);
        await AppDbSeeder.SeedDevelopmentAsync(db);

        var landlords = await db.Users
            .Where(u => u.Role == UserRoles.Landlord)
            .OrderBy(u => u.Id)
            .ToListAsync();
        var landlord1 = landlords[0];
        var landlord2 = landlords[1];

        var hostel2 = await db.Hostels.FirstAsync(h => h.LandlordId == landlord2.Id);
        var roomOfLandlord2 = await db.Rooms.FirstAsync(r => r.HostelId == hostel2.Id && r.Status == RoomStatuses.Available);

        var hostelService = new HostelService(db);
        var roomService = new RoomService(db, new FakeFileStorageService());

        var updateHostelReq = new UpdateHostelRequest
        {
            Name = "Hack Hostel",
            Address = "Hack Address",
            Phone = "0999999999",
            Latitude = 13.75,
            Longitude = 109.22,
            ElectricityPrice = 3000,
            WaterPrice = 10000,
            ServiceFee = 50000
        };
        var putHostel = await hostelService.UpdateHostelByIdAsync(landlord1.Id, hostel2.Id, updateHostelReq);
        Assert.Equal(403, putHostel.StatusCode);

        var deleteHostel = await hostelService.DeleteHostelByIdAsync(landlord1.Id, hostel2.Id);
        Assert.Equal(403, deleteHostel.StatusCode);

        var updateRoomReq = new UpsertRoomRequest
        {
            Code = "HACK",
            Floor = 1,
            Area = 20,
            Rent = 1000000,
            Deposit = 1000000,
            Capacity = 2
        };
        var putRoom = await roomService.UpdateRoomAsync(landlord1.Id, roomOfLandlord2.Id, updateRoomReq);
        Assert.Equal(403, putRoom.StatusCode);

        var patchRoom = await roomService.UpdateRoomStatusAsync(landlord1.Id, roomOfLandlord2.Id, RoomStatuses.Maintenance);
        Assert.Equal(403, patchRoom.StatusCode);

        var deleteRoom = await roomService.DeleteRoomAsync(landlord1.Id, roomOfLandlord2.Id);
        Assert.Equal(403, deleteRoom.StatusCode);

        var deleteImage = await roomService.DeleteRoomImageAsync(landlord1.Id, roomOfLandlord2.Id, 999);
        Assert.Equal(403, deleteImage.StatusCode);
    }

    [Fact]
    public async Task ContractRoomStatusSync_CreateContractMarksOccupied_EndContractReleasesAvailable()
    {
        var (db, conn, landlordId, hostelId) = await CreateSeededDbAsync();
        await using var _ = conn;
        await using var __ = db;

        var tenantId = await db.Users.Where(u => u.Role == UserRoles.Tenant).Select(u => u.Id).FirstAsync();
        var room = new RoomEntity
        {
            HostelId = hostelId,
            Code = "P301",
            Floor = 3,
            Area = 22,
            Rent = 2300000,
            Deposit = 2300000,
            Capacity = 2,
            Amenities = "Máy lạnh, Ban công",
            Status = RoomStatuses.Available
        };
        db.Rooms.Add(room);
        await db.SaveChangesAsync();

        var service = new RoomService(db, new FakeFileStorageService());

        // 1. Tạo HĐ -> chuyển phòng sang OCCUPIED
        var occupied = await service.MarkRoomOccupiedForContractAsync(landlordId, room.Id);
        Assert.True(occupied.Ok);
        Assert.Equal(RoomStatuses.Occupied, (await db.Rooms.FindAsync(room.Id))!.Status);

        var contract = new TenancyContract
        {
            LandlordId = landlordId,
            RoomId = room.Id,
            TenantId = tenantId,
            StartDate = DateTime.UtcNow.Date,
            EndDate = DateTime.UtcNow.Date.AddMonths(6),
            Rent = room.Rent,
            Deposit = room.Deposit,
            Status = ContractStatuses.Active
        };
        db.TenancyContracts.Add(contract);
        await db.SaveChangesAsync();

        // 2. Phòng OCCUPIED không được đổi tay sang Trống hoặc Bảo trì
        var blockAvailable = await service.UpdateRoomStatusAsync(landlordId, room.Id, RoomStatuses.Available);
        Assert.Equal(400, blockAvailable.StatusCode);
        var blockMaint = await service.UpdateRoomStatusAsync(landlordId, room.Id, RoomStatuses.Maintenance);
        Assert.Equal(400, blockMaint.StatusCode);

        // Chưa kết thúc HĐ thì không được release phòng
        var blockRelease = await service.ReleaseRoomOnContractEndedAsync(landlordId, room.Id);
        Assert.False(blockRelease.Ok);
        Assert.Equal(409, blockRelease.StatusCode);

        // 3. Kết thúc HĐ -> phòng về AVAILABLE và có thể đổi tay lại
        contract.Status = ContractStatuses.Ended;
        await db.SaveChangesAsync();

        var released = await service.ReleaseRoomOnContractEndedAsync(landlordId, room.Id);
        Assert.True(released.Ok);
        Assert.Equal(RoomStatuses.Available, (await db.Rooms.FindAsync(room.Id))!.Status);

        var canMaintainNow = await service.UpdateRoomStatusAsync(landlordId, room.Id, RoomStatuses.Maintenance);
        Assert.Equal(200, canMaintainNow.StatusCode);
    }

    [Fact]
    public async Task GetMyRoomsAsync_SupportsStatusFloorAndKeywordFilter()
    {
        var (db, conn, landlordId, hostelId) = await CreateSeededDbAsync();
        await using var _ = conn;
        await using var __ = db;

        db.Rooms.AddRange(
            new RoomEntity { HostelId = hostelId, Code = "P101", Floor = 1, Area = 20, Rent = 1800000, Deposit = 1800000, Capacity = 2, Amenities = "Máy lạnh, Wi-Fi", Status = RoomStatuses.Available },
            new RoomEntity { HostelId = hostelId, Code = "P201", Floor = 2, Area = 24, Rent = 2200000, Deposit = 2200000, Capacity = 2, Amenities = "Ban công", Status = RoomStatuses.Occupied },
            new RoomEntity { HostelId = hostelId, Code = "P202", Floor = 2, Area = 22, Rent = 2000000, Deposit = 2000000, Capacity = 2, Amenities = "Gác lửng", Status = RoomStatuses.Maintenance }
        );
        await db.SaveChangesAsync();

        var service = new RoomService(db, new FakeFileStorageService());

        var onlyMaint = await service.GetMyRoomsAsync(landlordId, status: RoomStatuses.Maintenance);
        Assert.Single(onlyMaint);
        Assert.Equal("P202", onlyMaint[0].Code);

        var floor2 = await service.GetMyRoomsAsync(landlordId, floor: 2);
        Assert.Equal(2, floor2.Count);

        var searchAmenity = await service.GetMyRoomsAsync(landlordId, q: "máy lạnh");
        Assert.Single(searchAmenity);
        Assert.Equal("P101", searchAmenity[0].Code);
    }
}
