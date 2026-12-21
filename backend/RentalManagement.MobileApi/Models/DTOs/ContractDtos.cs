namespace RentalManagement.MobileApi.Models.DTOs;

/// <summary>Gửi lên dạng multipart/form-data vì có kèm 2 ảnh CCCD.</summary>
public class CreateContractRequest
{
    public long RoomId { get; set; }
    public string? FullName { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? CitizenId { get; set; }
    public DateTime? StartDate { get; set; }
    public int DurationMonths { get; set; }
    public decimal Rent { get; set; }
    public decimal Deposit { get; set; }
    public int InitialElectricity { get; set; }
    public int InitialWater { get; set; }
    public IFormFile? CitizenFront { get; set; }
    public IFormFile? CitizenBack { get; set; }
}

/// <summary>Ảnh CCCD của người ở ghép không bắt buộc (VD: trẻ em chưa có CCCD bản cứng thì chụp sau).</summary>
public class AddMemberRequest
{
    public string? FullName { get; set; }
    public string? CitizenId { get; set; }
    public string? Phone { get; set; }
    public IFormFile? CitizenFront { get; set; }
    public IFormFile? CitizenBack { get; set; }
}

public record ExtendContractRequest(int Months);

/// <summary>ConfirmUnpaid = true khi chủ trọ đã xem cảnh báo nợ và vẫn muốn kết thúc.</summary>
public record EndContractRequest(bool ConfirmUnpaid);

public record AvailableRoomDto(long Id, string Code, int Floor, int Capacity, decimal Rent, decimal Deposit);

public record ContractSummaryDto(
    long Id, string RoomCode, string TenantName, string TenantPhone,
    DateTime StartDate, DateTime EndDate, decimal Rent, string Status);

public record ContractMemberDto(long Id, string FullName, string CitizenId, string Phone, bool HasFrontImage, bool HasBackImage);

public record ContractDetailDto(
    long Id, long RoomId, string RoomCode, int Floor, int Capacity, string HostelName,
    string TenantName, string TenantPhone, string TenantEmail, string CitizenId,
    bool HasFrontImage, bool HasBackImage,
    DateTime StartDate, DateTime EndDate, decimal Rent, decimal Deposit,
    int InitialElectricity, int InitialWater, string Status,
    IReadOnlyList<ContractMemberDto> Members);

/// <summary>
/// TemporaryPassword chỉ có giá trị khi vừa tạo tài khoản mới mà email KHÔNG gửi được,
/// để chủ trọ đưa trực tiếp cho khách. Mật khẩu này không được lưu lại ở đâu.
/// </summary>
public record CreateContractResult(
    long ContractId, bool IsNewAccount, bool EmailSent, string LoginPhone, string? TemporaryPassword);

public record EndContractResult(bool Ended, int UnpaidCount, decimal UnpaidTotal);
