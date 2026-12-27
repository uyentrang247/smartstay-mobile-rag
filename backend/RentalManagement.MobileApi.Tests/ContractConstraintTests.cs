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
using RentalManagement.MobileApi.Rag.Services;
using RentalManagement.MobileApi.Services;

namespace RentalManagement.MobileApi.Tests;

/// <summary>Các ràng buộc hợp đồng, người ở ghép và ảnh CCCD chưa có trong ContractApiTests.</summary>
public sealed class ContractConstraintTests : IDisposable
{
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3, 4];

    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"constraint-tests-{Guid.NewGuid():N}");
    private readonly WebApplicationFactory<Program> _app;
    private string CccdFolder => Path.Combine(_folder, "cccd");

    public ContractConstraintTests()
    {
        Directory.CreateDirectory(_folder);
        _app = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("ConnectionStrings:DefaultConnection", $"Data Source={Path.Combine(_folder, "test.db")}");
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton(new CccdStorageService(CccdFolder));
                services.AddSingleton<IEmailSender, NoEmail>();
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

    [Theory]
    [InlineData("fullName", "12345")]
    [InlineData("fullName", "A")]
    [InlineData("fullName", "<b>An</b>")]
    [InlineData("phone", "1987654321")]
    [InlineData("phone", "09876543210")]
    [InlineData("phone", "09876 4321")]
    [InlineData("email", "khach@gmail")]
    [InlineData("citizenId", "0792000000011")]
    [InlineData("durationMonths", "0")]
    [InlineData("durationMonths", "61")]
    [InlineData("rent", "0")]
    [InlineData("rent", "-1")]
    [InlineData("deposit", "-1")]
    [InlineData("initialElectricity", "-1")]
    [InlineData("initialWater", "-1")]
    [InlineData("startDate", "")]
    public async Task Create_InvalidField_Returns400_AndSavesNothing(string field, string value)
    {
        var result = await CreateAsync(await LoginAsync("0900000001"), new() { [field] = value });

        Assert.Equal(HttpStatusCode.BadRequest, result.Status);
        await AssertNothingSavedAsync();
    }

    [Fact]
    public async Task Create_ImageMissingOrOver5Mb_Returns400_AndSavesNothing()
    {
        var landlord = await LoginAsync("0900000001");
        var big = new byte[CccdStorageService.MaxFileSize + 1];
        Jpeg.CopyTo(big, 0);

        Assert.Equal(HttpStatusCode.BadRequest, (await CreateAsync(landlord, back: [])).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await CreateAsync(landlord, skipBack: true)).Status);
        var tooBig = await CreateAsync(landlord, back: big);
        Assert.Equal(HttpStatusCode.BadRequest, tooBig.Status);
        Assert.Contains("5MB", tooBig.Message);
        await AssertNothingSavedAsync();
    }

    [Fact]
    public async Task Create_IsForLandlordsOnly()
    {
        Assert.Equal(HttpStatusCode.Forbidden, (await CreateAsync(await LoginAsync("0910000001"), roomId: 2)).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await CreateAsync(null, roomId: 2)).Status);
    }

    [Fact]
    public async Task Create_RejectsOccupiedAndMaintenanceRooms()
    {
        var landlord = await LoginAsync("0900000001");
        var free = await FreeRoomAsync(landlord);
        await using var db = Db();
        var occupied = await db.Rooms.Where(x => x.Status == RoomStatuses.Occupied).OrderBy(x => x.Id).Select(x => x.Id).FirstAsync();
        Assert.Equal(HttpStatusCode.Conflict, (await CreateAsync(landlord, roomId: occupied)).Status);

        await db.Rooms.Where(x => x.Id == free).ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, RoomStatuses.Maintenance));
        Assert.Equal(HttpStatusCode.Conflict, (await CreateAsync(landlord, roomId: free)).Status);
        await AssertNothingSavedAsync();
    }

    [Theory]
    [InlineData("0900000002")] // SĐT của một chủ trọ
    [InlineData("0910000002")] // khách đang có HĐ hiệu lực ở nơi khác
    public async Task Create_RejectsPhoneThatCannotSign(string phone) =>
        Assert.Equal(HttpStatusCode.Conflict,
            (await CreateAsync(await LoginAsync("0900000001"), new() { ["phone"] = phone })).Status);

    [Fact]
    public async Task Create_SameCitizenIdWithAnotherPhone_IsRejectedWhileContractIsActive()
    {
        var first = await LoginAsync("0900000001");
        var second = await LoginAsync("0900000002");
        var id = (await CreateAsync(first)).Data.GetProperty("contractId").GetInt64();
        Dictionary<string, string> newPhone = new() { ["phone"] = "0987000000", ["email"] = "khac@test.vn" };

        Assert.Equal(HttpStatusCode.Conflict, (await CreateAsync(second, newPhone)).Status);

        // HĐ cũ kết thúc thì người đó được thuê lại, kể cả khi đã đổi SĐT.
        await PostAsync(first, $"/api/contracts/{id}/end", new { confirmUnpaid = false });
        Assert.Equal(HttpStatusCode.Created, (await CreateAsync(second, newPhone)).Status);
    }

    [Fact]
    public async Task OtherLandlordAndTenant_CannotTouchContract()
    {
        var landlord = await LoginAsync("0900000001");
        var id = (await CreateAsync(landlord)).Data.GetProperty("contractId").GetInt64();
        var member = (await AddMemberAsync(landlord, id, "079200000002")).Data.GetProperty("id").GetInt64();
        var image = $"/api/contracts/{id}/members/{member}/cccd/front";

        Assert.Equal(HttpStatusCode.OK, (await SendAsync(landlord, HttpMethod.Get, image)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(null, HttpMethod.Get, image)).StatusCode);
        foreach (var token in new[] { await LoginAsync("0900000002"), await LoginAsync("0910000002") })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(token, HttpMethod.Get, image)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(token, HttpMethod.Get, $"/api/contracts/{id}")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync(token, $"/api/contracts/{id}/end", new { confirmUnpaid = true })).Status);
            Assert.Equal(HttpStatusCode.Forbidden, (await AddMemberAsync(token, id, "079200000003")).Status);
            Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(token, HttpMethod.Delete, $"/api/contracts/{id}/members/{member}")).StatusCode);
        }
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(landlord, HttpMethod.Get, "/api/contracts/99999")).StatusCode);
    }

    [Fact]
    public async Task CitizenImages_AreNotReachableByStaticUrl()
    {
        var landlord = await LoginAsync("0900000001");
        await CreateAsync(landlord);
        var name = Path.GetFileName(Directory.GetFiles(CccdFolder)[0]);

        foreach (var url in new[] { $"/Storage/cccd/{name}", $"/cccd/{name}", $"/uploads/cccd/{name}", $"/uploads/../Storage/cccd/{name}" })
            Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(landlord, HttpMethod.Get, url)).StatusCode);
        var webRoot = _app.Services.GetRequiredService<IWebHostEnvironment>().WebRootPath;
        Assert.DoesNotContain(webRoot, new CccdStorageService(_app.Services.GetRequiredService<IWebHostEnvironment>()).Root);
    }

    [Fact]
    public async Task EndedContract_CannotBeChangedAgain()
    {
        var landlord = await LoginAsync("0900000001");
        var id = (await CreateAsync(landlord)).Data.GetProperty("contractId").GetInt64();
        var member = (await AddMemberAsync(landlord, id, "079200000002")).Data.GetProperty("id").GetInt64();
        Assert.Equal(HttpStatusCode.OK, (await PostAsync(landlord, $"/api/contracts/{id}/end", new { confirmUnpaid = false })).Status);

        Assert.Equal(HttpStatusCode.Conflict, (await PostAsync(landlord, $"/api/contracts/{id}/end", new { confirmUnpaid = true })).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await AddMemberAsync(landlord, id, "079200000003")).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(landlord, HttpMethod.Delete, $"/api/contracts/{id}/members/{member}")).StatusCode);
    }

    [Fact]
    public async Task AddMembersAtTheSameTime_NeverExceedsCapacity()
    {
        var landlord = await LoginAsync("0900000001"); // phòng 102 chứa 3 người, khách đứng tên đã là 1
        var id = (await CreateAsync(landlord)).Data.GetProperty("contractId").GetInt64();

        var results = await Task.WhenAll(Enumerable.Range(1, 5).Select(i => AddMemberAsync(landlord, id, $"07920000010{i}")));

        Assert.Equal(2, results.Count(x => x.Status == HttpStatusCode.Created));
        Assert.Equal(3, results.Count(x => x.Status == HttpStatusCode.Conflict));
        await using var db = Db();
        Assert.Equal(2, await db.ContractMembers.CountAsync(x => x.ContractId == id && !x.IsDeleted));
        // Người ở ghép không được cấp tài khoản.
        Assert.Equal(4, await db.Users.CountAsync(x => x.Role == UserRoles.Tenant));
    }

    // ---------- Hỗ trợ ----------

    private record Result(HttpStatusCode Status, JsonElement Data, string Message);

    private AppDbContext Db() => _app.Services.CreateScope().ServiceProvider.GetRequiredService<AppDbContext>();

    private async Task AssertNothingSavedAsync()
    {
        await using var db = Db();
        Assert.Equal(3, await db.TenancyContracts.CountAsync());
        Assert.Equal(6, await db.Users.CountAsync());
        Assert.True(!Directory.Exists(CccdFolder) || Directory.GetFiles(CccdFolder).Length == 0);
    }

    private async Task<string> LoginAsync(string phone) =>
        (await PostAsync(null, "/api/auth/login", new { identifier = phone, password = AppDbSeeder.DemoPassword }))
        .Data.GetProperty("token").GetString()!;

    private async Task<long> FreeRoomAsync(string token) =>
        (await ReadAsync(await SendAsync(token, HttpMethod.Get, "/api/contracts/available-rooms"))).Data[0].GetProperty("id").GetInt64();

    private async Task<Result> CreateAsync(string? token, Dictionary<string, string>? changes = null, long? roomId = null,
        byte[]? back = null, bool skipBack = false)
    {
        var fields = new Dictionary<string, string>
        {
            ["roomId"] = (roomId ?? await FreeRoomAsync(token!)).ToString(),
            ["fullName"] = "Nguyễn Văn Khách", ["phone"] = "0987654321", ["email"] = "khach@test.vn", ["citizenId"] = "079200000001",
            ["startDate"] = DateTime.Today.ToString("yyyy-MM-dd"), ["durationMonths"] = "6", ["rent"] = "2200000",
            ["deposit"] = "2200000", ["initialElectricity"] = "120", ["initialWater"] = "15"
        };
        foreach (var (key, value) in changes ?? []) fields[key] = value;

        using var form = new MultipartFormDataContent();
        foreach (var (key, value) in fields) form.Add(new StringContent(value), key);
        form.Add(new ByteArrayContent(Jpeg), "citizenFront", "front.jpg");
        if (!skipBack) form.Add(new ByteArrayContent(back ?? Jpeg), "citizenBack", "back.jpg");
        return await ReadAsync(await SendAsync(token, HttpMethod.Post, "/api/contracts", form));
    }

    private async Task<Result> AddMemberAsync(string token, long contractId, string citizenId)
    {
        using var form = new MultipartFormDataContent
        {
            { new StringContent("Người Ở Ghép"), "fullName" },
            { new StringContent(citizenId), "citizenId" },
            { new ByteArrayContent(Jpeg), "citizenFront", "front.jpg" }
        };
        return await ReadAsync(await SendAsync(token, HttpMethod.Post, $"/api/contracts/{contractId}/members", form));
    }

    private async Task<Result> PostAsync(string? token, string url, object body) =>
        await ReadAsync(await SendAsync(token, HttpMethod.Post, url, JsonContent.Create(body)));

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

    private sealed class NoEmail : IEmailSender
    {
        public bool IsConfigured => false;
        public Task SendAsync(string recipient, string subject, string body, CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class OfflineEmbedding : IEmbeddingClient
    {
        public string ModelName => "offline";
        public Task<float[]?> EmbedAsync(string text, CancellationToken cancellationToken = default) => Task.FromResult<float[]?>(null);
        public Task<IReadOnlyList<float[]?>> EmbedBatchAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<float[]?>>(new float[]?[texts.Count]);
    }
}
