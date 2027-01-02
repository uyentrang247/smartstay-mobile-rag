using Microsoft.EntityFrameworkCore;
using RentalManagement.MobileApi.Common;
using RentalManagement.MobileApi.Data;
using RentalManagement.MobileApi.Models.DTOs;
using RentalManagement.MobileApi.Models.Entities;

namespace RentalManagement.MobileApi.Services;

/// <summary>Đã đăng nhập nhưng không có quyền thao tác dữ liệu điện nước/hóa đơn này (trả 403).</summary>
public class BillingForbiddenException(string message) : Exception(message);

public class MeterService(AppDbContext db)
{
    public static decimal CalculateTotal(
        decimal roomRent,
        int oldElectricity,
        int newElectricity,
        int oldWater,
        int newWater,
        decimal electricityPrice,
        decimal waterPrice,
        decimal serviceFee)
    {
        var electricityUsage = Math.Max(0, newElectricity - oldElectricity);
        var waterUsage = Math.Max(0, newWater - oldWater);
        return roomRent + electricityUsage * electricityPrice + waterUsage * waterPrice + serviceFee;
    }

    public async Task<List<MonthlyMeterItemDto>> GetMonthlyBoardAsync(
        long landlordId,
        int year,
        int month,
        CancellationToken ct = default)
    {
        ValidatePeriod(year, month);

        var hostel = await db.Hostels.AsNoTracking()
            .FirstOrDefaultAsync(h => h.LandlordId == landlordId && !h.IsDeleted, ct);
        if (hostel is null)
            return [];

        var activeRows = await (
            from contract in db.TenancyContracts.AsNoTracking()
            join room in db.Rooms.AsNoTracking() on contract.RoomId equals room.Id
            join tenant in db.Users.AsNoTracking() on contract.TenantId equals tenant.Id
            where contract.LandlordId == landlordId
                  && contract.Status == ContractStatuses.Active
                  && !contract.IsDeleted
                  && !room.IsDeleted
            orderby room.Floor, room.Code
            select new
            {
                contract.Id,
                contract.RoomId,
                room.Code,
                room.Floor,
                TenantName = tenant.FullName,
                TenantPhone = tenant.Phone,
                contract.Rent
            }
        ).ToListAsync(ct);

        if (activeRows.Count == 0)
            return [];

        var contractIds = activeRows.Select(x => x.Id).ToList();

        var readings = await db.MeterReadings.AsNoTracking()
            .Where(m => contractIds.Contains(m.ContractId) && !m.IsDeleted)
            .ToListAsync(ct);

        var invoices = await db.Invoices.AsNoTracking()
            .Where(i => contractIds.Contains(i.ContractId) && i.Year == year && i.Month == month && !i.IsDeleted)
            .ToDictionaryAsync(i => i.ContractId, ct);

        var readingsByContract = readings
            .GroupBy(m => m.ContractId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var result = new List<MonthlyMeterItemDto>(activeRows.Count);
        foreach (var row in activeRows)
        {
            readingsByContract.TryGetValue(row.Id, out var contractReadings);
            contractReadings ??= [];

            var current = contractReadings.FirstOrDefault(m => m.Year == year && m.Month == month);
            var previous = contractReadings
                .Where(m => m.Year < year || (m.Year == year && m.Month < month))
                .OrderByDescending(m => m.Year)
                .ThenByDescending(m => m.Month)
                .FirstOrDefault();

            var oldElec = current?.OldElectricity ?? previous?.NewElectricity ?? 0;
            var oldWater = current?.OldWater ?? previous?.NewWater ?? 0;

            var hasLaterReading = contractReadings.Any(m =>
                m.Month > 0 && (m.Year > year || (m.Year == year && m.Month > month)));

            invoices.TryGetValue(row.Id, out var invoice);
            var isPaid = invoice is not null && invoice.Status == InvoiceStatuses.Paid;
            var canEdit = !isPaid && !hasLaterReading;
            var editLockReason = isPaid
                ? "Hóa đơn kỳ này đã thanh toán, không thể sửa chỉ số điện nước."
                : hasLaterReading
                    ? "Đã ghi chỉ số cho kỳ sau, không thể sửa lại kỳ này để tránh lệch số liệu dây chuyền."
                    : null;

            var hasSnapshot = invoice is not null &&
                              (invoice.RoomRent > 0 || invoice.ElectricityPrice > 0 || invoice.WaterPrice > 0);
            var effectiveRent = hasSnapshot ? invoice!.RoomRent : row.Rent;
            var effectiveElecPrice = hasSnapshot ? invoice!.ElectricityPrice : hostel.ElectricityPrice;
            var effectiveWaterPrice = hasSnapshot ? invoice!.WaterPrice : hostel.WaterPrice;
            var effectiveServiceFee = hasSnapshot ? invoice!.ServiceFee : hostel.ServiceFee;

            result.Add(new MonthlyMeterItemDto(
                row.Id,
                row.RoomId,
                row.Code,
                row.Floor,
                row.TenantName,
                row.TenantPhone,
                current?.Id,
                current is not null,
                oldElec,
                current?.NewElectricity,
                oldWater,
                current?.NewWater,
                effectiveRent,
                effectiveElecPrice,
                effectiveWaterPrice,
                effectiveServiceFee,
                invoice?.Id,
                invoice?.Code,
                invoice?.Status,
                invoice?.Total,
                canEdit,
                editLockReason));
        }

        return result;
    }

    public async Task<UpsertMeterReadingResult> UpsertReadingAsync(
        long landlordId,
        UpsertMeterReadingRequest request,
        CancellationToken ct = default)
    {
        ValidatePeriod(request.Year, request.Month);
        if (request.NewElectricity < 0 || request.NewWater < 0)
            throw new ArgumentException("Chỉ số điện và nước không được âm.");

        var contract = await db.TenancyContracts
            .FirstOrDefaultAsync(c => c.Id == request.ContractId && !c.IsDeleted, ct)
            ?? throw new KeyNotFoundException("Không tìm thấy hợp đồng.");

        if (contract.LandlordId != landlordId)
            throw new BillingForbiddenException("Hợp đồng này thuộc về chủ trọ khác.");

        if (contract.Status != ContractStatuses.Active)
            throw new InvalidOperationException("Chỉ được ghi chỉ số cho hợp đồng đang hiệu lực.");

        var hostel = await db.Hostels.AsNoTracking()
            .FirstOrDefaultAsync(h => h.LandlordId == landlordId && !h.IsDeleted, ct)
            ?? throw new KeyNotFoundException("Không tìm thấy khu trọ.");

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var existingInvoice = await db.Invoices
            .FirstOrDefaultAsync(
                i => i.ContractId == contract.Id && i.Year == request.Year && i.Month == request.Month && !i.IsDeleted,
                ct);

        if (existingInvoice is not null && existingInvoice.Status == InvoiceStatuses.Paid)
            throw new InvalidOperationException("Hóa đơn kỳ này đã thanh toán, không thể sửa chỉ số điện nước.");

        var hasLaterReading = await db.MeterReadings.AsNoTracking()
            .AnyAsync(
                m => m.ContractId == contract.Id && !m.IsDeleted && m.Month > 0 &&
                     (m.Year > request.Year || (m.Year == request.Year && m.Month > request.Month)),
                ct);

        if (hasLaterReading)
            throw new InvalidOperationException(
                "Đã ghi chỉ số cho kỳ sau, không thể sửa lại chỉ số kỳ này để tránh lệch số liệu dây chuyền.");

        var existingReading = await db.MeterReadings
            .FirstOrDefaultAsync(
                m => m.ContractId == contract.Id && m.Year == request.Year && m.Month == request.Month && !m.IsDeleted,
                ct);

        int oldElec;
        int oldWater;
        if (existingReading is not null)
        {
            oldElec = existingReading.OldElectricity;
            oldWater = existingReading.OldWater;
        }
        else
        {
            var previous = await db.MeterReadings.AsNoTracking()
                .Where(m => m.ContractId == contract.Id && !m.IsDeleted &&
                            (m.Year < request.Year || (m.Year == request.Year && m.Month < request.Month)))
                .OrderByDescending(m => m.Year)
                .ThenByDescending(m => m.Month)
                .FirstOrDefaultAsync(ct);

            oldElec = previous?.NewElectricity ?? 0;
            oldWater = previous?.NewWater ?? 0;
        }

        if (request.NewElectricity < oldElec)
            throw new ArgumentException($"Chỉ số điện mới ({request.NewElectricity}) không được nhỏ hơn chỉ số cũ ({oldElec}).");
        if (request.NewWater < oldWater)
            throw new ArgumentException($"Chỉ số nước mới ({request.NewWater}) không được nhỏ hơn chỉ số cũ ({oldWater}).");

        if (existingReading is null)
        {
            existingReading = new MeterReading
            {
                ContractId = contract.Id,
                Year = request.Year,
                Month = request.Month,
                OldElectricity = oldElec,
                NewElectricity = request.NewElectricity,
                OldWater = oldWater,
                NewWater = request.NewWater
            };
            db.MeterReadings.Add(existingReading);
        }
        else
        {
            existingReading.NewElectricity = request.NewElectricity;
            existingReading.NewWater = request.NewWater;
            existingReading.UpdatedAt = DateTime.UtcNow;
        }

        await db.SaveChangesAsync(ct);

        var hasSnapshot = existingInvoice is not null &&
                          (existingInvoice.RoomRent > 0 || existingInvoice.ElectricityPrice > 0 || existingInvoice.WaterPrice > 0);
        var effectiveRent = hasSnapshot ? existingInvoice!.RoomRent : contract.Rent;
        var effectiveElecPrice = hasSnapshot ? existingInvoice!.ElectricityPrice : hostel.ElectricityPrice;
        var effectiveWaterPrice = hasSnapshot ? existingInvoice!.WaterPrice : hostel.WaterPrice;
        var effectiveServiceFee = hasSnapshot ? existingInvoice!.ServiceFee : hostel.ServiceFee;

        var estimatedTotal = CalculateTotal(
            effectiveRent,
            oldElec,
            request.NewElectricity,
            oldWater,
            request.NewWater,
            effectiveElecPrice,
            effectiveWaterPrice,
            effectiveServiceFee);

        var invoiceRecalculated = false;
        long? updatedInvoiceId = null;
        decimal? updatedInvoiceTotal = null;

        if (existingInvoice is not null && existingInvoice.Status == InvoiceStatuses.Unpaid)
        {
            existingInvoice.RoomRent = effectiveRent;
            existingInvoice.ElectricityPrice = effectiveElecPrice;
            existingInvoice.WaterPrice = effectiveWaterPrice;
            existingInvoice.ServiceFee = effectiveServiceFee;
            existingInvoice.Total = estimatedTotal;
            existingInvoice.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);

            invoiceRecalculated = true;
            updatedInvoiceId = existingInvoice.Id;
            updatedInvoiceTotal = existingInvoice.Total;
        }

        await transaction.CommitAsync(ct);

        return new UpsertMeterReadingResult(
            existingReading.Id,
            contract.Id,
            request.Year,
            request.Month,
            oldElec,
            request.NewElectricity,
            oldWater,
            request.NewWater,
            request.NewElectricity - oldElec,
            request.NewWater - oldWater,
            estimatedTotal,
            invoiceRecalculated,
            updatedInvoiceId,
            updatedInvoiceTotal);
    }

    private static void ValidatePeriod(int year, int month)
    {
        if (year is < 2020 or > 2100)
            throw new ArgumentException("Năm không hợp lệ.");
        if (month is < 1 or > 12)
            throw new ArgumentException("Tháng phải từ 1 đến 12.");
    }
}