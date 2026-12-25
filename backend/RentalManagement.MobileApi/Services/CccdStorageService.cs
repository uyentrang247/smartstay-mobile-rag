namespace RentalManagement.MobileApi.Services;

/// <summary>Ảnh CCCD, lưu ở Storage/cccd/.</summary>
public class CccdStorageService(string root) : PrivateImageStorage(root, "Ảnh CCCD")
{
    public CccdStorageService(IWebHostEnvironment environment)
        : this(Path.Combine(environment.ContentRootPath, "Storage", "cccd")) { }
}

/// <summary>Ảnh báo hỏng chụp bên trong phòng khách nên cũng là ảnh riêng tư, lưu ở Storage/maintenance/.</summary>
public class MaintenanceImageStorage(string root) : PrivateImageStorage(root, "Ảnh báo hỏng")
{
    public MaintenanceImageStorage(IWebHostEnvironment environment)
        : this(Path.Combine(environment.ContentRootPath, "Storage", "maintenance")) { }
}
