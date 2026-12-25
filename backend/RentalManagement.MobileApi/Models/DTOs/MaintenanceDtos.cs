namespace RentalManagement.MobileApi.Models.DTOs;

/// <summary>Gửi lên dạng multipart/form-data vì có kèm tối đa 3 ảnh.</summary>
public class CreateMaintenanceRequest
{
    public string? Category { get; set; }
    public string? Description { get; set; }
    public List<IFormFile>? Images { get; set; }
}

public record CompleteMaintenanceRequest(string? Note);

public record MaintenanceSummaryDto(
    long Id, string RoomCode, string TenantName, string Category, string Description,
    string Status, int ImageCount, DateTime CreatedAt);

public record MaintenanceDetailDto(
    long Id, string RoomCode, string TenantName, string TenantPhone, string Category, string Description,
    string Status, string? ResolutionNote, DateTime CreatedAt, DateTime? UpdatedAt, IReadOnlyList<long> ImageIds);
