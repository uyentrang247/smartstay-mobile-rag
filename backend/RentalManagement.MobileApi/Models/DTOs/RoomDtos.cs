namespace RentalManagement.MobileApi.Models.DTOs;

public record RoomImageDto(long Id, string Path, int SortOrder);

public record RoomSummaryDto(
    long Id,
    long HostelId,
    string HostelName,
    string Code,
    int Floor,
    decimal Area,
    decimal Rent,
    decimal Deposit,
    int Capacity,
    string Amenities,
    string Status,
    string? ThumbnailPath,
    List<RoomImageDto> Images);

public record RoomDetailDto(
    long Id,
    long HostelId,
    string HostelName,
    string HostelAddress,
    string HostelPhone,
    double Latitude,
    double Longitude,
    decimal ElectricityPrice,
    decimal WaterPrice,
    decimal ServiceFee,
    string Code,
    int Floor,
    decimal Area,
    decimal Rent,
    decimal Deposit,
    int Capacity,
    string Amenities,
    string Status,
    List<RoomImageDto> Images);

public class UpsertRoomRequest
{
    public string Code { get; set; } = string.Empty;
    public int Floor { get; set; } = 1;
    public decimal Area { get; set; }
    public decimal Rent { get; set; }
    public decimal Deposit { get; set; }
    public int Capacity { get; set; } = 2;
    public string Amenities { get; set; } = string.Empty;
}

public class UpdateRoomStatusRequest
{
    public string Status { get; set; } = string.Empty;
}