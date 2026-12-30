using Microsoft.EntityFrameworkCore;
using RentalManagement.MobileApi.Common;
using RentalManagement.MobileApi.Data;
using RentalManagement.MobileApi.Models.DTOs;
using RentalManagement.MobileApi.Models.Entities;

namespace RentalManagement.MobileApi.Services;

public class RoomService(AppDbContext db, IFileStorageService fileStorage)
{
    public async Task<List<RoomSummaryDto>> SearchRoomsAsync(
        long? hostelId,
        string? status,
        decimal? minRent,
        decimal? maxRent,
        int? floor,
        int? minCapacity,
        CancellationToken ct = default)
    {
        var query = db.Rooms.AsNoTracking().Where(r => !r.IsDeleted);

        if (hostelId.HasValue)
            query = query.Where(r => r.HostelId == hostelId.Value);
        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(r => r.Status == status.Trim().ToUpperInvariant());
        if (minRent.HasValue)
            query = query.Where(r => r.Rent >= minRent.Value);
        if (maxRent.HasValue)
            query = query.Where(r => r.Rent <= maxRent.Value);
        if (floor.HasValue)
            query = query.Where(r => r.Floor == floor.Value);
        if (minCapacity.HasValue)
            query = query.Where(r => r.Capacity >= minCapacity.Value);

        var rooms = await query
            .OrderBy(r => r.Floor)
            .ThenBy(r => r.Code)
            .ToListAsync(ct);

        return await MapRoomSummariesAsync(rooms, ct);
    }

    public async Task<RoomDetailDto?> GetRoomDetailAsync(long roomId, CancellationToken ct = default)
    {
        var room = await db.Rooms.AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == roomId && !r.IsDeleted, ct);
        if (room is null)
            return null;

        var hostel = await db.Hostels.AsNoTracking()
            .FirstOrDefaultAsync(h => h.Id == room.HostelId && !h.IsDeleted, ct);
        if (hostel is null)
            return null;

        var images = await db.RoomImages.AsNoTracking()
            .Where(i => i.RoomId == room.Id && !i.IsDeleted)
            .OrderBy(i => i.SortOrder)
            .ThenBy(i => i.Id)
            .Select(i => new RoomImageDto(i.Id, i.Path, i.SortOrder))
            .ToListAsync(ct);

        return new RoomDetailDto(
            room.Id, hostel.Id, hostel.Name, hostel.Address, hostel.Phone,
            hostel.Latitude, hostel.Longitude, hostel.ElectricityPrice, hostel.WaterPrice, hostel.ServiceFee,
            room.Code, room.Floor, room.Area, room.Rent, room.Deposit,
            room.Capacity, room.Amenities, room.Status, images);
    }

    public async Task<List<RoomSummaryDto>> GetMyRoomsAsync(
        long landlordId,
        string? status = null,
        int? floor = null,
        string? q = null,
        CancellationToken ct = default)
    {
        var hostel = await db.Hostels.AsNoTracking()
            .FirstOrDefaultAsync(h => h.LandlordId == landlordId && !h.IsDeleted, ct);
        if (hostel is null)
            return [];

        var query = db.Rooms.AsNoTracking()
            .Where(r => r.HostelId == hostel.Id && !r.IsDeleted);

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(r => r.Status == status.Trim().ToUpperInvariant());
        if (floor.HasValue)
            query = query.Where(r => r.Floor == floor.Value);

        var rooms = await query
            .OrderBy(r => r.Floor)
            .ThenBy(r => r.Code)
            .ToListAsync(ct);

        if (!string.IsNullOrWhiteSpace(q))
        {
            var keyword = q.Trim();
            rooms = rooms
                .Where(r =>
                    r.Code.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                    r.Amenities.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                    $"tầng {r.Floor}".Contains(keyword, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        return await MapRoomSummariesAsync(rooms, ct);
    }

    public async Task<(RoomDetailDto? Data, string? Error, int StatusCode)> CreateRoomAsync(
        long landlordId,
        UpsertRoomRequest req,
        CancellationToken ct = default)
    {
        var validationError = ValidateRoomRequest(req);
        if (validationError is not null)
            return (null, validationError, 400);

        var hostel = await db.Hostels
            .FirstOrDefaultAsync(h => h.LandlordId == landlordId && !h.IsDeleted, ct);
        if (hostel is null)
            return (null, "Chủ trọ chưa có khu trọ.", 404);

        var normalizedCode = req.Code.Trim().ToUpperInvariant();
        var isDuplicate = await db.Rooms.AnyAsync(
            r => r.HostelId == hostel.Id && !r.IsDeleted && r.Code.ToUpper() == normalizedCode, ct);
        if (isDuplicate)
            return (null, $"Mã phòng '{normalizedCode}' đã tồn tại trong khu trọ.", 409);

        var room = new RoomEntity
        {
            HostelId = hostel.Id,
            Code = normalizedCode,
            Floor = req.Floor,
            Area = req.Area,
            Rent = req.Rent,
            Deposit = req.Deposit,
            Capacity = req.Capacity,
            Amenities = req.Amenities?.Trim() ?? string.Empty,
            Status = RoomStatuses.Available
        };

        db.Rooms.Add(room);
        await db.SaveChangesAsync(ct);

        return (await GetRoomDetailAsync(room.Id, ct), null, 201);
    }

    public async Task<(RoomDetailDto? Data, string? Error, int StatusCode)> UpdateRoomAsync(
        long landlordId,
        long roomId,
        UpsertRoomRequest req,
        CancellationToken ct = default)
    {
        var validationError = ValidateRoomRequest(req);
        if (validationError is not null)
            return (null, validationError, 400);

        var (room, ownershipError, ownershipStatus) = await FindOwnedRoomAsync(landlordId, roomId, ct);
        if (room is null)
            return (null, ownershipError, ownershipStatus);

        var normalizedCode = req.Code.Trim().ToUpperInvariant();
        var isDuplicate = await db.Rooms.AnyAsync(
            r => r.HostelId == room.HostelId && r.Id != roomId && !r.IsDeleted && r.Code.ToUpper() == normalizedCode, ct);
        if (isDuplicate)
            return (null, $"Mã phòng '{normalizedCode}' đã tồn tại trong khu trọ.", 409);

        room.Code = normalizedCode;
        room.Floor = req.Floor;
        room.Area = req.Area;
        room.Rent = req.Rent;
        room.Deposit = req.Deposit;
        room.Capacity = req.Capacity;
        room.Amenities = req.Amenities?.Trim() ?? string.Empty;
        room.UpdatedAt = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);
        return (await GetRoomDetailAsync(room.Id, ct), null, 200);
    }

    public async Task<(RoomDetailDto? Data, string? Error, int StatusCode)> UpdateRoomStatusAsync(
        long landlordId,
        long roomId,
        string newStatus,
        CancellationToken ct = default)
    {
        var normalized = (newStatus ?? string.Empty).Trim().ToUpperInvariant();
        if (normalized != RoomStatuses.Available && normalized != RoomStatuses.Maintenance)
            return (null, "Chỉ được đổi thủ công giữa AVAILABLE (Trống) và MAINTENANCE (Bảo trì).", 400);

        var (room, ownershipError, ownershipStatus) = await FindOwnedRoomAsync(landlordId, roomId, ct);
        if (room is null)
            return (null, ownershipError, ownershipStatus);

        if (room.Status == RoomStatuses.Occupied)
            return (null, "Phòng đang có người thuê (OCCUPIED), không thể đổi trạng thái thủ công. Chỉ về Trống khi kết thúc hợp đồng.", 400);

        room.Status = normalized;
        room.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);

        return (await GetRoomDetailAsync(room.Id, ct), null, 200);
    }

    /// <summary>
    /// Đồng bộ trạng thái phòng sang OCCUPIED khi tạo hợp đồng ACTIVE (phối hợp với ContractService).
    /// </summary>
    public async Task<(bool Ok, string? Error, int StatusCode)> MarkRoomOccupiedForContractAsync(
        long landlordId,
        long roomId,
        CancellationToken ct = default)
    {
        var (room, ownershipError, ownershipStatus) = await FindOwnedRoomAsync(landlordId, roomId, ct);
        if (room is null)
            return (false, ownershipError, ownershipStatus);

        if (room.Status != RoomStatuses.Available)
            return (false, "Chỉ có thể tạo hợp đồng cho phòng đang ở trạng thái Trống (AVAILABLE).", 409);

        room.Status = RoomStatuses.Occupied;
        room.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return (true, null, 200);
    }

    /// <summary>
    /// Đồng bộ trạng thái phòng về AVAILABLE khi kết thúc hợp đồng ACTIVE (phối hợp với ContractService).
    /// </summary>
    public async Task<(bool Ok, string? Error, int StatusCode)> ReleaseRoomOnContractEndedAsync(
        long landlordId,
        long roomId,
        CancellationToken ct = default)
    {
        var (room, ownershipError, ownershipStatus) = await FindOwnedRoomAsync(landlordId, roomId, ct);
        if (room is null)
            return (false, ownershipError, ownershipStatus);

        var stillHasActiveContract = await db.TenancyContracts.AnyAsync(
            c => c.RoomId == roomId && !c.IsDeleted && c.Status == ContractStatuses.Active, ct);
        if (stillHasActiveContract)
            return (false, "Phòng vẫn còn hợp đồng đang hiệu lực (ACTIVE), chưa thể trả về Trống.", 409);

        room.Status = RoomStatuses.Available;
        room.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return (true, null, 200);
    }

    public async Task<(bool Ok, string? Error, int StatusCode)> DeleteRoomAsync(
        long landlordId,
        long roomId,
        CancellationToken ct = default)
    {
        var (room, ownershipError, ownershipStatus) = await FindOwnedRoomAsync(landlordId, roomId, ct);
        if (room is null)
            return (false, ownershipError, ownershipStatus);

        if (room.Status == RoomStatuses.Occupied)
            return (false, "Không thể xóa phòng đang có người thuê (OCCUPIED).", 409);

        var hasAnyContract = await db.TenancyContracts.AnyAsync(c => c.RoomId == roomId, ct);
        if (hasAnyContract)
            return (false, "Không thể xóa phòng đã từng có hợp đồng.", 409);

        var now = DateTime.UtcNow;
        var images = await db.RoomImages
            .Where(i => i.RoomId == roomId && !i.IsDeleted)
            .ToListAsync(ct);
        foreach (var img in images)
        {
            fileStorage.DeletePublicFile(img.Path);
            img.IsDeleted = true;
            img.UpdatedAt = now;
        }

        room.IsDeleted = true;
        room.UpdatedAt = now;
        await db.SaveChangesAsync(ct);

        return (true, null, 200);
    }

    public async Task<(List<RoomImageDto>? Data, string? Error, int StatusCode)> UploadRoomImagesAsync(
        long landlordId,
        long roomId,
        List<IFormFile> files,
        CancellationToken ct = default)
    {
        if (files is null || files.Count == 0)
            return (null, "Vui lòng chọn ít nhất 1 ảnh.", 400);

        var (room, ownershipError, ownershipStatus) = await FindOwnedRoomAsync(landlordId, roomId, ct);
        if (room is null)
            return (null, ownershipError, ownershipStatus);

        var nextOrder = await db.RoomImages
            .Where(i => i.RoomId == roomId && !i.IsDeleted)
            .Select(i => (int?)i.SortOrder)
            .MaxAsync(ct) ?? 0;

        var savedPaths = new List<string>();
        try
        {
            foreach (var file in files)
            {
                var path = await fileStorage.SaveRoomImageAsync(file, ct);
                savedPaths.Add(path);
                db.RoomImages.Add(new RoomImage
                {
                    RoomId = roomId,
                    Path = path,
                    SortOrder = ++nextOrder
                });
            }

            await db.SaveChangesAsync(ct);
        }
        catch (InvalidOperationException ex)
        {
            foreach (var p in savedPaths)
                fileStorage.DeletePublicFile(p);
            return (null, ex.Message, 400);
        }

        var allImages = await db.RoomImages.AsNoTracking()
            .Where(i => i.RoomId == roomId && !i.IsDeleted)
            .OrderBy(i => i.SortOrder)
            .ThenBy(i => i.Id)
            .Select(i => new RoomImageDto(i.Id, i.Path, i.SortOrder))
            .ToListAsync(ct);

        return (allImages, null, 200);
    }

    public async Task<(bool Ok, string? Error, int StatusCode)> DeleteRoomImageAsync(
        long landlordId,
        long roomId,
        long imageId,
        CancellationToken ct = default)
    {
        var (room, ownershipError, ownershipStatus) = await FindOwnedRoomAsync(landlordId, roomId, ct);
        if (room is null)
            return (false, ownershipError, ownershipStatus);

        var img = await db.RoomImages.FirstOrDefaultAsync(i => i.Id == imageId && i.RoomId == roomId && !i.IsDeleted, ct);
        if (img is null)
            return (false, "Không tìm thấy ảnh phòng.", 404);

        fileStorage.DeletePublicFile(img.Path);
        img.IsDeleted = true;
        img.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return (true, null, 200);
    }

    private async Task<(RoomEntity? Room, string? Error, int StatusCode)> FindOwnedRoomAsync(
        long landlordId,
        long roomId,
        CancellationToken ct)
    {
        var roomWithOwner = await (
            from r in db.Rooms
            join h in db.Hostels on r.HostelId equals h.Id
            where r.Id == roomId && !r.IsDeleted && !h.IsDeleted
            select new { Room = r, h.LandlordId }
        ).FirstOrDefaultAsync(ct);

        if (roomWithOwner is null)
            return (null, "Không tìm thấy phòng.", 404);

        if (roomWithOwner.LandlordId != landlordId)
            return (null, "Bạn không có quyền thao tác trên phòng thuộc khu trọ của chủ trọ khác.", 403);

        return (roomWithOwner.Room, null, 200);
    }

    private async Task<List<RoomSummaryDto>> MapRoomSummariesAsync(List<RoomEntity> rooms, CancellationToken ct)
    {
        if (rooms.Count == 0)
            return [];

        var roomIds = rooms.Select(r => r.Id).ToList();
        var hostelIds = rooms.Select(r => r.HostelId).Distinct().ToList();

        var hostelNames = await db.Hostels.AsNoTracking()
            .Where(h => hostelIds.Contains(h.Id))
            .ToDictionaryAsync(h => h.Id, h => h.Name, ct);

        var imagesByRoom = (await db.RoomImages.AsNoTracking()
            .Where(i => roomIds.Contains(i.RoomId) && !i.IsDeleted)
            .OrderBy(i => i.SortOrder)
            .ThenBy(i => i.Id)
            .ToListAsync(ct))
            .GroupBy(i => i.RoomId)
            .ToDictionary(g => g.Key, g => g.Select(i => new RoomImageDto(i.Id, i.Path, i.SortOrder)).ToList());

        return rooms.Select(r =>
        {
            imagesByRoom.TryGetValue(r.Id, out var imgs);
            imgs ??= [];
            hostelNames.TryGetValue(r.HostelId, out var hostelName);

            return new RoomSummaryDto(
                r.Id, r.HostelId, hostelName ?? string.Empty, r.Code, r.Floor,
                r.Area, r.Rent, r.Deposit, r.Capacity, r.Amenities, r.Status,
                imgs.FirstOrDefault()?.Path, imgs);
        }).ToList();
    }

    private static string? ValidateRoomRequest(UpsertRoomRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Code)) return "Mã phòng không được để trống.";
        if (req.Floor < 0) return "Số tầng không hợp lệ.";
        if (req.Area <= 0) return "Diện tích phải lớn hơn 0.";
        if (req.Rent < 0 || req.Deposit < 0) return "Giá thuê và tiền cọc không được âm.";
        if (req.Capacity <= 0) return "Sức chứa phải lớn hơn 0.";
        return null;
    }
}