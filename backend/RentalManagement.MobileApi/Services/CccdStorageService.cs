namespace RentalManagement.MobileApi.Services;

/// <summary>
/// Lưu ảnh CCCD NGOÀI wwwroot (Storage/cccd/) nên không có đường dẫn công khai nào tới ảnh.
/// Ảnh chỉ được đọc lại qua ContractsController, nơi kiểm tra JWT và quyền của người gọi.
/// </summary>
public class CccdStorageService
{
    public const long MaxFileSize = 5 * 1024 * 1024;

    private readonly string _root;

    public CccdStorageService(IWebHostEnvironment environment)
        : this(Path.Combine(environment.ContentRootPath, "Storage", "cccd")) { }

    public CccdStorageService(string root) => _root = Path.GetFullPath(root);

    /// <summary>Kiểm tra và lưu ảnh, trả về tên file ngẫu nhiên để ghi vào DB.</summary>
    public async Task<string> SaveAsync(IFormFile file, CancellationToken cancellationToken = default)
    {
        if (file.Length == 0)
            throw new ArgumentException("Ảnh CCCD đang trống.");
        if (file.Length > MaxFileSize)
            throw new ArgumentException("Ảnh CCCD không được vượt quá 5MB.");

        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer, cancellationToken);
        var bytes = buffer.ToArray();

        // Nhận dạng theo nội dung thật của file, không tin tên file hay Content-Type do client gửi.
        var extension = DetectExtension(bytes)
            ?? throw new ArgumentException("Ảnh CCCD phải là file JPG hoặc PNG.");

        Directory.CreateDirectory(_root);
        var fileName = $"{Guid.NewGuid():N}{extension}";
        var path = Path.Combine(_root, fileName);
        try
        {
            await File.WriteAllBytesAsync(path, bytes, cancellationToken);
        }
        catch
        {
            File.Delete(path);
            throw;
        }
        return fileName;
    }

    public (Stream Content, string ContentType) OpenRead(string fileName)
    {
        var path = ResolvePath(fileName);
        if (!File.Exists(path))
            throw new KeyNotFoundException("Không tìm thấy ảnh CCCD.");
        var contentType = Path.GetExtension(path) == ".png" ? "image/png" : "image/jpeg";
        return (File.OpenRead(path), contentType);
    }

    public void Delete(string? fileName)
    {
        if (!string.IsNullOrEmpty(fileName))
            File.Delete(ResolvePath(fileName));
    }

    private string ResolvePath(string fileName)
    {
        // Chặn path traversal: chỉ chấp nhận đúng tên file, không chấp nhận đường dẫn.
        if (string.IsNullOrWhiteSpace(fileName) || fileName != Path.GetFileName(fileName))
            throw new KeyNotFoundException("Không tìm thấy ảnh CCCD.");
        return Path.Combine(_root, fileName);
    }

    private static string? DetectExtension(ReadOnlySpan<byte> bytes)
    {
        if (bytes.StartsWith(new byte[] { 0xFF, 0xD8, 0xFF })) return ".jpg";
        if (bytes.StartsWith(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })) return ".png";
        return null;
    }
}
