namespace RentalManagement.MobileApi.Models.DTOs;

public record LandmarkDto(long Id, string Name, double Latitude, double Longitude);

public record NearbyHostelDto(
    long Id,
    long LandlordId,
    string Name,
    string Address,
    string Phone,
    double Latitude,
    double Longitude,
    decimal ElectricityPrice,
    decimal WaterPrice,
    decimal ServiceFee,
    double DistanceKm,
    int AvailableRoomCount,
    decimal? MinRent,
    decimal? MaxRent);

public record HostelDetailDto(
    long Id,
    long LandlordId,
    string Name,
    string Address,
    string Phone,
    double Latitude,
    double Longitude,
    decimal ElectricityPrice,
    decimal WaterPrice,
    decimal ServiceFee);

public class UpdateHostelRequest
{
    public string Name { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public decimal ElectricityPrice { get; set; }
    public decimal WaterPrice { get; set; }
    public decimal ServiceFee { get; set; }
}