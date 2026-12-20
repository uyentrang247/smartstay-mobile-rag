using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace RentalManagement.MobileApi.Common;

public class JwtSettings
{
    public const string SectionName = "Jwt";
    private const string DevFallbackKey = "SmartStay-Mobile-RAG-Dev-Only-JWT-Signing-Key-2026-32BytesMin!";

    public string Issuer { get; set; } = "RentalManagement.MobileApi";
    public string Audience { get; set; } = "RentalManagement.MobileApp";
    public string Key { get; set; } = string.Empty;
    public int ExpireDays { get; set; } = 7;

    public string ResolveSigningKey(IHostEnvironment environment)
    {
        if (!string.IsNullOrWhiteSpace(Key) && Encoding.UTF8.GetByteCount(Key) >= 32)
            return Key;

        if (environment.IsDevelopment())
            return DevFallbackKey;

        throw new InvalidOperationException(
            "Jwt:Key must be configured (at least 32 bytes) via user-secrets or environment variables outside Development.");
    }

    public SymmetricSecurityKey CreateSecurityKey(IHostEnvironment environment) =>
        new(Encoding.UTF8.GetBytes(ResolveSigningKey(environment)));
}
