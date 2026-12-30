using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;
using RentalManagement.MobileApi.Common;
using RentalManagement.MobileApi.Data;
using RentalManagement.MobileApi.Models.Entities;
using RentalManagement.MobileApi.Rag.Services;
using RentalManagement.MobileApi.Services;

namespace RentalManagement.MobileApi.Tests;

/// <summary>Gọi API thật (đủ JWT, middleware, SQLite) cho toàn bộ vòng đời hợp đồng.</summary>
public sealed class ContractApiTests : IDisposable
{
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3, 4];

    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"contract-tests-{Guid.NewGuid():N}");
    private readonly FakeEmailSender _email = new();
    private readonly WebApplicationFactory<Program> _app;
    private string CccdFolder => Path.Combine(_folder, "cccd");

    public ContractApiTests()
    {
        Directory.CreateDirectory(_folder);
        _app = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("ConnectionStrings:DefaultConnection", $"Data Source={Path.Combine(_folder, "test.db")}");
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton(new CccdStorageService(CccdFolder));
                services.AddSingleton<IEmailSender>(_email);
                // Test hợp đồng không cần Ollama; gọi thật thì mỗi test phải chờ kết nối lỗi.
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
    public async Task Create_NewTenant_CreatesAccountOccupiesRoomAndSendsWorkingPassword()
    {
        var (status, data) = await CreateAsync(await LandlordAsync(1));

        Assert.Equal(HttpStatusCode.Created, status);
        Assert.True(data.GetProperty("isNewAccount").GetBoolean());
        Assert.True(data.GetProperty("emailSent").GetBoolean());
        Assert.Equal(JsonValueKind.Null, data.GetProperty("temporaryPassword").ValueKind);

        await using var db = Db();
        var tenant = await db.Users.SingleAsync(x => x.Phone == "0987654321");
        var contract = await db.TenancyContracts.SingleAsync(x => x.TenantId == tenant.Id);
        Assert.Equal(UserRoles.Tenant, tenant.Role);
        Assert.Equal(new DateTime(2027, 7, 1), contract.EndDate);
        var reading = await db.MeterReadings.SingleAsync(x => x.ContractId == contract.Id);
        Assert.Equal((2027, 0, 120, 120), (reading.Year, reading.Month, reading.OldElectricity, reading.NewElectricity));
        Assert.Equal(RoomStatuses.Occupied, (await db.Rooms.SingleAsync(x => x.Id == contract.RoomId)).Status);

        var password = _email.LastBody!.Split("Mật khẩu tạm: ")[1].Split('\n')[0];
        Assert.True(BCrypt.Net.BCrypt.Verify(password, tenant.PasswordHash));
        var log = await db.EmailLogs.SingleAsync();
        Assert.Equal(EmailStatuses.Sent, log.Status);
        Assert.Equal(2, Directory.GetFiles(CccdFolder).Length);
    }

    [Fact]
    public async Task Create_NewTenant_CanLogInWithTemporaryPassword()
    {
        _email.IsConfigured = false;
        var (_, data) = await CreateAsync(await LandlordAsync(1));

        var login = await ReadAsync(await SendAsync(null, HttpMethod.Post, "/api/auth/login", JsonContent.Create(new
        {
            identifier = data.GetProperty("loginPhone").GetString(), password = data.GetProperty("temporaryPassword").GetString()
        })));

        Assert.Equal(HttpStatusCode.OK, login.Status);
        Assert.True(login.Data.GetProperty("activeContract").GetBoolean());
        Assert.Equal(1, (await GetDataAsync(login.Data.GetProperty("token").GetString()!, "/api/contracts")).GetArrayLength());
    }

    [Fact]
    public async Task InitialReading_FeedsFirstMonth_ButCannotBeInvoicedForMonthBeforeMoveIn()
    {
        var landlord = await LandlordAsync(1);
        var id = (await CreateAsync(landlord)).Data.GetProperty("contractId").GetInt64();

        await PostAsync(landlord.Token, "/api/invoices/batch", new { year = 2026, month = 12 });
        await using var db = Db();
        Assert.False(await db.Invoices.AnyAsync(x => x.ContractId == id));

        var reading = await PostAsync(landlord.Token, "/api/meter-readings",
            new { contractId = id, year = 2027, month = 1, newElectricity = 150, newWater = 20 });
        Assert.Equal(HttpStatusCode.OK, reading.Status);
        Assert.Equal(120, reading.Data.GetProperty("oldElectricity").GetInt32());
        Assert.Equal(15, reading.Data.GetProperty("oldWater").GetInt32());
        Assert.Equal(120, (await GetDataAsync(landlord.Token, $"/api/contracts/{id}")).GetProperty("initialElectricity").GetInt32());
    }

    [Fact]
    public async Task Create_EmailUsedWithDifferentCase_IsRejected()
    {
        var landlord = await LandlordAsync(1);
        await using (var db = Db())
        {
            var other = await db.Users.SingleAsync(x => x.Phone == "0910000002");
            other.Email = "KHACH@TEST.VN";
            await db.SaveChangesAsync();
        }

        Assert.Equal(HttpStatusCode.Conflict, (await CreateAsync(landlord)).Status);
    }

    [Theory]
    [InlineData(true, EmailStatuses.Failed)]
    [InlineData(false, EmailStatuses.Skipped)]
    public async Task Create_WhenEmailCannotBeSent_KeepsContractAndReturnsPasswordOnce(bool configured, string expectedLog)
    {
        _email.IsConfigured = configured;
        _email.Fail = true;

        var (status, data) = await CreateAsync(await LandlordAsync(1));

        Assert.Equal(HttpStatusCode.Created, status);
        Assert.False(data.GetProperty("emailSent").GetBoolean());
        var password = data.GetProperty("temporaryPassword").GetString()!;
        await using var db = Db();
        Assert.True(BCrypt.Net.BCrypt.Verify(password, (await db.Users.SingleAsync(x => x.Phone == "0987654321")).PasswordHash));
        var log = await db.EmailLogs.SingleAsync();
        Assert.Equal(expectedLog, log.Status);
        Assert.DoesNotContain(password, $"{log.Subject}{log.Error}");
    }

    [Fact]
    public async Task Create_WhenDatabaseFailsAtLastStep_RollsBackUserRoomAndImages()
    {
        var landlord = await LandlordAsync(1);
        await using (var db = Db())
            await db.Database.ExecuteSqlRawAsync(
                "CREATE TRIGGER fail_contract BEFORE INSERT ON TenancyContracts BEGIN SELECT RAISE(ABORT, 'boom'); END;");

        var (status, _) = await CreateAsync(landlord);

        Assert.Equal(HttpStatusCode.InternalServerError, status);
        await using var check = Db();
        Assert.False(await check.Users.AnyAsync(x => x.Phone == "0987654321"));
        Assert.False(await check.TenantProfiles.AnyAsync());
        Assert.Equal(RoomStatuses.Available, (await check.Rooms.SingleAsync(x => x.Id == landlord.FreeRoomId)).Status);
        Assert.Empty(Directory.GetFiles(CccdFolder));
        Assert.Null(_email.LastBody);
    }

    [Fact]
    public async Task Create_SameRoomConcurrently_OnlyOneSucceeds()
    {
        var landlord = await LandlordAsync(1);
        var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(i =>
            CreateAsync(landlord, phone: $"098765432{i}", email: $"t{i}@test.vn", citizenId: $"07920000000{i}")));

        Assert.Equal(1, results.Count(x => x.Status == HttpStatusCode.Created));
        Assert.Equal(3, results.Count(x => x.Status == HttpStatusCode.Conflict));
        await using var db = Db();
        Assert.Equal(1, await db.TenancyContracts.CountAsync(x => x.RoomId == landlord.FreeRoomId));
        Assert.Equal(2, Directory.GetFiles(CccdFolder).Length);
    }

    [Theory]
    [InlineData("098765432", "079200000001", "a@test.vn")]
    [InlineData("0987654321", "07920000001", "a@test.vn")]
    [InlineData("0987654321", "07920000000a", "a@test.vn")]
    [InlineData("0987654321", "079200000001", "")]
    [InlineData("0987654321", "079200000001", "khong-phai-email")]
    public async Task Create_InvalidInput_Returns400(string phone, string citizenId, string email)
    {
        var (status, _) = await CreateAsync(await LandlordAsync(1), phone: phone, citizenId: citizenId, email: email);
        Assert.Equal(HttpStatusCode.BadRequest, status);
    }

    [Fact]
    public async Task Create_RejectsFileThatIsNotAnImage()
    {
        var (status, _) = await CreateAsync(await LandlordAsync(1), image: "<script>"u8.ToArray());
        Assert.Equal(HttpStatusCode.BadRequest, status);
    }

    [Fact]
    public async Task Create_RejectsRoomOfAnotherLandlord()
    {
        var other = await LandlordAsync(2);
        var (status, _) = await CreateAsync(await LandlordAsync(1), roomId: other.FreeRoomId);
        Assert.Equal(HttpStatusCode.Forbidden, status);
    }

    [Fact]
    public async Task ReturningTenant_ReusesAccount_AndOldLandlordLosesCitizenIdAccess()
    {
        var first = await LandlordAsync(1);
        var second = await LandlordAsync(2);
        var oldId = (await CreateAsync(first)).Data.GetProperty("contractId").GetInt64();

        Assert.Equal(HttpStatusCode.Conflict, (await CreateAsync(second)).Status); // còn HĐ hiệu lực ở chỗ cũ
        await PostAsync(first.Token, $"/api/contracts/{oldId}/end", new { confirmUnpaid = false });
        Assert.Equal(HttpStatusCode.Conflict, (await CreateAsync(second, citizenId: "079200000999")).Status); // sai CCCD

        var (status, data) = await CreateAsync(second);
        Assert.Equal(HttpStatusCode.Created, status);
        Assert.False(data.GetProperty("isNewAccount").GetBoolean());

        await using var db = Db();
        var tenant = await db.Users.SingleAsync(x => x.Phone == "0987654321");
        Assert.Equal(2, Directory.GetFiles(CccdFolder).Length); // ảnh cũ đã được thay
        Assert.Equal(HttpStatusCode.Forbidden, await GetStatusAsync(first.Token, $"/api/contracts/{oldId}/cccd/front"));

        // Khách chỉ thấy HĐ mới, không mở lại được HĐ cũ.
        var tenantToken = Token(tenant);
        Assert.Equal(1, (await GetDataAsync(tenantToken, "/api/contracts")).GetArrayLength());
        Assert.Equal(HttpStatusCode.Forbidden, await GetStatusAsync(tenantToken, $"/api/contracts/{oldId}"));
    }

    [Fact]
    public async Task ReturningTenant_GetsNewNameAndEmail_ButKeepsPassword()
    {
        var first = await LandlordAsync(1);
        var second = await LandlordAsync(2);
        var oldId = (await CreateAsync(first)).Data.GetProperty("contractId").GetInt64();
        await PostAsync(first.Token, $"/api/contracts/{oldId}/end", new { confirmUnpaid = false });
        string oldPasswordHash;
        await using (var before = Db())
            oldPasswordHash = (await before.Users.SingleAsync(x => x.Phone == "0987654321")).PasswordHash;

        var (status, data) = await CreateAsync(second, email: "moi@test.vn", fullName: "Nguyễn Văn Mới");

        Assert.Equal(HttpStatusCode.Created, status);
        await using var db = Db();
        var tenant = await db.Users.SingleAsync(x => x.Phone == "0987654321");
        Assert.Equal(("Nguyễn Văn Mới", "moi@test.vn", oldPasswordHash), (tenant.FullName, tenant.Email, tenant.PasswordHash));
        Assert.Equal("moi@test.vn", _email.LastRecipient);
        Assert.Contains("Nguyễn Văn Mới", _email.LastBody);

        // Chủ trọ mới thấy email mới; chủ trọ cũ chỉ thấy email đã che.
        var newId = data.GetProperty("contractId").GetInt64();
        Assert.Equal("moi@test.vn", (await GetDataAsync(second.Token, $"/api/contracts/{newId}")).GetProperty("tenantEmail").GetString());
        Assert.Equal("***@test.vn", (await GetDataAsync(first.Token, $"/api/contracts/{oldId}")).GetProperty("tenantEmail").GetString());
    }

    [Fact]
    public async Task ReturningTenant_CannotTakeEmailOfAnotherAccount()
    {
        var first = await LandlordAsync(1);
        var second = await LandlordAsync(2);
        var oldId = (await CreateAsync(first)).Data.GetProperty("contractId").GetInt64();
        await PostAsync(first.Token, $"/api/contracts/{oldId}/end", new { confirmUnpaid = false });
        await using (var before = Db())
        {
            (await before.Users.SingleAsync(x => x.Phone == "0910000002")).Email = "DaDung@Test.vn";
            await before.SaveChangesAsync();
        }

        Assert.Equal(HttpStatusCode.Conflict, (await CreateAsync(second, email: "dadung@test.vn", fullName: "Tên Khác")).Status);

        // Bị từ chối thì không thông tin nào được lưu và phòng vẫn trống.
        await using var db = Db();
        var tenant = await db.Users.SingleAsync(x => x.Phone == "0987654321");
        Assert.Equal(("Nguyễn Văn Khách", "khach@test.vn"), (tenant.FullName, tenant.Email));
        Assert.Equal(RoomStatuses.Available, (await db.Rooms.SingleAsync(x => x.Id == second.FreeRoomId)).Status);
        Assert.Equal(2, Directory.GetFiles(CccdFolder).Length);
    }

    [Fact]
    public async Task InitialReading_IsNotReplacedByReadingOfEarlierMonth()
    {
        var landlord = await LandlordAsync(1);
        var id = (await CreateAsync(landlord)).Data.GetProperty("contractId").GetInt64(); // bắt đầu 01/2027

        var reading = await PostAsync(landlord.Token, "/api/meter-readings",
            new { contractId = id, year = 2026, month = 12, newElectricity = 90, newWater = 9 });
        Assert.Equal(HttpStatusCode.OK, reading.Status);

        var detail = await GetDataAsync(landlord.Token, $"/api/contracts/{id}");
        Assert.Equal(120, detail.GetProperty("initialElectricity").GetInt32());
        Assert.Equal(15, detail.GetProperty("initialWater").GetInt32());
    }

    [Fact]
    public async Task CitizenImage_RequiresTokenAndOwnership()
    {
        var landlord = await LandlordAsync(1);
        var id = (await CreateAsync(landlord)).Data.GetProperty("contractId").GetInt64();
        var url = $"/api/contracts/{id}/cccd/front";
        await using var db = Db();
        var tenant = await db.Users.SingleAsync(x => x.Phone == "0987654321");
        var otherTenant = await db.Users.FirstAsync(x => x.Role == UserRoles.Tenant && x.Id != tenant.Id);

        Assert.Equal(HttpStatusCode.Unauthorized, await GetStatusAsync(null, url));
        Assert.Equal(HttpStatusCode.Forbidden, await GetStatusAsync((await LandlordAsync(2)).Token, url));
        Assert.Equal(HttpStatusCode.Forbidden, await GetStatusAsync(Token(otherTenant), url));
        Assert.Equal(HttpStatusCode.OK, await GetStatusAsync(Token(tenant), url));

        var response = await SendAsync(landlord.Token, HttpMethod.Get, url);
        Assert.Equal(Jpeg, await response.Content.ReadAsByteArrayAsync());
        Assert.True(response.Headers.CacheControl!.NoStore);
    }

    [Fact]
    public async Task Members_RespectCapacityAndUniqueCitizenId()
    {
        var landlord = await LandlordAsync(1); // phòng 102 chứa tối đa 3 người
        var id = (await CreateAsync(landlord)).Data.GetProperty("contractId").GetInt64();

        Assert.Equal(HttpStatusCode.Conflict, (await AddMemberAsync(landlord, id, "079200000001")).Status); // trùng người đứng tên
        var added = await AddMemberAsync(landlord, id, "079200000002");
        Assert.Equal(HttpStatusCode.Created, added.Status);
        Assert.Equal(HttpStatusCode.Conflict, (await AddMemberAsync(landlord, id, "079200000002")).Status);
        Assert.Equal(HttpStatusCode.Created, (await AddMemberAsync(landlord, id, "079200000003")).Status);

        var full = await AddMemberAsync(landlord, id, "079200000004");
        Assert.Equal(HttpStatusCode.Conflict, full.Status);
        Assert.Contains("tối đa 3 người", full.Message);

        var memberId = added.Data.GetProperty("id").GetInt64();
        var filesBefore = Directory.GetFiles(CccdFolder).Length;
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(landlord.Token, HttpMethod.Delete, $"/api/contracts/{id}/members/{memberId}")).StatusCode);
        Assert.Equal(filesBefore - 1, Directory.GetFiles(CccdFolder).Length);
        Assert.Equal(HttpStatusCode.Created, (await AddMemberAsync(landlord, id, "079200000004")).Status);

        await using var db = Db();
        var tenantToken = Token(await db.Users.SingleAsync(x => x.Phone == "0987654321"));
        var members = (await GetDataAsync(tenantToken, $"/api/contracts/{id}")).GetProperty("members");
        Assert.Equal(2, members.GetArrayLength());
        Assert.StartsWith("*********", members[0].GetProperty("citizenId").GetString());
    }

    [Fact]
    public async Task End_WarnsAboutUnpaidInvoices_ThenFreesRoomAndBlocksTenant()
    {
        var landlord = await LandlordAsync(1);
        var id = (await CreateAsync(landlord)).Data.GetProperty("contractId").GetInt64();
        await using (var db = Db())
        {
            var reading = new MeterReading { ContractId = id, Year = 2027, Month = 1 };
            db.MeterReadings.Add(reading);
            await db.SaveChangesAsync();
            db.Invoices.Add(new Invoice { ContractId = id, MeterReadingId = reading.Id, Code = "INV-202701-001", Year = 2027, Month = 1, Total = 2500000 });
            await db.SaveChangesAsync();
        }

        var warning = await PostAsync(landlord.Token, $"/api/contracts/{id}/end", new { confirmUnpaid = false });
        Assert.Equal(HttpStatusCode.Conflict, warning.Status);
        Assert.Equal(1, warning.Data.GetProperty("unpaidCount").GetInt32());
        Assert.Equal(2500000, warning.Data.GetProperty("unpaidTotal").GetDecimal());
        await using var check = Db();
        Assert.Equal(RoomStatuses.Occupied, (await check.Rooms.AsNoTracking().SingleAsync(x => x.Id == landlord.FreeRoomId)).Status);

        Assert.Equal(HttpStatusCode.OK, (await PostAsync(landlord.Token, $"/api/contracts/{id}/end", new { confirmUnpaid = true })).Status);
        Assert.Equal(RoomStatuses.Available, (await check.Rooms.AsNoTracking().SingleAsync(x => x.Id == landlord.FreeRoomId)).Status);

        var tenantToken = Token(await check.Users.SingleAsync(x => x.Phone == "0987654321"));
        Assert.Equal(HttpStatusCode.Forbidden, await GetStatusAsync(tenantToken, "/api/contracts"));
        Assert.Equal(HttpStatusCode.Conflict, (await PostAsync(landlord.Token, $"/api/contracts/{id}/extend", new { months = 6 })).Status);
        Assert.Equal(1, (await GetDataAsync(landlord.Token, "/api/contracts?status=ENDED")).GetArrayLength());
    }

    [Fact]
    public async Task Extend_AddsMonths_AndRejectsOtherLandlordAndTenant()
    {
        var landlord = await LandlordAsync(1);
        var id = (await CreateAsync(landlord)).Data.GetProperty("contractId").GetInt64();
        await using var db = Db();
        var tenant = await db.Users.SingleAsync(x => x.Phone == "0987654321");
        var url = $"/api/contracts/{id}/extend";

        Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync((await LandlordAsync(2)).Token, url, new { months = 6 })).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync(Token(tenant), url, new { months = 6 })).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(landlord.Token, url, new { months = 0 })).Status);
        Assert.Equal(HttpStatusCode.OK, (await PostAsync(landlord.Token, url, new { months = 6 })).Status);
        Assert.Equal(new DateTime(2028, 1, 1), (await db.TenancyContracts.SingleAsync(x => x.Id == id)).EndDate);
    }

    // ---------- Hỗ trợ ----------

    private record Landlord(string Token, long FreeRoomId);
    private record Result(HttpStatusCode Status, JsonElement Data, string Message);

    private AppDbContext Db() => _app.Services.CreateScope().ServiceProvider.GetRequiredService<AppDbContext>();

    private async Task<Landlord> LandlordAsync(int number)
    {
        await using var db = Db();
        var user = await db.Users.SingleAsync(x => x.Phone == $"090000000{number}");
        var hostel = await db.Hostels.SingleAsync(x => x.LandlordId == user.Id);
        var room = await db.Rooms.SingleAsync(x => x.HostelId == hostel.Id && x.Code == "102");
        return new Landlord(Token(user), room.Id);
    }

    private string Token(User user)
    {
        var settings = _app.Services.GetRequiredService<JwtSettings>();
        var key = settings.CreateSecurityKey(_app.Services.GetRequiredService<IHostEnvironment>());
        var token = new JwtSecurityToken(settings.Issuer, settings.Audience,
            [new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()), new Claim(ClaimTypes.Role, user.Role)],
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private async Task<(HttpStatusCode Status, JsonElement Data)> CreateAsync(Landlord landlord, string phone = "0987654321",
        string citizenId = "079200000001", string email = "khach@test.vn", long? roomId = null, byte[]? image = null,
        string fullName = "Nguyễn Văn Khách")
    {
        using var form = new MultipartFormDataContent
        {
            { new StringContent((roomId ?? landlord.FreeRoomId).ToString()), "roomId" },
            { new StringContent(fullName), "fullName" },
            { new StringContent(phone), "phone" },
            { new StringContent(email), "email" },
            { new StringContent(citizenId), "citizenId" },
            { new StringContent("2027-01-01"), "startDate" },
            { new StringContent("6"), "durationMonths" },
            { new StringContent("2200000"), "rent" },
            { new StringContent("2200000"), "deposit" },
            { new StringContent("120"), "initialElectricity" },
            { new StringContent("15"), "initialWater" },
            { new ByteArrayContent(image ?? Jpeg), "citizenFront", "front.jpg" },
            { new ByteArrayContent(image ?? Jpeg), "citizenBack", "back.jpg" }
        };
        var result = await ReadAsync(await SendAsync(landlord.Token, HttpMethod.Post, "/api/contracts", form));
        return (result.Status, result.Data);
    }

    private async Task<Result> AddMemberAsync(Landlord landlord, long contractId, string citizenId)
    {
        using var form = new MultipartFormDataContent
        {
            { new StringContent("Người Ở Ghép"), "fullName" },
            { new StringContent(citizenId), "citizenId" },
            { new ByteArrayContent(Jpeg), "citizenFront", "front.jpg" }
        };
        return await ReadAsync(await SendAsync(landlord.Token, HttpMethod.Post, $"/api/contracts/{contractId}/members", form));
    }

    private async Task<Result> PostAsync(string token, string url, object body) =>
        await ReadAsync(await SendAsync(token, HttpMethod.Post, url, JsonContent.Create(body)));

    private async Task<HttpStatusCode> GetStatusAsync(string? token, string url) =>
        (await SendAsync(token, HttpMethod.Get, url)).StatusCode;

    private async Task<JsonElement> GetDataAsync(string token, string url) =>
        (await ReadAsync(await SendAsync(token, HttpMethod.Get, url))).Data;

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

    private sealed class FakeEmailSender : IEmailSender
    {
        public bool IsConfigured { get; set; } = true;
        public bool Fail { get; set; }
        public string? LastBody { get; private set; }
        public string? LastRecipient { get; private set; }

        public Task SendAsync(string recipient, string subject, string body, CancellationToken cancellationToken)
        {
            if (Fail) throw new InvalidOperationException("SMTP lỗi");
            LastBody = body;
            LastRecipient = recipient;
            return Task.CompletedTask;
        }
    }
}
