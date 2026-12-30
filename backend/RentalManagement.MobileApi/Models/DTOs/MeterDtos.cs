namespace RentalManagement.MobileApi.Models.DTOs;

public class UpsertMeterReadingRequest
{
    public long ContractId { get; set; }
    public int Year { get; set; }
    public int Month { get; set; }
    public int NewElectricity { get; set; }
    public int NewWater { get; set; }
}

public record MonthlyMeterItemDto(
    long ContractId,
    long RoomId,
    string RoomCode,
    int Floor,
    string TenantName,
    string TenantPhone,
    long? MeterReadingId,
    bool IsRecorded,
    int OldElectricity,
    int? NewElectricity,
    int OldWater,
    int? NewWater,
    decimal RoomRent,
    decimal ElectricityPrice,
    decimal WaterPrice,
    decimal ServiceFee,
    long? InvoiceId,
    string? InvoiceCode,
    string? InvoiceStatus,
    decimal? InvoiceTotal,
    bool CanEdit,
    string? EditLockReason = null);
public record UpsertMeterReadingResult(
    long MeterReadingId,
    long ContractId,
    int Year,
    int Month,
    int OldElectricity,
    int NewElectricity,
    int OldWater,
    int NewWater,
    int ElectricityUsage,
    int WaterUsage,
    decimal EstimatedTotal,
    bool InvoiceRecalculated,
    long? UpdatedInvoiceId,
    decimal? UpdatedInvoiceTotal);