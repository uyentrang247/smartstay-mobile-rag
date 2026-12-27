using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RentalManagement.MobileApi.Common;
using RentalManagement.MobileApi.Data;
using RentalManagement.MobileApi.Models.Entities;
using RentalManagement.MobileApi.Rag.Services;
using RentalManagement.MobileApi.Services;

namespace RentalManagement.MobileApi.Tests;

/// <summary>Gọi API thật, đăng nhập bằng tài khoản mẫu (khách N thuê phòng 101 của chủ trọ N).</summary>
public sealed class MaintenanceApiTests : IDisposable
{
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3, 4];

    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"maintenance-tests-{Guid.NewGuid():N}");
    private readonly WebApplicationFactory<Program> _app;
    private string ImageFolder => Path.Combine(_folder, "images");
    private int SavedImages => Directory.Exists(ImageFolder) ? Directory.GetFiles(ImageFolder).Length : 0;

    public MaintenanceApiTests()
    {
        Directory.CreateDirectory(_folder);
        _app = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("ConnectionStrings:DefaultConnection", $"Data Source={Path.Combine(_folder, "test.db")}");
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton(new MaintenanceImageStorage(ImageFolder));
                services.AddSingleton(new CccdStorageService(Path.Combine(_folder, "cccd")));
                services.AddSingleton<IEmbeddingClient, OfflineEmbedding>();
            });
        });
    }

    public void Dispose()
    {
        _app.Dispose();
        SqliteConnection.ClearAllPools();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task FullFlow_CreateAcceptComplete_NotifiesTheOtherSideEachTime()
    {
        var tenant = await LoginAsync("0910000001");
        var landlord = await LoginAsync("0900000001");

        var created = await CreateAsync(tenant, images: 3);
        Assert.Equal(HttpStatusCode.Created, created.Status);
        var id = created.Data.GetProperty("id").GetInt64();
        Assert.Equal(1, await UnreadAsync(landlord));
        Assert.Equal(0, await UnreadAsync(tenant));

        var detail = (await GetAsync(landlord, $"/api/maintenance-tickets/{id}")).Data;
        Assert.Equal("101", detail.GetProperty("roomCode").GetString());
        Assert.Equal("PENDING", detail.GetProperty("status").GetString());
        Assert.Equal(3, detail.GetProperty("imageIds").GetArrayLength());
        Assert.EndsWith("Z", detail.GetProperty("createdAt").GetString());

        Assert.Equal(HttpStatusCode.Conflict, (await PostAsync(landlord, id, "complete", new { note = "Đã thay bóng" })).Status);
        Assert.Equal(HttpStatusCode.OK, (await PostAsync(landlord, id, "accept")).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await PostAsync(landlord, id, "accept")).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await PostAsync(tenant, id, "cancel")).Status);
        Assert.Equal(1, await UnreadAsync(tenant));

        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(landlord, id, "complete", new { note = " " })).Status);
        Assert.Equal(HttpStatusCode.OK, (await PostAsync(landlord, id, "complete", new { note = "Đã thay bóng" })).Status);
        Assert.Equal(2, await UnreadAsync(tenant));
        Assert.Equal("Đã thay bóng", (await GetAsync(tenant, $"/api/maintenance-tickets/{id}")).Data.GetProperty("resolutionNote").GetString());

        var notification = (await GetAsync(tenant, "/api/notifications")).Data[0];
        Assert.Equal("MAINTENANCE", notification.GetProperty("targetType").GetString());
        Assert.Equal(id, notification.GetProperty("targetId").GetInt64());
    }

    [Fact]
    public async Task Cancel_OnlyWhilePending_AndTellsLandlord()
    {
        var tenant = await LoginAsync("0910000001");
        var landlord = await LoginAsync("0900000001");
        var id = (await CreateAsync(tenant)).Data.GetProperty("id").GetInt64();

        Assert.Equal(HttpStatusCode.OK, (await PostAsync(tenant, id, "cancel")).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await PostAsync(tenant, id, "cancel")).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await PostAsync(landlord, id, "accept")).Status);
        Assert.Equal(2, await UnreadAsync(landlord));
        Assert.Equal(1, (await GetAsync(landlord, "/api/maintenance-tickets?status=CANCELLED")).Data.GetArrayLength());
        Assert.Equal(0, (await GetAsync(landlord, "/api/maintenance-tickets?status=PENDING")).Data.GetArrayLength());
        Assert.Equal(HttpStatusCode.BadRequest, (await GetAsync(landlord, "/api/maintenance-tickets?status=ABC")).Status);
    }

    [Fact]
    public async Task AcceptAndCancelAtTheSameTime_OnlyOneWins()
    {
        var tenant = await LoginAsync("0910000001");
        var landlord = await LoginAsync("0900000001");
        var id = (await CreateAsync(tenant)).Data.GetProperty("id").GetInt64();

        var results = await Task.WhenAll(PostAsync(tenant, id, "cancel"), PostAsync(landlord, id, "accept"));

        Assert.Single(results, x => x.Status == HttpStatusCode.OK);
        Assert.Single(results, x => x.Status == HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Create_RejectsInvalidInput_AndLeavesNoFiles()
    {
        var tenant = await LoginAsync("0910000001");

        Assert.Equal(HttpStatusCode.BadRequest, (await CreateAsync(tenant, category: "ABC")).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await CreateAsync(tenant, description: "   a ")).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await CreateAsync(tenant, description: new string('a', 1001))).Status);
        var tooMany = await CreateAsync(tenant, images: 4);
        Assert.Equal(HttpStatusCode.BadRequest, tooMany.Status);
        Assert.Contains("tối đa 3 ảnh", tooMany.Message);
        // Ảnh đầu hợp lệ, ảnh sau không phải ảnh hoặc quá 5MB: ảnh đầu cũng phải được dọn.
        Assert.Equal(HttpStatusCode.BadRequest, (await CreateAsync(tenant, images: 1, extra: "<script>"u8.ToArray())).Status);
        var big = new byte[5 * 1024 * 1024 + 1];
        Jpeg.CopyTo(big, 0);
        Assert.Equal(HttpStatusCode.BadRequest, (await CreateAsync(tenant, images: 1, extra: big)).Status);

        Assert.Equal(0, SavedImages);
        await using var db = Db();
        Assert.False(await db.MaintenanceTickets.AnyAsync());
    }

    [Fact]
    public async Task Access_IsLimitedToOwnTenantAndOwnLandlord()
    {
        var tenant = await LoginAsync("0910000001");
        var id = (await CreateAsync(tenant, images: 1)).Data.GetProperty("id").GetInt64();
        var url = $"/api/maintenance-tickets/{id}";
        var image = $"{url}/images/{(await GetAsync(tenant, url)).Data.GetProperty("imageIds")[0].GetInt64()}";

        Assert.Equal(HttpStatusCode.OK, (await SendAsync(tenant, HttpMethod.Get, image)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(await LoginAsync("0900000001"), HttpMethod.Get, image)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(null, HttpMethod.Get, image)).StatusCode);
        foreach (var phone in new[] { "0900000002", "0910000002" })
        {
            var other = await LoginAsync(phone);
            Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(other, HttpMethod.Get, image)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(other, HttpMethod.Get, url)).StatusCode);
            Assert.Equal(0, (await GetAsync(other, "/api/maintenance-tickets")).Data.GetArrayLength());
        }
        Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync(await LoginAsync("0900000002"), id, "accept")).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync(await LoginAsync("0910000002"), id, "cancel")).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync(tenant, id, "accept")).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await CreateAsync(await LoginAsync("0900000001"))).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await GetAsync(tenant, "/api/maintenance-tickets/999")).Status);
    }

    [Fact]
    public async Task AfterContractEnds_TenantLosesAccess_AndNewContractShowsNothingOld()
    {
        var tenant = await LoginAsync("0910000001");
        var landlord = await LoginAsync("0900000001");
        var id = (await CreateAsync(tenant)).Data.GetProperty("id").GetInt64();
        await PostAsync(landlord, id, "accept");
        Assert.Equal(1, await UnreadAsync(tenant));

        long oldContractId, tenantId;
        await using (var db = Db())
        {
            var contract = await db.TenancyContracts.SingleAsync(x => x.TenantId == db.Users.Single(u => u.Phone == "0910000001").Id);
            (oldContractId, tenantId) = (contract.Id, contract.TenantId);
        }
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(landlord, HttpMethod.Post, $"/api/contracts/{oldContractId}/end",
            JsonContent.Create(new { confirmUnpaid = false }))).StatusCode);

        foreach (var path in new[] { "maintenance-tickets", "contracts", "invoices", "notifications", "rag/history" })
            Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(tenant, HttpMethod.Get, $"/api/{path}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await CreateAsync(tenant)).Status);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(tenant, HttpMethod.Get, "/api/auth/me")).StatusCode);

        // Chủ trọ vẫn xử lý nốt phiếu cũ, nhưng khách không nhận thông báo về phòng cũ.
        Assert.Equal(HttpStatusCode.OK, (await PostAsync(landlord, id, "complete", new { note = "Đã sửa xong" })).Status);

        // Ký lại bằng SĐT cũ với chủ trọ khác: vẫn token cũ, chỉ thấy dữ liệu của HĐ mới.
        var landlord2 = await LoginAsync("0900000002");
        Assert.Equal(HttpStatusCode.Created, (await SignAgainAsync(landlord2)).StatusCode);
        Assert.Equal(0, await UnreadAsync(tenant));
        Assert.Equal(0, (await GetAsync(tenant, "/api/notifications")).Data.GetArrayLength());
        Assert.Equal(0, (await GetAsync(tenant, "/api/maintenance-tickets")).Data.GetArrayLength());
        Assert.Equal(HttpStatusCode.Forbidden, (await GetAsync(tenant, $"/api/maintenance-tickets/{id}")).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await GetAsync(tenant, $"/api/contracts/{oldContractId}")).Status);
        Assert.Equal(1, (await GetAsync(tenant, "/api/contracts")).Data.GetArrayLength());

        // Phiếu mới phải vào đúng chủ trọ mới.
        Assert.Equal(HttpStatusCode.Created, (await CreateAsync(tenant)).Status);
        Assert.Equal(1, (await GetAsync(landlord2, "/api/maintenance-tickets")).Data.GetArrayLength());
        Assert.Equal(1, (await GetAsync(landlord, "/api/maintenance-tickets")).Data.GetArrayLength());
    }

    [Theory]
    [InlineData("0001-01-01")]
    [InlineData("2200-01-01")]
    public async Task CreateContract_RejectsUnreasonableStartDate(string startDate) =>
        Assert.Equal(HttpStatusCode.BadRequest, (await SignAgainAsync(await LoginAsync("0900000002"), startDate)).StatusCode);

    // ---------- Hỗ trợ ----------

    private record Result(HttpStatusCode Status, JsonElement Data, string Message);

    private AppDbContext Db() => _app.Services.CreateScope().ServiceProvider.GetRequiredService<AppDbContext>();

    private async Task<string> LoginAsync(string phone)
    {
        var response = await SendAsync(null, HttpMethod.Post, "/api/auth/login",
            JsonContent.Create(new { identifier = phone, password = AppDbSeeder.DemoPassword }));
        return (await ReadAsync(response)).Data.GetProperty("token").GetString()!;
    }

    private async Task<Result> CreateAsync(string token, string category = "ELECTRIC", string description = "Bóng đèn bị cháy",
        int images = 0, byte[]? extra = null)
    {
        using var form = new MultipartFormDataContent
        {
            { new StringContent(category), "category" },
            { new StringContent(description), "description" }
        };
        for (var i = 0; i < images; i++) form.Add(new ByteArrayContent(Jpeg), "images", $"{i}.jpg");
        if (extra is not null) form.Add(new ByteArrayContent(extra), "images", "extra.jpg");
        return await ReadAsync(await SendAsync(token, HttpMethod.Post, "/api/maintenance-tickets", form));
    }

    private async Task<HttpResponseMessage> SignAgainAsync(string landlordToken, string? startDate = null)
    {
        var roomId = (await GetAsync(landlordToken, "/api/contracts/available-rooms")).Data[0].GetProperty("id").GetInt64();
        using var form = new MultipartFormDataContent
        {
            { new StringContent(roomId.ToString()), "roomId" },
            { new StringContent("Khách Thuê Một"), "fullName" },
            { new StringContent("0910000001"), "phone" },
            { new StringContent("tenant1@example.invalid"), "email" },
            { new StringContent("079200000001"), "citizenId" },
            { new StringContent(startDate ?? DateTime.Today.ToString("yyyy-MM-dd")), "startDate" },
            { new StringContent("6"), "durationMonths" },
            { new StringContent("2200000"), "rent" },
            { new ByteArrayContent(Jpeg), "citizenFront", "front.jpg" },
            { new ByteArrayContent(Jpeg), "citizenBack", "back.jpg" }
        };
        return await SendAsync(landlordToken, HttpMethod.Post, "/api/contracts", form);
    }

    private async Task<int> UnreadAsync(string token) =>
        (await GetAsync(token, "/api/notifications/unread-count")).Data.GetProperty("count").GetInt32();

    private async Task<Result> GetAsync(string token, string url) => await ReadAsync(await SendAsync(token, HttpMethod.Get, url));

    private async Task<Result> PostAsync(string token, long id, string action, object? body = null) =>
        await ReadAsync(await SendAsync(token, HttpMethod.Post, $"/api/maintenance-tickets/{id}/{action}",
            body is null ? null : JsonContent.Create(body)));

    private async Task<HttpResponseMessage> SendAsync(string? token, HttpMethod method, string url, HttpContent? content = null)
    {
        var request = new HttpRequestMessage(method, url) { Content = content };
        if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await _app.CreateClient().SendAsync(request);
    }

    private static async Task<Result> ReadAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        if (string.IsNullOrEmpty(text)) return new Result(response.StatusCode, default, "");
        var root = JsonDocument.Parse(text).RootElement;
        root.TryGetProperty("data", out var data);
        return new Result(response.StatusCode, data, root.TryGetProperty("message", out var m) ? m.GetString() ?? "" : "");
    }

    private sealed class OfflineEmbedding : IEmbeddingClient
    {
        public string ModelName => "offline";
        public Task<float[]?> EmbedAsync(string text, CancellationToken cancellationToken = default) => Task.FromResult<float[]?>(null);
        public Task<IReadOnlyList<float[]?>> EmbedBatchAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<float[]?>>(new float[]?[texts.Count]);
    }
}
