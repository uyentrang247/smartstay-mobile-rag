using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using RentalManagement.MobileApi.Common;
using RentalManagement.MobileApi.Data;
using RentalManagement.MobileApi.Models.DTOs;
using RentalManagement.MobileApi.Services;
using Xunit;

namespace RentalManagement.MobileApi.Tests;

public class BillingRegressionTests : IDisposable
{
    private readonly string _dbPath;
    private readonly string _connStr;
    private readonly AppDbContext _db;
    private readonly VietQrService _vietQr;
    private readonly NotificationService _notifications;
    private readonly MeterService _meterService;
    private readonly InvoiceService _invoiceService;

    public BillingRegressionTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"smartstay_billing_test_{Guid.NewGuid():N}.db");
        _connStr = $"Data Source={_dbPath};Pooling=False";

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connStr)
            .Options;

        _db = new AppDbContext(options);
        AppDbSeeder.SeedDevelopmentAsync(_db).GetAwaiter().GetResult();

        _vietQr = new VietQrService(_connStr);
        _notifications = new NotificationService(_db);
        _meterService = new MeterService(_db);
        _invoiceService = new InvoiceService(
            _db,
            _vietQr,
            _notifications,
            NullLogger<InvoiceService>.Instance);
    }

    private async Task<(long LandlordId, long ContractId, UserContext LandlordCtx)> GetFirstActiveContractAsync()
    {
        var contract = await _db.TenancyContracts
            .AsNoTracking()
            .FirstAsync(c => c.Status == ContractStatuses.Active && !c.IsDeleted);

        var ctx = new UserContext
        {
            UserId = contract.LandlordId,
            Role = UserRoles.Landlord,
            LandlordId = contract.LandlordId,
            IsAuthenticated = true
        };
        return (contract.LandlordId, contract.Id, ctx);
    }

    [Fact]
    public async Task InvoiceSnapshot_DoesNotChangeOldInvoice_WhenHostelPricesIncrease()
    {
        var (landlordId, contractId, landlordCtx) = await GetFirstActiveContractAsync();

        // Giá seed mặc định: Rent=1,800,000 | Elec=3,500 | Water=15,000 | Service=50,000
        await _meterService.UpsertReadingAsync(landlordId, new UpsertMeterReadingRequest
        {
            ContractId = contractId,
            Year = 2026,
            Month = 3,
            NewElectricity = 100,
            NewWater = 10
        });

        var created = await _invoiceService.GenerateSingleAsync(landlordId, new GenerateInvoiceRequest
        {
            ContractId = contractId,
            Year = 2026,
            Month = 3
        });

        // 1,800,000 + 100*3,500 + 10*15,000 + 50,000 = 2,350,000
        Assert.Equal(2_350_000m, created.Total);

        // Sang tháng 4, chủ trọ tăng giá điện nước và phí dịch vụ khu trọ
        var hostel = await _db.Hostels.FirstAsync(h => h.LandlordId == landlordId);
        hostel.ElectricityPrice = 5_000m;
        hostel.WaterPrice = 25_000m;
        hostel.ServiceFee = 100_000m;
        await _db.SaveChangesAsync();

        // Mở lại hóa đơn tháng 3: đơn giá & tổng thành phần vẫn phải giữ nguyên snapshot cũ
        var detail = await _invoiceService.GetDetailAsync(landlordCtx, created.Id);
        Assert.Equal(3_500m, detail.ElectricityPrice);
        Assert.Equal(350_000m, detail.ElectricityAmount);
        Assert.Equal(15_000m, detail.WaterPrice);
        Assert.Equal(150_000m, detail.WaterAmount);
        Assert.Equal(50_000m, detail.ServiceFee);
        Assert.Equal(detail.Total, detail.RoomRent + detail.ElectricityAmount + detail.WaterAmount + detail.ServiceFee);
    }

    [Fact]
    public async Task MeterReading_BlocksEditingPreviousMonth_WhenNextMonthAlreadyRecorded()
    {
        var (landlordId, contractId, _) = await GetFirstActiveContractAsync();

        await _meterService.UpsertReadingAsync(landlordId, new UpsertMeterReadingRequest
        {
            ContractId = contractId,
            Year = 2026,
            Month = 3,
            NewElectricity = 100,
            NewWater = 10
        });

        await _meterService.UpsertReadingAsync(landlordId, new UpsertMeterReadingRequest
        {
            ContractId = contractId,
            Year = 2026,
            Month = 4,
            NewElectricity = 150,
            NewWater = 20
        });

        var marchBoard = await _meterService.GetMonthlyBoardAsync(landlordId, 2026, 3);
        var marchItem = Assert.Single(marchBoard, x => x.ContractId == contractId);
        Assert.False(marchItem.CanEdit);
        Assert.NotNull(marchItem.EditLockReason);
        Assert.Contains("kỳ sau", marchItem.EditLockReason, StringComparison.OrdinalIgnoreCase);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _meterService.UpsertReadingAsync(landlordId, new UpsertMeterReadingRequest
            {
                ContractId = contractId,
                Year = 2026,
                Month = 3,
                NewElectricity = 120,
                NewWater = 12
            }));

        Assert.Contains("kỳ sau", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task MeterReading_RecalculatesUnpaidWithSnapshot_AndBlocksAfterPaid()
    {
        var (landlordId, contractId, _) = await GetFirstActiveContractAsync();

        await _meterService.UpsertReadingAsync(landlordId, new UpsertMeterReadingRequest
        {
            ContractId = contractId,
            Year = 2026,
            Month = 3,
            NewElectricity = 100,
            NewWater = 10
        });

        var invoice = await _invoiceService.GenerateSingleAsync(landlordId, new GenerateInvoiceRequest
        {
            ContractId = contractId,
            Year = 2026,
            Month = 3
        });

        // Đổi giá khu trọ lên 5,000đ rồi sửa chỉ số tháng 3 từ 100 -> 120 kWh
        var hostel = await _db.Hostels.FirstAsync(h => h.LandlordId == landlordId);
        hostel.ElectricityPrice = 5_000m;
        await _db.SaveChangesAsync();

        var updated = await _meterService.UpsertReadingAsync(landlordId, new UpsertMeterReadingRequest
        {
            ContractId = contractId,
            Year = 2026,
            Month = 3,
            NewElectricity = 120,
            NewWater = 10
        });

        // Phải tính lại theo giá snapshot 3,500đ: 1,800,000 + 120*3,500 + 10*15,000 + 50,000 = 2,420,000
        Assert.True(updated.InvoiceRecalculated);
        Assert.Equal(invoice.Id, updated.UpdatedInvoiceId);
        Assert.Equal(2_420_000m, updated.UpdatedInvoiceTotal);

        // Xác nhận Đã thu -> bấm lần 2 phải bị chặn
        var paid = await _invoiceService.MarkPaidAsync(landlordId, invoice.Id);
        Assert.Equal(InvoiceStatuses.Paid, paid.Status);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _invoiceService.MarkPaidAsync(landlordId, invoice.Id));

        // Đã thu thì không được sửa chỉ số nữa
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _meterService.UpsertReadingAsync(landlordId, new UpsertMeterReadingRequest
            {
                ContractId = contractId,
                Year = 2026,
                Month = 3,
                NewElectricity = 130,
                NewWater = 10
            }));
    }

    [Fact]
    public void VietQr_GeneratesValidNapas247Payload_WithValidCrc16()
    {
        var saved = _vietQr.SaveBankAccount(1, new UpdateBankAccountRequest
        {
            BankCode = "MB",
            AccountNumber = "0123456789",
            AccountName = "Nguyễn Văn An"
        });

        var qr = _vietQr.BuildVietQr(saved, 2_350_000m, "INV-202603-001");

        Assert.True(qr.IsConfigured);
        Assert.Equal("NGUYEN VAN AN", qr.AccountName);
        Assert.Contains("A000000727", qr.QrPayload);
        Assert.Contains("970422", qr.QrPayload);
        Assert.Contains("0123456789", qr.QrPayload);
        Assert.Contains("5303704", qr.QrPayload);
        Assert.Contains("54072350000", qr.QrPayload);
        Assert.Contains("INV-202603-001", qr.QrPayload);

        var bodyWithoutCrc = qr.QrPayload[..^4];
        var actualCrc = qr.QrPayload[^4..];
        Assert.Equal(VietQrService.ComputeCrc16CcittFalse(bodyWithoutCrc), actualCrc);
    }

    public void Dispose()
    {
        _db.Dispose();
        SqliteConnection.ClearAllPools();
        foreach (var suffix in new[] { "", "-wal", "-shm" })
        {
            var p = _dbPath + suffix;
            if (File.Exists(p))
                File.Delete(p);
        }
    }
}