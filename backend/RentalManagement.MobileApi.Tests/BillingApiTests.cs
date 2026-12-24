using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;
using RentalManagement.MobileApi.Common;
using RentalManagement.MobileApi.Data;
using RentalManagement.MobileApi.Models.Entities;
using RentalManagement.MobileApi.Services;

namespace RentalManagement.MobileApi.Tests;

/// <summary>Kiểm thử API thật (JWT + Middleware + SQLite + VietQR + Notification) cho toàn bộ luồng Điện nước & Hóa đơn.</summary>
public sealed class BillingApiTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"billing-tests-{Guid.NewGuid():N}");
    private readonly WebApplicationFactory<Program> _app;

    public BillingApiTests()
    {
        Directory.CreateDirectory(_folder);
        _app = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("ConnectionStrings:DefaultConnection", $"Data Source={Path.Combine(_folder, "test.db")}");
        });
    }

    public void Dispose()
    {
        _app.Dispose();
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void VietQrService_BuildsValidNapas247Payload_WithValidCrc16()
    {
        var payload = VietQrService.BuildNapas247Payload("970422", "0900000001", 2100000m, "INV-202612-001");

        Assert.StartsWith("000201010212", payload);
        Assert.Contains("A000000727", payload);
        Assert.Contains("970422", payload);
        Assert.Contains("0900000001", payload);
        Assert.Contains("QRIBFTTA", payload);
        Assert.Contains("5303704", payload);
        Assert.Contains("54072100000", payload);
        Assert.Contains("INV-202612-001", payload);

        var bodyWithoutCrc = payload[..^4];
        var crc = payload[^4..];
        Assert.Equal(VietQrService.ComputeCrc16CcittFalse(bodyWithoutCrc), crc);
    }

    [Fact]
    public async Task FullBillingFlow_BankConfig_BatchGenerate_Notify_VietQr_MarkPaidOnce_AndRbac()
    {
        var (landlord1Token, contract1Id, tenant1Token) = await GetActorAsync(1);
        var (landlord2Token, _, tenant2Token) = await GetActorAsync(2);

        // 1. Chủ trọ 1 thiết lập STK ngân hàng riêng
        var saveBank = await SendJsonAsync(landlord1Token, HttpMethod.Put, "/api/invoices/bank-account", new
        {
            bankCode = "MB",
            accountNumber = "0900000001",
            accountName = "Nguyễn Văn An"
        });
        Assert.Equal(HttpStatusCode.OK, saveBank.Status);
        Assert.Equal("NGUYEN VAN AN", saveBank.Data.GetProperty("accountName").GetString());

        // 2. Chủ trọ 1 ghi chỉ số điện nước tháng 12/2026
        var meterRes = await SendJsonAsync(landlord1Token, HttpMethod.Post, "/api/meter-readings", new
        {
            contractId = contract1Id,
            year = 2026,
            month = 12,
            newElectricity = 50,
            newWater = 5
        });
        Assert.Equal(HttpStatusCode.OK, meterRes.Status);

        // 3. Xuất hóa đơn hàng loạt tháng 12/2026
        var batchRes = await SendJsonAsync(landlord1Token, HttpMethod.Post, "/api/invoices/batch", new
        {
            year = 2026,
            month = 12
        });
        Assert.Equal(HttpStatusCode.OK, batchRes.Status);
        Assert.Equal(1, batchRes.Data.GetProperty("createdCount").GetInt32());

        var invoiceId = batchRes.Data.GetProperty("createdInvoices")[0].GetProperty("id").GetInt64();
        var invoiceCode = batchRes.Data.GetProperty("createdInvoices")[0].GetProperty("code").GetString()!;
        Assert.Equal("INV-202612-001", invoiceCode);

        // 4. Khách thuê 1 nhận được thông báo hóa đơn mới và xem được chi tiết + VietQR
        var unreadRes = await SendJsonAsync(tenant1Token, HttpMethod.Get, "/api/notifications/unread-count");
        Assert.Equal(1, unreadRes.Data.GetProperty("count").GetInt32());

        var detailRes = await SendJsonAsync(tenant1Token, HttpMethod.Get, $"/api/invoices/{invoiceId}");
        Assert.Equal(HttpStatusCode.OK, detailRes.Status);
        Assert.Equal(2100000m, detailRes.Data.GetProperty("total").GetDecimal());
        var vietQr = detailRes.Data.GetProperty("vietQr");
        Assert.True(vietQr.GetProperty("isConfigured").GetBoolean());
        Assert.Equal("0900000001", vietQr.GetProperty("accountNumber").GetString());
        Assert.Contains("INV-202612-001", vietQr.GetProperty("qrPayload").GetString()!);

        // 5. RBAC: Chủ trọ 2 và Khách thuê 2 không xem/thu được hóa đơn của Chủ trọ 1
        Assert.Equal(HttpStatusCode.Forbidden, (await SendJsonAsync(landlord2Token, HttpMethod.Get, $"/api/invoices/{invoiceId}")).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendJsonAsync(tenant2Token, HttpMethod.Get, $"/api/invoices/{invoiceId}")).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendJsonAsync(landlord2Token, HttpMethod.Patch, $"/api/invoices/{invoiceId}/pay")).Status);

        // 6. Sửa chỉ số khi hóa đơn CHƯA THU -> hóa đơn tự tính lại (+10 kWh = +35.000 => 2.135.000)
        var editMeter = await SendJsonAsync(landlord1Token, HttpMethod.Post, "/api/meter-readings", new
        {
            contractId = contract1Id,
            year = 2026,
            month = 12,
            newElectricity = 60,
            newWater = 5
        });
        Assert.Equal(HttpStatusCode.OK, editMeter.Status);
        Assert.True(editMeter.Data.GetProperty("invoiceRecalculated").GetBoolean());
        Assert.Equal(2135000m, editMeter.Data.GetProperty("updatedInvoiceTotal").GetDecimal());

        // 7. Xác nhận Đã thu lần 1 -> 200; bấm trùng lần 2 -> 409; sửa chỉ số sau khi đã thu -> 409
        var pay1 = await SendJsonAsync(landlord1Token, HttpMethod.Patch, $"/api/invoices/{invoiceId}/pay");
        Assert.Equal(HttpStatusCode.OK, pay1.Status);
        Assert.Equal(InvoiceStatuses.Paid, pay1.Data.GetProperty("status").GetString());

        var pay2 = await SendJsonAsync(landlord1Token, HttpMethod.Patch, $"/api/invoices/{invoiceId}/pay");
        Assert.Equal(HttpStatusCode.Conflict, pay2.Status);

        var editAfterPaid = await SendJsonAsync(landlord1Token, HttpMethod.Post, "/api/meter-readings", new
        {
            contractId = contract1Id,
            year = 2026,
            month = 12,
            newElectricity = 70,
            newWater = 5
        });
        Assert.Equal(HttpStatusCode.Conflict, editAfterPaid.Status);
    }

    private AppDbContext Db() => _app.Services.CreateScope().ServiceProvider.GetRequiredService<AppDbContext>();

    private async Task<(string LandlordToken, long ContractId, string TenantToken)> GetActorAsync(int number)
    {
        // Gọi /api/health để đảm bảo AppDbSeeder chạy xong
        await _app.CreateClient().GetAsync("/api/health");

        await using var db = Db();
        var landlord = await db.Users.SingleAsync(u => u.Phone == $"090000000{number}");
        var contract = await db.TenancyContracts.SingleAsync(c => c.LandlordId == landlord.Id && c.Status == ContractStatuses.Active);
        var tenant = await db.Users.SingleAsync(u => u.Id == contract.TenantId);
        return (Token(landlord), contract.Id, Token(tenant));
    }

    private string Token(User user)
    {
        var settings = _app.Services.GetRequiredService<JwtSettings>();
        var key = settings.CreateSecurityKey(_app.Services.GetRequiredService<IHostEnvironment>());
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Role, user.Role)
        };
        if (user.Role == UserRoles.Landlord)
            claims.Add(new Claim("landlord_id", user.Id.ToString()));

        var token = new JwtSecurityToken(settings.Issuer, settings.Audience, claims,
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private async Task<(HttpStatusCode Status, JsonElement Data)> SendJsonAsync(string token, HttpMethod method, string url, object? body = null)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null)
            request.Content = JsonContent.Create(body);

        var response = await _app.CreateClient().SendAsync(request);
        var text = await response.Content.ReadAsStringAsync();
        if (string.IsNullOrWhiteSpace(text))
            return (response.StatusCode, default);

        var root = JsonDocument.Parse(text).RootElement;
        root.TryGetProperty("data", out var data);
        return (response.StatusCode, data);
    }
}