using Microsoft.EntityFrameworkCore;
using RentalManagement.MobileApi.Common;
using RentalManagement.MobileApi.Data;
using RentalManagement.MobileApi.Models.DTOs;
using RentalManagement.MobileApi.Models.Entities;

namespace RentalManagement.MobileApi.Services;

/// <summary>
/// Phiếu báo hỏng: PENDING (Mới gửi) → IN_PROGRESS (Đang xử lý) → COMPLETED (Hoàn tất),
/// hoặc PENDING → CANCELLED (khách hủy). Không có bước nào khác.
/// </summary>
public class MaintenanceService(
    AppDbContext db, MaintenanceImageStorage images, NotificationService notifications, ILogger<MaintenanceService> logger)
{
    public const int MaxImages = 3;
    private const int MaxTextLength = 1000;

    private static readonly string[] Categories = ["ELECTRIC", "WATER", "FURNITURE", "LOCK", "INTERNET", "OTHER"];
    private static readonly string[] Statuses =
        [MaintenanceStatuses.Pending, MaintenanceStatuses.InProgress, MaintenanceStatuses.Completed, MaintenanceStatuses.Cancelled];

    // ---------- Xem ----------

    public async Task<List<MaintenanceSummaryDto>> ListAsync(UserContext user, string? status, CancellationToken ct = default)
    {
        if (!string.IsNullOrEmpty(status) && !Statuses.Contains(status))
            throw new ArgumentException("Trạng thái phiếu không hợp lệ.");

        var rows = await (from ticket in Readable(user)
                          where string.IsNullOrEmpty(status) || ticket.Status == status
                          join contract in db.TenancyContracts on ticket.ContractId equals contract.Id
                          join room in db.Rooms on contract.RoomId equals room.Id
                          join tenant in db.Users on ticket.TenantId equals tenant.Id
                          orderby ticket.Id descending
                          select new
                          {
                              Ticket = ticket, RoomCode = room.Code, TenantName = tenant.FullName,
                              ImageCount = db.MaintenanceImages.Count(x => x.TicketId == ticket.Id && !x.IsDeleted)
                          }).AsNoTracking().ToListAsync(ct);

        return rows.Select(x => new MaintenanceSummaryDto(
            x.Ticket.Id, x.RoomCode, x.TenantName, x.Ticket.Category, x.Ticket.Description,
            x.Ticket.Status, x.ImageCount, Utc(x.Ticket.CreatedAt))).ToList();
    }

    public async Task<MaintenanceDetailDto> GetDetailAsync(UserContext user, long ticketId, CancellationToken ct = default)
    {
        var ticket = await FindReadableAsync(user, ticketId, ct);
        var roomCode = await RoomCodeAsync(ticket.ContractId, ct);
        var tenant = await db.Users.AsNoTracking().FirstAsync(x => x.Id == ticket.TenantId, ct);
        var imageIds = await db.MaintenanceImages.Where(x => x.TicketId == ticket.Id && !x.IsDeleted)
            .OrderBy(x => x.Id).Select(x => x.Id).ToListAsync(ct);
        return new MaintenanceDetailDto(
            ticket.Id, roomCode, tenant.FullName, tenant.Phone, ticket.Category, ticket.Description, ticket.Status,
            ticket.ResolutionNote, Utc(ticket.CreatedAt), ticket.UpdatedAt is { } updated ? Utc(updated) : null, imageIds);
    }

    public async Task<(Stream Content, string ContentType)> OpenImageAsync(UserContext user, long ticketId, long imageId, CancellationToken ct = default)
    {
        await FindReadableAsync(user, ticketId, ct);
        var path = await db.MaintenanceImages.Where(x => x.Id == imageId && x.TicketId == ticketId && !x.IsDeleted)
            .Select(x => x.Path).FirstOrDefaultAsync(ct)
            ?? throw new KeyNotFoundException("Không tìm thấy ảnh.");
        return images.OpenRead(path);
    }

    // ---------- Khách thuê ----------

    /// <summary>Phòng luôn lấy từ HĐ ACTIVE của người gửi, không nhận từ client.</summary>
    public async Task<long> CreateAsync(long tenantId, CreateMaintenanceRequest request, CancellationToken ct = default)
    {
        var category = request.Category?.Trim().ToUpperInvariant() ?? "";
        if (!Categories.Contains(category))
            throw new ArgumentException("Vui lòng chọn loại hỏng hóc.");
        var description = RequireText(request.Description, 5, "Mô tả");
        var files = request.Images ?? [];
        if (files.Count > MaxImages)
            throw new ArgumentException($"Mỗi phiếu chỉ được gửi tối đa {MaxImages} ảnh.");

        var savedFiles = new List<string>();
        MaintenanceTicket ticket;
        TenancyContract contract;
        try
        {
            foreach (var file in files)
                savedFiles.Add(await images.SaveAsync(file, ct));

            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            contract = await db.TenancyContracts.AsNoTracking()
                .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Status == ContractStatuses.Active && !x.IsDeleted, ct)
                ?? throw new ContractForbiddenException("Bạn không còn hợp đồng hiệu lực nên không gửi được báo hỏng.");

            ticket = new MaintenanceTicket { ContractId = contract.Id, TenantId = tenantId, Category = category, Description = description };
            db.MaintenanceTickets.Add(ticket);
            await db.SaveChangesAsync(ct);
            db.MaintenanceImages.AddRange(savedFiles.Select(path => new MaintenanceImage { TicketId = ticket.Id, Path = path }));
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch
        {
            foreach (var path in savedFiles) images.Delete(path);
            throw;
        }

        await TryNotifyAsync(contract.LandlordId, ticket.Id, "Báo hỏng mới",
            $"Phòng {await RoomCodeAsync(contract.Id, CancellationToken.None)} vừa gửi một phiếu báo hỏng.");
        return ticket.Id;
    }

    public async Task CancelAsync(UserContext user, long ticketId, CancellationToken ct = default)
    {
        var ticket = await FindReadableAsync(user, ticketId, ct);
        await MoveAsync(ticket, MaintenanceStatuses.Pending, MaintenanceStatuses.Cancelled, null,
            "Chỉ hủy được phiếu đang ở trạng thái Mới gửi.", ct);
        var landlordId = await db.TenancyContracts.Where(x => x.Id == ticket.ContractId).Select(x => x.LandlordId).FirstAsync(ct);
        await TryNotifyAsync(landlordId, ticket.Id, "Khách đã hủy báo hỏng",
            $"Phòng {await RoomCodeAsync(ticket.ContractId, CancellationToken.None)} đã hủy phiếu báo hỏng.");
    }

    // ---------- Chủ trọ ----------

    public async Task AcceptAsync(UserContext user, long ticketId, CancellationToken ct = default)
    {
        var ticket = await FindReadableAsync(user, ticketId, ct);
        await MoveAsync(ticket, MaintenanceStatuses.Pending, MaintenanceStatuses.InProgress, null,
            "Chỉ tiếp nhận được phiếu đang ở trạng thái Mới gửi.", ct);
        await NotifyTenantAsync(ticket, "Báo hỏng đang được xử lý", "Chủ trọ đã tiếp nhận phiếu báo hỏng của bạn.");
    }

    public async Task CompleteAsync(UserContext user, long ticketId, string? note, CancellationToken ct = default)
    {
        var resolution = RequireText(note, 2, "Ghi chú xử lý");
        var ticket = await FindReadableAsync(user, ticketId, ct);
        await MoveAsync(ticket, MaintenanceStatuses.InProgress, MaintenanceStatuses.Completed, resolution,
            "Phải tiếp nhận phiếu trước khi hoàn tất.", ct);
        await NotifyTenantAsync(ticket, "Báo hỏng đã hoàn tất", "Chủ trọ đã xử lý xong phiếu báo hỏng của bạn.");
    }

    // ---------- Hàm hỗ trợ ----------

    /// <summary>Chủ trọ: phiếu của khu trọ mình. Khách: chỉ phiếu của HĐ đang ACTIVE, không thấy phiếu của HĐ cũ.</summary>
    private IQueryable<MaintenanceTicket> Readable(UserContext user)
    {
        var contracts = user.IsLandlord
            ? db.TenancyContracts.Where(x => x.LandlordId == user.LandlordId)
            : db.TenancyContracts.Where(x => x.TenantId == user.UserId && x.Status == ContractStatuses.Active);
        var contractIds = contracts.Where(x => !x.IsDeleted).Select(x => x.Id);
        return db.MaintenanceTickets.Where(x => !x.IsDeleted && contractIds.Contains(x.ContractId));
    }

    private async Task<MaintenanceTicket> FindReadableAsync(UserContext user, long ticketId, CancellationToken ct)
    {
        var ticket = await Readable(user).AsNoTracking().FirstOrDefaultAsync(x => x.Id == ticketId, ct);
        if (ticket is not null) return ticket;
        if (await db.MaintenanceTickets.AnyAsync(x => x.Id == ticketId && !x.IsDeleted, ct))
            throw new ContractForbiddenException("Bạn không có quyền với phiếu báo hỏng này.");
        throw new KeyNotFoundException("Không tìm thấy phiếu báo hỏng.");
    }

    /// <summary>Đổi trạng thái có điều kiện: bấm đúp hoặc hai bên bấm cùng lúc thì chỉ một lần thành công.</summary>
    private async Task MoveAsync(MaintenanceTicket ticket, string from, string to, string? note, string error, CancellationToken ct)
    {
        var changed = await db.MaintenanceTickets.Where(x => x.Id == ticket.Id && x.Status == from)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.Status, to)
                .SetProperty(x => x.ResolutionNote, note)
                .SetProperty(x => x.UpdatedAt, DateTime.UtcNow), ct);
        if (changed == 0) throw new InvalidOperationException(error);
    }

    private async Task NotifyTenantAsync(MaintenanceTicket ticket, string title, string message)
    {
        // Khách đã hết HĐ thì không nhận thông báo về phòng cũ nữa.
        if (await db.TenancyContracts.AnyAsync(x => x.Id == ticket.ContractId && x.Status == ContractStatuses.Active))
            await TryNotifyAsync(ticket.TenantId, ticket.Id, title, message);
    }

    /// <summary>Phiếu đã lưu xong nên lỗi thông báo chỉ ghi log, không báo thất bại cho người dùng.</summary>
    private async Task TryNotifyAsync(long userId, long ticketId, string title, string message)
    {
        try
        {
            await notifications.CreateAsync(userId, title, message, "MAINTENANCE", ticketId, CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không tạo được thông báo cho phiếu báo hỏng {TicketId}.", ticketId);
        }
    }

    private Task<string> RoomCodeAsync(long contractId, CancellationToken ct) =>
        (from contract in db.TenancyContracts
         join room in db.Rooms on contract.RoomId equals room.Id
         where contract.Id == contractId
         select room.Code).FirstAsync(ct);

    private static string RequireText(string? value, int minLength, string label)
    {
        var text = value?.Trim() ?? "";
        return text.Length >= minLength && text.Length <= MaxTextLength
            ? text : throw new ArgumentException($"{label} phải từ {minLength} đến {MaxTextLength} ký tự.");
    }

    // SQLite trả về giờ không kèm múi giờ; đánh dấu UTC để app đổi đúng sang giờ Việt Nam.
    private static DateTime Utc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);
}
