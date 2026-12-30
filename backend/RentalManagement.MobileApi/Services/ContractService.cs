using System.Net.Mail;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using RentalManagement.MobileApi.Common;
using RentalManagement.MobileApi.Data;
using RentalManagement.MobileApi.Models.DTOs;
using RentalManagement.MobileApi.Models.Entities;

namespace RentalManagement.MobileApi.Services;

/// <summary>Đã đăng nhập nhưng không có quyền với hợp đồng này (trả 403).</summary>
public class ContractForbiddenException(string message) : Exception(message);

public partial class ContractService(
    AppDbContext db, CccdStorageService cccdStorage, EmailService emailService, ILogger<ContractService> logger)
{
    private const int MaxDurationMonths = 60;

    // ---------- Xem ----------

    public async Task<List<AvailableRoomDto>> ListAvailableRoomsAsync(long landlordId, CancellationToken ct = default) =>
        await (from room in db.Rooms.AsNoTracking()
               join hostel in db.Hostels on room.HostelId equals hostel.Id
               where hostel.LandlordId == landlordId && !hostel.IsDeleted && !room.IsDeleted
                     && room.Status == RoomStatuses.Available
               orderby room.Floor, room.Code
               select new AvailableRoomDto(room.Id, room.Code, room.Floor, room.Capacity, room.Rent, room.Deposit))
            .ToListAsync(ct);

    /// <summary>Chủ trọ thấy mọi HĐ của mình; khách thuê chỉ thấy HĐ đang hiệu lực của chính họ.</summary>
    public async Task<List<ContractSummaryDto>> ListAsync(UserContext user, string? status, CancellationToken ct = default)
    {
        if (!string.IsNullOrEmpty(status) && status is not (ContractStatuses.Active or ContractStatuses.Ended))
            throw new ArgumentException("Trạng thái hợp đồng không hợp lệ.");

        var contracts = db.TenancyContracts.AsNoTracking().Where(x => !x.IsDeleted);
        if (user.IsLandlord)
            contracts = contracts.Where(x => x.LandlordId == user.LandlordId);
        else
            contracts = contracts.Where(x => x.TenantId == user.UserId && x.Status == ContractStatuses.Active);
        if (!string.IsNullOrEmpty(status))
            contracts = contracts.Where(x => x.Status == status);

        return await (from contract in contracts
                      join room in db.Rooms on contract.RoomId equals room.Id
                      join tenant in db.Users on contract.TenantId equals tenant.Id
                      orderby contract.Id descending
                      select new ContractSummaryDto(contract.Id, room.Code, tenant.FullName, tenant.Phone,
                          contract.StartDate, contract.EndDate, contract.Rent, contract.Status))
            .ToListAsync(ct);
    }

    public async Task<ContractDetailDto> GetDetailAsync(UserContext user, long contractId, CancellationToken ct = default)
    {
        var contract = await FindReadableAsync(user, contractId, ct);
        var room = await db.Rooms.AsNoTracking().FirstAsync(x => x.Id == contract.RoomId, ct);
        var hostel = await db.Hostels.AsNoTracking().FirstAsync(x => x.Id == room.HostelId, ct);
        var tenant = await db.Users.AsNoTracking().FirstAsync(x => x.Id == contract.TenantId, ct);
        var profile = await db.TenantProfiles.AsNoTracking().FirstOrDefaultAsync(x => x.UserId == tenant.Id, ct);
        var members = await ActiveMembers(contract.Id).AsNoTracking().OrderBy(x => x.Id).ToListAsync(ct);

        // Chỉ số ban đầu luôn nằm ở "tháng 0" (xem CreateAsync), không lấy nhầm chỉ số của tháng thường.
        var initialReading = await db.MeterReadings.AsNoTracking()
            .FirstOrDefaultAsync(x => x.ContractId == contract.Id && x.Month == 0 && !x.IsDeleted, ct);

        // Khách đã sang thuê chỗ khác thì chủ trọ cũ không còn được xem CCCD và email mới của khách.
        var canSeeProfile = user.IsTenant || tenant.LandlordId == user.LandlordId;
        return new ContractDetailDto(
            contract.Id, room.Id, room.Code, room.Floor, room.Capacity, hostel.Name,
            tenant.FullName, tenant.Phone, canSeeProfile ? tenant.Email : MaskEmail(tenant.Email),
            canSeeProfile ? profile?.CitizenId ?? "" : MaskCitizenId(profile?.CitizenId ?? ""),
            canSeeProfile && profile?.CitizenFrontPath != null,
            canSeeProfile && profile?.CitizenBackPath != null,
            contract.StartDate, contract.EndDate, contract.Rent, contract.Deposit,
            initialReading?.OldElectricity ?? 0, initialReading?.OldWater ?? 0, contract.Status,
            members.Select(x => ToDto(x, user)).ToList());
    }

    // ---------- Tạo hợp đồng ----------

    public async Task<CreateContractResult> CreateAsync(long landlordId, CreateContractRequest request, CancellationToken ct = default)
    {
        var fullName = RequireName(request.FullName);
        var phone = RequirePhone(request.Phone);
        var email = RequireEmail(request.Email);
        var citizenId = RequireCitizenId(request.CitizenId);
        if (request.CitizenFront is null || request.CitizenBack is null)
            throw new ArgumentException("Cần chụp đủ ảnh CCCD mặt trước và mặt sau.");
        if (request.StartDate is null)
            throw new ArgumentException("Vui lòng chọn ngày bắt đầu.");
        if (request.StartDate < DateTime.Today.AddYears(-5) || request.StartDate > DateTime.Today.AddYears(1))
            throw new ArgumentException("Ngày bắt đầu không được quá 5 năm trước hoặc quá 1 năm tới.");
        RequireDuration(request.DurationMonths);
        if (request.Rent <= 0) throw new ArgumentException("Giá thuê phải lớn hơn 0.");
        if (request.Deposit < 0) throw new ArgumentException("Tiền cọc không được âm.");
        if (request.InitialElectricity < 0 || request.InitialWater < 0)
            throw new ArgumentException("Chỉ số điện nước ban đầu không được âm.");

        var savedFiles = new List<string>();
        var replacedFiles = new List<string?>();
        User tenant;
        TenancyContract contract;
        string? temporaryPassword = null;

        try
        {
            var front = await cccdStorage.SaveAsync(request.CitizenFront, ct);
            savedFiles.Add(front);
            var back = await cccdStorage.SaveAsync(request.CitizenBack, ct);
            savedFiles.Add(back);

            // Từ đây tới Commit: lỗi ở bất kỳ bước nào thì DB quay lại như cũ, không để lại user mồ côi.
            await using var transaction = await db.Database.BeginTransactionAsync(ct);

            var room = await FindOwnedRoomAsync(landlordId, request.RoomId, ct);
            if (await db.TenancyContracts.AnyAsync(x => x.RoomId == room.Id && x.Status == ContractStatuses.Active && !x.IsDeleted, ct))
                throw new InvalidOperationException("Phòng này đang có hợp đồng hiệu lực.");

            // Đổi trạng thái có điều kiện: hai yêu cầu cùng lúc thì chỉ một yêu cầu giữ được phòng.
            var claimed = await db.Rooms
                .Where(x => x.Id == room.Id && x.Status == RoomStatuses.Available)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(x => x.Status, RoomStatuses.Occupied)
                    .SetProperty(x => x.UpdatedAt, DateTime.UtcNow), ct);
            if (claimed == 0)
                throw new InvalidOperationException("Phòng này không còn trống.");

            var existing = await db.Users.FirstOrDefaultAsync(x => x.Phone == phone, ct);
            if (existing is not null)
                await EnsureReusableAsync(existing, citizenId, ct);
            if (await db.Users.AnyAsync(x => x.Phone != phone && x.Email.ToLower() == email, ct))
                throw new InvalidOperationException("Email này đã được dùng cho một tài khoản khác.");

            if (existing is null)
            {
                temporaryPassword = GeneratePassword();
                tenant = new User
                {
                    FullName = fullName, Phone = phone, Email = email, Role = UserRoles.Tenant,
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword(temporaryPassword)
                };
                db.Users.Add(tenant);
            }
            else
            {
                // Giữ tài khoản và mật khẩu cũ, nhưng lấy họ tên và email mới nhất chủ trọ vừa nhập.
                tenant = existing;
                tenant.FullName = fullName;
                tenant.Email = email;
                tenant.UpdatedAt = DateTime.UtcNow;
                // Có thể có thông báo tạo sau khi HĐ cũ kết thúc (VD: chủ trọ cũ xác nhận đã thu tiền).
                await HideNotificationsAsync(tenant.Id, ct);
            }
            // Một người không được đứng tên 2 hợp đồng hiệu lực bằng 2 số điện thoại khác nhau.
            var citizenHasContract = await (from profileOfOther in db.TenantProfiles
                                            join active in db.TenancyContracts on profileOfOther.UserId equals active.TenantId
                                            where profileOfOther.CitizenId == citizenId && active.Status == ContractStatuses.Active && !active.IsDeleted
                                            select active.Id).AnyAsync(ct);
            if (citizenHasContract)
                throw new InvalidOperationException("Số CCCD này đang đứng tên một hợp đồng hiệu lực khác.");

            tenant.LandlordId = landlordId;
            await db.SaveChangesAsync(ct);

            var profile = await db.TenantProfiles.FirstOrDefaultAsync(x => x.UserId == tenant.Id, ct);
            if (profile is null)
            {
                profile = new TenantProfile { UserId = tenant.Id };
                db.TenantProfiles.Add(profile);
            }
            else
            {
                replacedFiles.AddRange([profile.CitizenFrontPath, profile.CitizenBackPath]);
                profile.UpdatedAt = DateTime.UtcNow;
            }
            profile.CitizenId = citizenId;
            profile.CitizenFrontPath = front;
            profile.CitizenBackPath = back;

            var startDate = request.StartDate.Value.Date;
            contract = new TenancyContract
            {
                LandlordId = landlordId, RoomId = room.Id, TenantId = tenant.Id,
                StartDate = startDate, EndDate = startDate.AddMonths(request.DurationMonths),
                Rent = request.Rent, Deposit = request.Deposit,
                Status = ContractStatuses.Active
            };
            db.TenancyContracts.Add(contract);
            await db.SaveChangesAsync(ct);

            // Chỉ số ban đầu lưu ở "tháng 0": tháng đầu tiên vẫn lấy làm "số cũ", nhưng không thể
            // xuất hóa đơn nhầm cho tháng khách chưa dọn vào (hóa đơn chỉ nhận tháng 1-12).
            db.MeterReadings.Add(new MeterReading
            {
                ContractId = contract.Id, Year = startDate.Year, Month = 0,
                OldElectricity = request.InitialElectricity, NewElectricity = request.InitialElectricity,
                OldWater = request.InitialWater, NewWater = request.InitialWater
            });
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch
        {
            // Rollback DB không tự xóa file, nên phải dọn ảnh vừa lưu.
            DeleteFiles(savedFiles);
            throw;
        }

        DeleteFiles(replacedFiles);

        // Gửi email SAU khi commit: SMTP chậm hoặc lỗi không được làm hỏng hợp đồng đã tạo.
        var emailSent = await SendAccountEmailAsync(tenant, temporaryPassword);
        return new CreateContractResult(contract.Id, temporaryPassword is not null, emailSent, tenant.Phone,
            emailSent ? null : temporaryPassword);
    }

    // ---------- Gia hạn & kết thúc ----------

    public async Task ExtendAsync(long landlordId, long contractId, int months, CancellationToken ct = default)
    {
        RequireDuration(months);
        var contract = await FindOwnedActiveAsync(landlordId, contractId, ct);
        contract.EndDate = contract.EndDate.AddMonths(months);
        contract.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Còn hóa đơn chưa thu mà chưa xác nhận thì chỉ trả về cảnh báo, chưa kết thúc.</summary>
    public async Task<EndContractResult> EndAsync(long landlordId, long contractId, bool confirmUnpaid, CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var contract = await FindOwnedActiveAsync(landlordId, contractId, ct);

        // SQLite không SUM được decimal nên cộng ở phía C#.
        var unpaid = await db.Invoices
            .Where(x => x.ContractId == contractId && x.Status == InvoiceStatuses.Unpaid && !x.IsDeleted)
            .Select(x => x.Total).ToListAsync(ct);
        if (unpaid.Count > 0 && !confirmUnpaid)
            return new EndContractResult(false, unpaid.Count, unpaid.Sum());

        contract.Status = ContractStatuses.Ended;
        contract.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        await db.Rooms.Where(x => x.Id == contract.RoomId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.Status, RoomStatuses.Available)
                .SetProperty(x => x.UpdatedAt, DateTime.UtcNow), ct);
        await HideNotificationsAsync(contract.TenantId, ct);
        await transaction.CommitAsync(ct);
        return new EndContractResult(true, unpaid.Count, unpaid.Sum());
    }

    // ---------- Người ở ghép ----------

    public async Task<ContractMemberDto> AddMemberAsync(UserContext user, long contractId, AddMemberRequest request, CancellationToken ct = default)
    {
        var fullName = RequireName(request.FullName);
        var citizenId = RequireCitizenId(request.CitizenId);
        var phone = string.IsNullOrWhiteSpace(request.Phone) ? "" : RequirePhone(request.Phone);

        var savedFiles = new List<string>();
        try
        {
            var member = new ContractMember { ContractId = contractId, FullName = fullName, CitizenId = citizenId, Phone = phone };
            if (request.CitizenFront is not null)
                savedFiles.Add(member.CitizenFrontPath = await cccdStorage.SaveAsync(request.CitizenFront, ct));
            if (request.CitizenBack is not null)
                savedFiles.Add(member.CitizenBackPath = await cccdStorage.SaveAsync(request.CitizenBack, ct));

            // Đếm và thêm trong cùng transaction để hai lần bấm cùng lúc không vượt sức chứa.
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            var contract = await FindOwnedActiveAsync(user.LandlordId ?? 0, contractId, ct);
            var capacity = await db.Rooms.Where(x => x.Id == contract.RoomId).Select(x => x.Capacity).FirstAsync(ct);
            var occupants = 1 + await ActiveMembers(contractId).CountAsync(ct);
            if (occupants + 1 > capacity)
                throw new InvalidOperationException($"Phòng chỉ chứa tối đa {capacity} người, hiện đã có {occupants} người ở.");

            var isTenant = await db.TenantProfiles.AnyAsync(x => x.UserId == contract.TenantId && x.CitizenId == citizenId, ct);
            if (isTenant || await ActiveMembers(contractId).AnyAsync(x => x.CitizenId == citizenId, ct))
                throw new InvalidOperationException("Số CCCD này đã có trong hợp đồng.");

            db.ContractMembers.Add(member);
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return ToDto(member, user);
        }
        catch
        {
            DeleteFiles(savedFiles);
            throw;
        }
    }

    public async Task RemoveMemberAsync(long landlordId, long contractId, long memberId, CancellationToken ct = default)
    {
        await FindOwnedActiveAsync(landlordId, contractId, ct);
        var member = await ActiveMembers(contractId).FirstOrDefaultAsync(x => x.Id == memberId, ct)
            ?? throw new KeyNotFoundException("Không tìm thấy người ở ghép.");
        string?[] files = [member.CitizenFrontPath, member.CitizenBackPath];
        member.IsDeleted = true;
        member.CitizenFrontPath = null;
        member.CitizenBackPath = null;
        member.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        DeleteFiles(files);
    }

    // ---------- Ảnh CCCD ----------

    /// <summary>Chỉ chủ trọ hiện tại của khách hoặc chính khách (còn HĐ) mới xem được.</summary>
    public async Task<(Stream Content, string ContentType)> OpenTenantImageAsync(UserContext user, long contractId, bool front, CancellationToken ct = default)
    {
        var contract = await FindReadableAsync(user, contractId, ct);
        if (user.IsLandlord)
        {
            var currentLandlordId = await db.Users.Where(x => x.Id == contract.TenantId).Select(x => x.LandlordId).FirstAsync(ct);
            if (currentLandlordId != user.LandlordId)
                throw new ContractForbiddenException("Khách đã chuyển sang khu trọ khác, bạn không còn quyền xem CCCD.");
        }
        var profile = await db.TenantProfiles.AsNoTracking().FirstOrDefaultAsync(x => x.UserId == contract.TenantId, ct);
        return OpenImage(front ? profile?.CitizenFrontPath : profile?.CitizenBackPath);
    }

    public async Task<(Stream Content, string ContentType)> OpenMemberImageAsync(UserContext user, long contractId, long memberId, bool front, CancellationToken ct = default)
    {
        await FindOwnedAsync(user.LandlordId ?? 0, contractId, ct);
        var member = await ActiveMembers(contractId).AsNoTracking().FirstOrDefaultAsync(x => x.Id == memberId, ct)
            ?? throw new KeyNotFoundException("Không tìm thấy người ở ghép.");
        return OpenImage(front ? member.CitizenFrontPath : member.CitizenBackPath);
    }

    // ---------- Hàm hỗ trợ ----------

    private IQueryable<ContractMember> ActiveMembers(long contractId) =>
        db.ContractMembers.Where(x => x.ContractId == contractId && !x.IsDeleted);

    private async Task<TenancyContract> FindReadableAsync(UserContext user, long contractId, CancellationToken ct)
    {
        if (user.IsLandlord)
            return await FindOwnedAsync(user.LandlordId ?? 0, contractId, ct);
        var contract = await db.TenancyContracts.FirstOrDefaultAsync(x => x.Id == contractId && !x.IsDeleted, ct)
            ?? throw new KeyNotFoundException("Không tìm thấy hợp đồng.");
        if (contract.TenantId != user.UserId || contract.Status != ContractStatuses.Active)
            throw new ContractForbiddenException("Bạn không có quyền xem hợp đồng này.");
        return contract;
    }

    private async Task<TenancyContract> FindOwnedAsync(long landlordId, long contractId, CancellationToken ct)
    {
        var contract = await db.TenancyContracts.FirstOrDefaultAsync(x => x.Id == contractId && !x.IsDeleted, ct)
            ?? throw new KeyNotFoundException("Không tìm thấy hợp đồng.");
        if (contract.LandlordId != landlordId)
            throw new ContractForbiddenException("Hợp đồng này thuộc về chủ trọ khác.");
        return contract;
    }

    private async Task<TenancyContract> FindOwnedActiveAsync(long landlordId, long contractId, CancellationToken ct)
    {
        var contract = await FindOwnedAsync(landlordId, contractId, ct);
        if (contract.Status != ContractStatuses.Active)
            throw new InvalidOperationException("Hợp đồng đã kết thúc.");
        return contract;
    }

    private async Task<RoomEntity> FindOwnedRoomAsync(long landlordId, long roomId, CancellationToken ct)
    {
        var room = await db.Rooms.AsNoTracking().FirstOrDefaultAsync(x => x.Id == roomId && !x.IsDeleted, ct)
            ?? throw new KeyNotFoundException("Không tìm thấy phòng.");
        if (!await db.Hostels.AnyAsync(x => x.Id == room.HostelId && x.LandlordId == landlordId && !x.IsDeleted, ct))
            throw new ContractForbiddenException("Phòng này thuộc về chủ trọ khác.");
        return room;
    }

    private async Task EnsureReusableAsync(User user, string citizenId, CancellationToken ct)
    {
        if (user.Role != UserRoles.Tenant || user.IsDeleted)
            throw new InvalidOperationException("Số điện thoại này không dùng được cho tài khoản khách thuê.");
        if (await db.TenancyContracts.AnyAsync(x => x.TenantId == user.Id && x.Status == ContractStatuses.Active && !x.IsDeleted, ct))
            throw new InvalidOperationException("Khách có số điện thoại này đang có hợp đồng hiệu lực khác.");
        // Tránh gõ nhầm SĐT rồi gắn hợp đồng vào tài khoản của người khác.
        var oldCitizenId = await db.TenantProfiles.Where(x => x.UserId == user.Id).Select(x => x.CitizenId).FirstOrDefaultAsync(ct);
        if (!string.IsNullOrEmpty(oldCitizenId) && oldCitizenId != citizenId)
            throw new InvalidOperationException("Số điện thoại này đã gắn với một số CCCD khác. Vui lòng kiểm tra lại.");
    }

    /// <summary>Khách ký HĐ mới bằng tài khoản cũ thì không được thấy thông báo của HĐ trước.</summary>
    private Task HideNotificationsAsync(long tenantId, CancellationToken ct) =>
        db.Notifications.Where(x => x.UserId == tenantId && !x.IsDeleted)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.IsDeleted, true)
                .SetProperty(x => x.UpdatedAt, DateTime.UtcNow), ct);

    private Task<bool> SendAccountEmailAsync(User tenant, string? temporaryPassword)
    {
        var body = temporaryPassword is null
            ? $"Xin chào {tenant.FullName},\n\nHợp đồng thuê phòng mới của bạn đã có hiệu lực. Hãy đăng nhập bằng tài khoản cũ (SĐT {tenant.Phone})."
            : $"Xin chào {tenant.FullName},\n\nHợp đồng thuê phòng của bạn đã có hiệu lực.\nTài khoản: {tenant.Phone}\nMật khẩu tạm: {temporaryPassword}\n\nHãy đổi mật khẩu sau khi đăng nhập lần đầu.";
        // Không dùng token của request: khách tắt app giữa chừng thì email vẫn phải được gửi.
        return emailService.SendAsync(tenant, "Thông tin tài khoản thuê phòng", body, CancellationToken.None);
    }

    private (Stream, string) OpenImage(string? fileName) =>
        cccdStorage.OpenRead(fileName ?? throw new KeyNotFoundException("Chưa có ảnh CCCD."));

    private void DeleteFiles(IEnumerable<string?> fileNames)
    {
        foreach (var fileName in fileNames)
        {
            try { cccdStorage.Delete(fileName); }
            catch (Exception ex) { logger.LogWarning(ex, "Không xóa được một ảnh CCCD cũ."); }
        }
    }

    private static ContractMemberDto ToDto(ContractMember member, UserContext user) => new(
        member.Id, member.FullName,
        user.IsLandlord ? member.CitizenId : MaskCitizenId(member.CitizenId),
        member.Phone,
        user.IsLandlord && member.CitizenFrontPath != null,
        user.IsLandlord && member.CitizenBackPath != null);

    private static string MaskCitizenId(string value) =>
        value.Length > 3 ? new string('*', value.Length - 3) + value[^3..] : value;

    private static string MaskEmail(string value) =>
        value.Contains('@') ? "***" + value[value.LastIndexOf('@')..] : value;

    private static string GeneratePassword() =>
        // Bỏ các ký tự dễ nhìn nhầm như 0/O, 1/l/I.
        RandomNumberGenerator.GetString("ABCDEFGHJKMNPQRSTUVWXYZabcdefghjkmnpqrstuvwxyz23456789", 10);

    private static string RequireName(string? value)
    {
        var name = value?.Trim() ?? "";
        return name.Length is >= 2 and <= 100 && NameRegex().IsMatch(name)
            ? name : throw new ArgumentException("Họ tên phải từ 2 đến 100 ký tự, chỉ gồm chữ cái và khoảng trắng.");
    }

    private static string RequirePhone(string? value)
    {
        var phone = value?.Trim() ?? "";
        return PhoneRegex().IsMatch(phone) ? phone : throw new ArgumentException("Số điện thoại phải gồm đúng 10 chữ số và bắt đầu bằng 0.");
    }

    private static string RequireCitizenId(string? value)
    {
        var citizenId = value?.Trim() ?? "";
        return CitizenIdRegex().IsMatch(citizenId) ? citizenId : throw new ArgumentException("Số CCCD phải gồm đúng 12 chữ số.");
    }

    private static string RequireEmail(string? value)
    {
        var email = value?.Trim().ToLowerInvariant() ?? "";
        return MailAddress.TryCreate(email, out var parsed) && parsed.Address == email && parsed.Host.Contains('.')
            ? email : throw new ArgumentException("Email không hợp lệ.");
    }

    private static void RequireDuration(int months)
    {
        if (months is < 1 or > MaxDurationMonths)
            throw new ArgumentException($"Thời hạn phải từ 1 đến {MaxDurationMonths} tháng.");
    }

    // Chữ cái mọi ngôn ngữ kèm dấu (tên tiếng Việt), cho phép dấu cách, chấm, nháy và gạch nối.
    [GeneratedRegex(@"\A[\p{L}\p{M} .'-]+\z")]
    private static partial Regex NameRegex();

    [GeneratedRegex(@"\A0[0-9]{9}\z")]
    private static partial Regex PhoneRegex();

    [GeneratedRegex(@"\A[0-9]{12}\z")]
    private static partial Regex CitizenIdRegex();
}
