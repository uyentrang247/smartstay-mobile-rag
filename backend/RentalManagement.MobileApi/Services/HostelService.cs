using Microsoft.EntityFrameworkCore;
using RentalManagement.MobileApi.Common;
using RentalManagement.MobileApi.Data;
using RentalManagement.MobileApi.Models.DTOs;

namespace RentalManagement.MobileApi.Services;

public class HostelService(AppDbContext db)
{
    public static double CalculateHaversineKm(double lat1, double lon1, double lat2, double lon2)
    {
        const double earthRadiusKm = 6371.0;
        var dLat = ToRadians(lat2 - lat1);
        var dLon = ToRadians(lon2 - lon1);

        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(ToRadians(lat1)) * Math.Cos(ToRadians(lat2)) *
                Math.Sin(dLon / 2) * Math.Sin(dLon / 2);

        var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        return Math.Round(earthRadiusKm * c, 2);
    }

    private static double ToRadians(double degrees) => degrees * Math.PI / 180.0;

    public async Task<List<LandmarkDto>> GetLandmarksAsync(CancellationToken ct = default)
    {
        return await db.Landmarks
            .AsNoTracking()
            .Where(x => !x.IsDeleted)
            .OrderBy(x => x.Id)
            .Select(x => new LandmarkDto(x.Id, x.Name, x.Latitude, x.Longitude))
            .ToListAsync(ct);
    }

    public async Task<List<NearbyHostelDto>> GetNearbyHostelsAsync(
        double lat,
        double lng,
        double radiusKm = 3,
        CancellationToken ct = default)
    {
        var allowedRadius = radiusKm is 1 or 3 or 5 ? radiusKm : 3;

        var hostels = await db.Hostels
            .AsNoTracking()
            .Where(x => !x.IsDeleted)
            .ToListAsync(ct);

        var availableRooms = await db.Rooms
            .AsNoTracking()
            .Where(x => !x.IsDeleted && x.Status == RoomStatuses.Available)
            .ToListAsync(ct);

        var roomsByHostel = availableRooms
            .GroupBy(r => r.HostelId)
            .ToDictionary(g => g.Key, g => g.ToList());

        return hostels
            .Select(h =>
            {
                var distance = CalculateHaversineKm(lat, lng, h.Latitude, h.Longitude);
                roomsByHostel.TryGetValue(h.Id, out var freeRooms);
                freeRooms ??= [];

                return new NearbyHostelDto(
                    h.Id,
                    h.LandlordId,
                    h.Name,
                    h.Address,
                    h.Phone,
                    h.Latitude,
                    h.Longitude,
                    h.ElectricityPrice,
                    h.WaterPrice,
                    h.ServiceFee,
                    distance,
                    freeRooms.Count,
                    freeRooms.Count > 0 ? freeRooms.Min(r => r.Rent) : null,
                    freeRooms.Count > 0 ? freeRooms.Max(r => r.Rent) : null);
            })
            .Where(x => x.DistanceKm <= allowedRadius)
            .OrderBy(x => x.DistanceKm)
            .ToList();
    }

    public async Task<HostelDetailDto?> GetMyHostelAsync(long landlordId, CancellationToken ct = default)
    {
        return await db.Hostels
            .AsNoTracking()
            .Where(x => !x.IsDeleted && x.LandlordId == landlordId)
            .Select(h => new HostelDetailDto(
                h.Id, h.LandlordId, h.Name, h.Address, h.Phone,
                h.Latitude, h.Longitude, h.ElectricityPrice, h.WaterPrice, h.ServiceFee))
            .FirstOrDefaultAsync(ct);
    }

    public async Task<HostelDetailDto?> UpdateMyHostelAsync(
        long landlordId,
        UpdateHostelRequest req,
        CancellationToken ct = default)
    {
        var hostel = await db.Hostels
            .FirstOrDefaultAsync(x => !x.IsDeleted && x.LandlordId == landlordId, ct);

        if (hostel is null)
            return null;

        ValidateHostelRequest(req);
        ApplyHostelUpdates(hostel, req);
        await db.SaveChangesAsync(ct);

        return ToHostelDetailDto(hostel);
    }

    public async Task<(HostelDetailDto? Data, string? Error, int StatusCode)> UpdateHostelByIdAsync(
        long landlordId,
        long hostelId,
        UpdateHostelRequest req,
        CancellationToken ct = default)
    {
        var hostel = await db.Hostels
            .FirstOrDefaultAsync(x => x.Id == hostelId && !x.IsDeleted, ct);

        if (hostel is null)
            return (null, "Không tìm thấy khu trọ.", 404);

        if (hostel.LandlordId != landlordId)
            return (null, "Bạn không có quyền chỉnh sửa khu trọ của chủ trọ khác.", 403);

        try
        {
            ValidateHostelRequest(req);
        }
        catch (InvalidOperationException ex)
        {
            return (null, ex.Message, 400);
        }

        ApplyHostelUpdates(hostel, req);
        await db.SaveChangesAsync(ct);

        return (ToHostelDetailDto(hostel), null, 200);
    }

    public async Task<(bool Ok, string? Error, int StatusCode)> DeleteHostelByIdAsync(
        long landlordId,
        long hostelId,
        CancellationToken ct = default)
    {
        var hostel = await db.Hostels
            .FirstOrDefaultAsync(x => x.Id == hostelId && !x.IsDeleted, ct);

        if (hostel is null)
            return (false, "Không tìm thấy khu trọ.", 404);

        if (hostel.LandlordId != landlordId)
            return (false, "Bạn không có quyền xóa khu trọ của chủ trọ khác.", 403);

        var hasRooms = await db.Rooms.AnyAsync(r => r.HostelId == hostelId && !r.IsDeleted, ct);
        if (hasRooms)
            return (false, "Không thể xóa khu trọ vẫn còn phòng.", 409);

        hostel.IsDeleted = true;
        hostel.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);

        return (true, null, 200);
    }

    private static void ValidateHostelRequest(UpdateHostelRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Name))
            throw new InvalidOperationException("Tên khu trọ không được để trống.");
        if (string.IsNullOrWhiteSpace(req.Address))
            throw new InvalidOperationException("Địa chỉ khu trọ không được để trống.");
        if (req.Latitude is < -90 or > 90 || req.Longitude is < -180 or > 180)
            throw new InvalidOperationException("Tọa độ GPS không hợp lệ.");
        if (req.ElectricityPrice < 0 || req.WaterPrice < 0 || req.ServiceFee < 0)
            throw new InvalidOperationException("Đơn giá điện, nước, dịch vụ không được âm.");
    }

    private static void ApplyHostelUpdates(Models.Entities.Hostel hostel, UpdateHostelRequest req)
    {
        hostel.Name = req.Name.Trim();
        hostel.Address = req.Address.Trim();
        hostel.Phone = req.Phone.Trim();
        hostel.Latitude = req.Latitude;
        hostel.Longitude = req.Longitude;
        hostel.ElectricityPrice = req.ElectricityPrice;
        hostel.WaterPrice = req.WaterPrice;
        hostel.ServiceFee = req.ServiceFee;
        hostel.UpdatedAt = DateTime.UtcNow;
    }

    private static HostelDetailDto ToHostelDetailDto(Models.Entities.Hostel hostel) =>
        new(
            hostel.Id, hostel.LandlordId, hostel.Name, hostel.Address, hostel.Phone,
            hostel.Latitude, hostel.Longitude, hostel.ElectricityPrice, hostel.WaterPrice, hostel.ServiceFee);
}