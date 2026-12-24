namespace RentalManagement.MobileApi.Models.DTOs;

public record BankOptionDto(string Code, string Bin, string Name);

public record LandlordBankAccountDto(
    long LandlordId,
    string BankCode,
    string BankBin,
    string BankName,
    string AccountNumber,
    string AccountName,
    DateTime UpdatedAt);

public class UpdateBankAccountRequest
{
    public string BankCode { get; set; } = string.Empty;
    public string AccountNumber { get; set; } = string.Empty;
    public string AccountName { get; set; } = string.Empty;
}

public class GenerateInvoiceRequest
{
    public long ContractId { get; set; }
    public int Year { get; set; }
    public int Month { get; set; }
}

public class GenerateBatchInvoicesRequest
{
    public int Year { get; set; }
    public int Month { get; set; }
}

public record VietQrDto(
    bool IsConfigured,
    string BankCode,
    string BankName,
    string BankBin,
    string AccountNumber,
    string AccountName,
    decimal Amount,
    string TransferContent,
    string QrPayload);

public record InvoiceSummaryDto(
    long Id,
    long ContractId,
    string Code,
    string RoomCode,
    string TenantName,
    int Year,
    int Month,
    decimal Total,
    string Status,
    DateTime? PaidAt,
    DateTime CreatedAt);

public record InvoiceDetailDto(
    long Id,
    long ContractId,
    long MeterReadingId,
    string Code,
    string HostelName,
    string RoomCode,
    int Floor,
    string TenantName,
    string TenantPhone,
    int Year,
    int Month,
    int OldElectricity,
    int NewElectricity,
    int ElectricityUsage,
    decimal ElectricityPrice,
    decimal ElectricityAmount,
    int OldWater,
    int NewWater,
    int WaterUsage,
    decimal WaterPrice,
    decimal WaterAmount,
    decimal RoomRent,
    decimal ServiceFee,
    decimal Total,
    string Status,
    DateTime? PaidAt,
    DateTime CreatedAt,
    VietQrDto VietQr);

public record BatchGenerateResultDto(
    int CreatedCount,
    int SkippedAlreadyInvoiced,
    int SkippedMissingMeter,
    List<InvoiceSummaryDto> CreatedInvoices);