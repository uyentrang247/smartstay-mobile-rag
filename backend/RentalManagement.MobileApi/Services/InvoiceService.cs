using Microsoft.EntityFrameworkCore;
using RentalManagement.MobileApi.Common;
using RentalManagement.MobileApi.Data;
using RentalManagement.MobileApi.Models.DTOs;
using RentalManagement.MobileApi.Models.Entities;

namespace RentalManagement.MobileApi.Services;

public class InvoiceService(
    AppDbContext db,
    VietQrService vietQrService,
    NotificationService notificationService,
    ILogger<InvoiceService> logger)
{
    public async Task<InvoiceDetailDto> GenerateSingleAsync(
        long landlordId,
        GenerateInvoiceRequest request,
        CancellationToken ct = default)
    {
        ValidatePeriod(request.Year, request.Month);

        var contract = await db.TenancyContracts.AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == request.ContractId && !c.IsDeleted, ct)
            ?? throw new KeyNotFoundException("Không tìm thấy hợp đồng.");

        if (contract.LandlordId != landlordId)
            throw new BillingForbiddenException("Hợp đồng này thuộc về chủ trọ khác.");
        if (contract.Status != ContractStatuses.Active)
            throw new InvalidOperationException("Chỉ xuất được hóa đơn cho hợp đồng đang hiệu lực.");

        var reading = await db.MeterReadings.AsNoTracking()
            .FirstOrDefaultAsync(
                m => m.ContractId == contract.Id && m.Year == request.Year && m.Month == request.Month && !m.IsDeleted,
                ct)
            ?? throw new ArgumentException("Vui lòng ghi chỉ số điện nước cho phòng này trước khi xuất hóa đơn.");

        var hostel = await db.Hostels.AsNoTracking()
            .FirstOrDefaultAsync(h => h.LandlordId == landlordId && !h.IsDeleted, ct)
            ?? throw new KeyNotFoundException("Không tìm thấy khu trọ.");

        var room = await db.Rooms.AsNoTracking()
            .FirstAsync(r => r.Id == contract.RoomId, ct);

        Invoice invoice;
        await using (var transaction = await db.Database.BeginTransactionAsync(ct))
        {
            var exists = await db.Invoices.AnyAsync(
                i => i.ContractId == contract.Id && i.Year == request.Year && i.Month == request.Month && !i.IsDeleted,
                ct);
            if (exists)
                throw new InvalidOperationException("Phòng này đã có hóa đơn kỳ này.");

            var total = MeterService.CalculateTotal(
                contract.Rent,
                reading.OldElectricity,
                reading.NewElectricity,
                reading.OldWater,
                reading.NewWater,
                hostel.ElectricityPrice,
                hostel.WaterPrice,
                hostel.ServiceFee);

            var nextSeq = await GetNextSequenceAsync(request.Year, request.Month, ct);
            invoice = new Invoice
            {
                ContractId = contract.Id,
                MeterReadingId = reading.Id,
                Code = FormatInvoiceCode(request.Year, request.Month, nextSeq),
                Year = request.Year,
                Month = request.Month,
                RoomRent = contract.Rent,
                ElectricityPrice = hostel.ElectricityPrice,
                WaterPrice = hostel.WaterPrice,
                ServiceFee = hostel.ServiceFee,
                Total = total,
                Status = InvoiceStatuses.Unpaid
            };
            db.Invoices.Add(invoice);
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }

        await TryNotifyAsync(
            contract.TenantId,
            $"Hóa đơn tháng {request.Month:D2}/{request.Year}",
            $"Phòng {room.Code} có hóa đơn mới {invoice.Code}, tổng tiền {invoice.Total:N0} đ.",
            invoice.Id,
            ct);

        return await BuildDetailAsync(invoice, ct);
    }

    public async Task<BatchGenerateResultDto> GenerateBatchAsync(
        long landlordId,
        GenerateBatchInvoicesRequest request,
        CancellationToken ct = default)
    {
        ValidatePeriod(request.Year, request.Month);

        var hostel = await db.Hostels.AsNoTracking()
            .FirstOrDefaultAsync(h => h.LandlordId == landlordId && !h.IsDeleted, ct)
            ?? throw new KeyNotFoundException("Không tìm thấy khu trọ.");

        var activeContracts = await (
            from c in db.TenancyContracts.AsNoTracking()
            join r in db.Rooms.AsNoTracking() on c.RoomId equals r.Id
            join t in db.Users.AsNoTracking() on c.TenantId equals t.Id
            where c.LandlordId == landlordId && c.Status == ContractStatuses.Active && !c.IsDeleted && !r.IsDeleted
            orderby r.Floor, r.Code
            select new { Contract = c, RoomCode = r.Code, TenantName = t.FullName }
        ).ToListAsync(ct);

        if (activeContracts.Count == 0)
            return new BatchGenerateResultDto(0, 0, 0, []);

        var contractIds = activeContracts.Select(x => x.Contract.Id).ToList();
        var readingsByContract = await db.MeterReadings.AsNoTracking()
            .Where(m => contractIds.Contains(m.ContractId) && m.Year == request.Year && m.Month == request.Month && !m.IsDeleted)
            .ToDictionaryAsync(m => m.ContractId, ct);

        var existingContractIds = (await db.Invoices.AsNoTracking()
            .Where(i => contractIds.Contains(i.ContractId) && i.Year == request.Year && i.Month == request.Month && !i.IsDeleted)
            .Select(i => i.ContractId)
            .ToListAsync(ct)).ToHashSet();

        var createdEntries = new List<(Invoice Invoice, long TenantId, string RoomCode, string TenantName)>();
        var skippedAlreadyInvoiced = 0;
        var skippedMissingMeter = 0;

        await using (var transaction = await db.Database.BeginTransactionAsync(ct))
        {
            var nextSeq = await GetNextSequenceAsync(request.Year, request.Month, ct);

            foreach (var item in activeContracts)
            {
                if (existingContractIds.Contains(item.Contract.Id))
                {
                    skippedAlreadyInvoiced++;
                    continue;
                }

                if (!readingsByContract.TryGetValue(item.Contract.Id, out var reading))
                {
                    skippedMissingMeter++;
                    continue;
                }

                var total = MeterService.CalculateTotal(
                    item.Contract.Rent,
                    reading.OldElectricity,
                    reading.NewElectricity,
                    reading.OldWater,
                    reading.NewWater,
                    hostel.ElectricityPrice,
                    hostel.WaterPrice,
                    hostel.ServiceFee);

                var invoice = new Invoice
                {
                    ContractId = item.Contract.Id,
                    MeterReadingId = reading.Id,
                    Code = FormatInvoiceCode(request.Year, request.Month, nextSeq++),
                    Year = request.Year,
                    Month = request.Month,
                    RoomRent = item.Contract.Rent,
                    ElectricityPrice = hostel.ElectricityPrice,
                    WaterPrice = hostel.WaterPrice,
                    ServiceFee = hostel.ServiceFee,
                    Total = total,
                    Status = InvoiceStatuses.Unpaid
                };
                db.Invoices.Add(invoice);
                createdEntries.Add((invoice, item.Contract.TenantId, item.RoomCode, item.TenantName));
            }

            if (createdEntries.Count > 0)
                await db.SaveChangesAsync(ct);

            await transaction.CommitAsync(ct);
        }

        foreach (var entry in createdEntries)
        {
            await TryNotifyAsync(
                entry.TenantId,
                $"Hóa đơn tháng {request.Month:D2}/{request.Year}",
                $"Phòng {entry.RoomCode} có hóa đơn mới {entry.Invoice.Code}, tổng tiền {entry.Invoice.Total:N0} đ.",
                entry.Invoice.Id,
                ct);
        }

        var summaries = createdEntries
            .Select(e => new InvoiceSummaryDto(
                e.Invoice.Id,
                e.Invoice.ContractId,
                e.Invoice.Code,
                e.RoomCode,
                e.TenantName,
                e.Invoice.Year,
                e.Invoice.Month,
                e.Invoice.Total,
                e.Invoice.Status,
                e.Invoice.PaidAt,
                e.Invoice.CreatedAt))
            .ToList();

        return new BatchGenerateResultDto(summaries.Count, skippedAlreadyInvoiced, skippedMissingMeter, summaries);
    }

    public async Task<List<InvoiceSummaryDto>> ListAsync(
        UserContext user,
        int? year,
        int? month,
        string? status,
        CancellationToken ct = default)
    {
        string? normalizedStatus = null;
        if (!string.IsNullOrWhiteSpace(status))
        {
            normalizedStatus = status.Trim().ToUpperInvariant();
            if (normalizedStatus is not (InvoiceStatuses.Unpaid or InvoiceStatuses.Paid))
                throw new ArgumentException("Trạng thái hóa đơn không hợp lệ (UNPAID hoặc PAID).");
        }

        var query = from i in db.Invoices.AsNoTracking()
                    join c in db.TenancyContracts.AsNoTracking() on i.ContractId equals c.Id
                    join r in db.Rooms.AsNoTracking() on c.RoomId equals r.Id
                    join t in db.Users.AsNoTracking() on c.TenantId equals t.Id
                    where !i.IsDeleted && !c.IsDeleted
                    select new { Invoice = i, Contract = c, RoomCode = r.Code, TenantName = t.FullName };

        if (user.IsLandlord)
            query = query.Where(x => x.Contract.LandlordId == user.LandlordId);
        else
            query = query.Where(x => x.Contract.TenantId == user.UserId && x.Contract.Status == ContractStatuses.Active);

        if (year.HasValue)
            query = query.Where(x => x.Invoice.Year == year.Value);
        if (month.HasValue)
            query = query.Where(x => x.Invoice.Month == month.Value);
        if (normalizedStatus is not null)
            query = query.Where(x => x.Invoice.Status == normalizedStatus);

        return await query
            .OrderByDescending(x => x.Invoice.Year)
            .ThenByDescending(x => x.Invoice.Month)
            .ThenByDescending(x => x.Invoice.Id)
            .Select(x => new InvoiceSummaryDto(
                x.Invoice.Id,
                x.Invoice.ContractId,
                x.Invoice.Code,
                x.RoomCode,
                x.TenantName,
                x.Invoice.Year,
                x.Invoice.Month,
                x.Invoice.Total,
                x.Invoice.Status,
                x.Invoice.PaidAt,
                x.Invoice.CreatedAt))
            .ToListAsync(ct);
    }

    public async Task<InvoiceDetailDto> GetDetailAsync(UserContext user, long invoiceId, CancellationToken ct = default)
    {
        var invoice = await db.Invoices.AsNoTracking()
            .FirstOrDefaultAsync(i => i.Id == invoiceId && !i.IsDeleted, ct)
            ?? throw new KeyNotFoundException("Không tìm thấy hóa đơn.");

        var contract = await db.TenancyContracts.AsNoTracking()
            .FirstAsync(c => c.Id == invoice.ContractId, ct);

        if (user.IsLandlord)
        {
            if (contract.LandlordId != user.LandlordId)
                throw new BillingForbiddenException("Hóa đơn này thuộc về chủ trọ khác.");
        }
        else if (contract.TenantId != user.UserId || contract.Status != ContractStatuses.Active)
        {
            throw new BillingForbiddenException("Bạn không có quyền xem hóa đơn này.");
        }

        return await BuildDetailAsync(invoice, ct);
    }

    public async Task<InvoiceDetailDto> MarkPaidAsync(long landlordId, long invoiceId, CancellationToken ct = default)
    {
        var invoice = await db.Invoices.AsNoTracking()
            .FirstOrDefaultAsync(i => i.Id == invoiceId && !i.IsDeleted, ct)
            ?? throw new KeyNotFoundException("Không tìm thấy hóa đơn.");

        var contract = await db.TenancyContracts.AsNoTracking()
            .FirstAsync(c => c.Id == invoice.ContractId, ct);

        if (contract.LandlordId != landlordId)
            throw new BillingForbiddenException("Hóa đơn này thuộc về chủ trọ khác.");

        var now = DateTime.UtcNow;
        var updatedRows = await db.Invoices
            .Where(i => i.Id == invoiceId && i.Status == InvoiceStatuses.Unpaid && !i.IsDeleted)
            .ExecuteUpdateAsync(s => s
                .SetProperty(i => i.Status, InvoiceStatuses.Paid)
                .SetProperty(i => i.PaidAt, now)
                .SetProperty(i => i.UpdatedAt, now), ct);

        if (updatedRows == 0)
            throw new InvalidOperationException("Hóa đơn này đã được xác nhận thanh toán trước đó.");
        db.ChangeTracker.Clear();
        var room = await db.Rooms.AsNoTracking().FirstAsync(r => r.Id == contract.RoomId, ct);
        await TryNotifyAsync(
            contract.TenantId,
            "Xác nhận đã thanh toán",
            $"Hóa đơn {invoice.Code} (Phòng {room.Code}) đã được chủ trọ xác nhận đã thu.",
            invoice.Id,
            ct);

        var refreshed = await db.Invoices.AsNoTracking().FirstAsync(i => i.Id == invoiceId, ct);
        return await BuildDetailAsync(refreshed, ct);
    }

    private async Task<InvoiceDetailDto> BuildDetailAsync(Invoice invoice, CancellationToken ct)
    {
        var contract = await db.TenancyContracts.AsNoTracking().FirstAsync(c => c.Id == invoice.ContractId, ct);
        var room = await db.Rooms.AsNoTracking().FirstAsync(r => r.Id == contract.RoomId, ct);
        var hostel = await db.Hostels.AsNoTracking().FirstAsync(h => h.Id == room.HostelId, ct);
        var tenant = await db.Users.AsNoTracking().FirstAsync(u => u.Id == contract.TenantId, ct);
        var reading = await db.MeterReadings.AsNoTracking().FirstAsync(m => m.Id == invoice.MeterReadingId, ct);

        var hasSnapshot = invoice.RoomRent > 0 || invoice.ElectricityPrice > 0 || invoice.WaterPrice > 0;
        var roomRent = hasSnapshot ? invoice.RoomRent : contract.Rent;
        var elecPrice = hasSnapshot ? invoice.ElectricityPrice : hostel.ElectricityPrice;
        var waterPrice = hasSnapshot ? invoice.WaterPrice : hostel.WaterPrice;
        var serviceFee = hasSnapshot ? invoice.ServiceFee : hostel.ServiceFee;

        var elecUsage = Math.Max(0, reading.NewElectricity - reading.OldElectricity);
        var waterUsage = Math.Max(0, reading.NewWater - reading.OldWater);
        var elecAmount = elecUsage * elecPrice;
        var waterAmount = waterUsage * waterPrice;

        var bankAccount = vietQrService.GetBankAccount(contract.LandlordId);
        var vietQr = vietQrService.BuildVietQr(bankAccount, invoice.Total, invoice.Code);

        return new InvoiceDetailDto(
            invoice.Id,
            invoice.ContractId,
            invoice.MeterReadingId,
            invoice.Code,
            hostel.Name,
            room.Code,
            room.Floor,
            tenant.FullName,
            tenant.Phone,
            invoice.Year,
            invoice.Month,
            reading.OldElectricity,
            reading.NewElectricity,
            elecUsage,
            elecPrice,
            elecAmount,
            reading.OldWater,
            reading.NewWater,
            waterUsage,
            waterPrice,
            waterAmount,
            roomRent,
            serviceFee,
            invoice.Total,
            invoice.Status,
            invoice.PaidAt,
            invoice.CreatedAt,
            vietQr);
    }

    private async Task<int> GetNextSequenceAsync(int year, int month, CancellationToken ct)
    {
        var prefix = $"INV-{year:D4}{month:D2}-";
        var codes = await db.Invoices.AsNoTracking()
            .Where(i => i.Code.StartsWith(prefix))
            .Select(i => i.Code)
            .ToListAsync(ct);

        var maxSeq = 0;
        foreach (var code in codes)
        {
            var suffix = code[prefix.Length..];
            if (int.TryParse(suffix, out var seq) && seq > maxSeq)
                maxSeq = seq;
        }
        return maxSeq + 1;
    }

    private static string FormatInvoiceCode(int year, int month, int sequence) =>
        $"INV-{year:D4}{month:D2}-{sequence:D3}";

    private async Task TryNotifyAsync(long userId, string title, string message, long invoiceId, CancellationToken ct)
    {
        try
        {
            await notificationService.CreateAsync(userId, title, message, "INVOICE", invoiceId, ct);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không gửi được thông báo hóa đơn {InvoiceId} cho UserId={UserId}", invoiceId, userId);
        }
    }

    private static void ValidatePeriod(int year, int month)
    {
        if (year is < 2020 or > 2100)
            throw new ArgumentException("Năm không hợp lệ.");
        if (month is < 1 or > 12)
            throw new ArgumentException("Tháng phải từ 1 đến 12.");
    }
}