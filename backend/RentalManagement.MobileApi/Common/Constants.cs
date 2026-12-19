namespace RentalManagement.MobileApi.Common;

public static class UserRoles
{
    public const string Landlord = "LANDLORD";
    public const string Tenant = "TENANT";
}

public static class RoomStatuses
{
    public const string Available = "AVAILABLE";
    public const string Occupied = "OCCUPIED";
    public const string Maintenance = "MAINTENANCE";
}

public static class ContractStatuses
{
    public const string Active = "ACTIVE";
    public const string Ended = "ENDED";
}

public static class InvoiceStatuses
{
    public const string Unpaid = "UNPAID";
    public const string Paid = "PAID";
}

public static class MaintenanceStatuses
{
    public const string Pending = "PENDING";
    public const string InProgress = "IN_PROGRESS";
    public const string Completed = "COMPLETED";
    public const string Cancelled = "CANCELLED";
}
