using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using RentalManagement.MobileApi.Common;
using RentalManagement.MobileApi.Data;
using RentalManagement.MobileApi.Models.DTOs;
using RentalManagement.MobileApi.Models.Entities;
using RentalManagement.MobileApi.Services;

namespace RentalManagement.MobileApi.Tests;

public class MeterServiceTests
{
    private static async Task<(AppDbContext Db, SqliteConnection Conn, long Landlord1Id, long Landlord2Id, long Contract1Id)> CreateSeededDbAsync()
    {
        var conn = new SqliteConnection("Data Source=:memory:");
        await conn.OpenAsync();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(conn)
            .Options;

        var db = new AppDbContext(options);
        await AppDbSeeder.SeedDevelopmentAsync(db);

        var landlords = await db.Users
            .Where(u => u.Role == UserRoles.Landlord)
            .OrderBy(u => u.Id)
            .ToListAsync();

        var contract1 = await db.TenancyContracts
            .FirstAsync(c => c.LandlordId == landlords[0].Id && c.Status == ContractStatuses.Active);

        // Giả lập chỉ số ban đầu của tháng liền trước (giống ContractService)
        db.MeterReadings.Add(new MeterReading
        {
            ContractId = contract1.Id,
            Year = 2026,
            Month = 11,
            OldElectricity = 100,
            NewElectricity = 100,
            OldWater = 20,
            NewWater = 20
        });
        await db.SaveChangesAsync();

        return (db, conn, landlords[0].Id, landlords[1].Id, contract1.Id);
    }

    [Fact]
    public async Task GetMonthlyBoard_And_UpsertReading_ValidatesOldValuesAndLandlordIsolation()
    {
        var (db, conn, landlord1Id, landlord2Id, contract1Id) = await CreateSeededDbAsync();
        await using var _ = conn;
        await using var __ = db;

        var service = new MeterService(db);

        // Lấy bảng tháng 12/2026 -> tự lấy số cũ từ tháng 11/2026
        var board = await service.GetMonthlyBoardAsync(landlord1Id, 2026, 12);
        Assert.Single(board);
        Assert.Equal(100, board[0].OldElectricity);
        Assert.Equal(20, board[0].OldWater);
        Assert.False(board[0].IsRecorded);

        // Chặn chủ trọ 2 ghi chỉ số cho hợp đồng của chủ trọ 1
        await Assert.ThrowsAsync<BillingForbiddenException>(() => service.UpsertReadingAsync(
            landlord2Id,
            new UpsertMeterReadingRequest { ContractId = contract1Id, Year = 2026, Month = 12, NewElectricity = 150, NewWater = 25 }));

        // Chặn chỉ số mới < chỉ số cũ
        await Assert.ThrowsAsync<ArgumentException>(() => service.UpsertReadingAsync(
            landlord1Id,
            new UpsertMeterReadingRequest { ContractId = contract1Id, Year = 2026, Month = 12, NewElectricity = 99, NewWater = 25 }));

        // Ghi hợp lệ: điện 50*3500=175.000, nước 5*15000=75.000, phòng 1.800.000, dịch vụ 50.000 => 2.100.000
        var saved = await service.UpsertReadingAsync(
            landlord1Id,
            new UpsertMeterReadingRequest { ContractId = contract1Id, Year = 2026, Month = 12, NewElectricity = 150, NewWater = 25 });

        Assert.Equal(50, saved.ElectricityUsage);
        Assert.Equal(5, saved.WaterUsage);
        Assert.Equal(2100000m, saved.EstimatedTotal);
        Assert.False(saved.InvoiceRecalculated);
    }

    [Fact]
    public async Task UpsertReading_RecalculatesUnpaidInvoice_AndBlocksPaidInvoice()
    {
        var (db, conn, landlord1Id, _, contract1Id) = await CreateSeededDbAsync();
        await using var _ = conn;
        await using var __ = db;

        var service = new MeterService(db);

        var initial = await service.UpsertReadingAsync(
            landlord1Id,
            new UpsertMeterReadingRequest { ContractId = contract1Id, Year = 2026, Month = 12, NewElectricity = 150, NewWater = 25 });

        var invoice = new Invoice
        {
            ContractId = contract1Id,
            MeterReadingId = initial.MeterReadingId,
            Code = "INV-202612-001",
            Year = 2026,
            Month = 12,
            Total = initial.EstimatedTotal,
            Status = InvoiceStatuses.Unpaid
        };
        db.Invoices.Add(invoice);
        await db.SaveChangesAsync();

        // Sửa chỉ số khi hóa đơn đang UNPAID -> tự tính lại Total (+10 kWh = +35.000đ => 2.135.000đ)
        var updated = await service.UpsertReadingAsync(
            landlord1Id,
            new UpsertMeterReadingRequest { ContractId = contract1Id, Year = 2026, Month = 12, NewElectricity = 160, NewWater = 25 });

        Assert.True(updated.InvoiceRecalculated);
        Assert.Equal(invoice.Id, updated.UpdatedInvoiceId);
        Assert.Equal(2135000m, updated.UpdatedInvoiceTotal);
        Assert.Equal(2135000m, (await db.Invoices.AsNoTracking().SingleAsync(i => i.Id == invoice.Id)).Total);

        // Đổi hóa đơn sang PAID -> chặn không cho sửa chỉ số nữa
        invoice.Status = InvoiceStatuses.Paid;
        invoice.PaidAt = DateTime.UtcNow;
        await db.SaveChangesAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.UpsertReadingAsync(
            landlord1Id,
            new UpsertMeterReadingRequest { ContractId = contract1Id, Year = 2026, Month = 12, NewElectricity = 170, NewWater = 25 }));
    }
}