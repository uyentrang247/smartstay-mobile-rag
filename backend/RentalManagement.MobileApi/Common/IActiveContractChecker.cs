namespace RentalManagement.MobileApi.Common;

public interface IActiveContractChecker
{
    Task<bool> HasActiveContractAsync(long tenantUserId, CancellationToken cancellationToken = default);
}
