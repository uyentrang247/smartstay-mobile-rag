using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using RentalManagement.MobileApi.Common;
using RentalManagement.MobileApi.Middleware;
using RentalManagement.MobileApi.Services;

namespace RentalManagement.MobileApi.Tests;

public class CoreMiddlewareTests
{
    [Theory]
    [InlineData(typeof(ArgumentException), 400)]
    [InlineData(typeof(UnauthorizedAccessException), 401)]
    [InlineData(typeof(KeyNotFoundException), 404)]
    [InlineData(typeof(InvalidOperationException), 409)]
    public async Task ApiExceptionMiddleware_MapsKnownExceptions_ToExpectedStatusCodes(Type exceptionType, int expectedStatus)
    {
        var middleware = new ApiExceptionMiddleware(
            _ => throw (Exception)Activator.CreateInstance(exceptionType, "Test error")!,
            NullLogger<ApiExceptionMiddleware>.Instance,
            new StubHostEnvironment(Environments.Production));

        var context = CreateHttpContext("/api/test");

        await middleware.InvokeAsync(context);

        Assert.Equal(expectedStatus, context.Response.StatusCode);
        var body = await ReadBodyAsync(context);
        using var doc = JsonDocument.Parse(body);
        Assert.False(doc.RootElement.GetProperty("success").GetBoolean());
        Assert.Equal(expectedStatus, doc.RootElement.GetProperty("statusCode").GetInt32());
        Assert.Equal("Test error", doc.RootElement.GetProperty("message").GetString());
    }

    [Fact]
    public async Task ApiExceptionMiddleware_HidesInternalDetails_InProduction()
    {
        var middleware = new ApiExceptionMiddleware(
            _ => throw new Exception("Sensitive SQL detail"),
            NullLogger<ApiExceptionMiddleware>.Instance,
            new StubHostEnvironment(Environments.Production));

        var context = CreateHttpContext("/api/test");

        await middleware.InvokeAsync(context);

        Assert.Equal(StatusCodes.Status500InternalServerError, context.Response.StatusCode);
        var body = await ReadBodyAsync(context);
        Assert.DoesNotContain("Sensitive SQL detail", body);
    }

    [Fact]
    public async Task ActiveContractMiddleware_BlocksTenantWithoutActiveContract_OnPrivateRoutes()
    {
        var nextCalled = false;
        var middleware = new ActiveContractMiddleware(_ =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        });

        var context = CreateHttpContext("/api/invoices", userId: 10, role: UserRoles.Tenant);

        await middleware.InvokeAsync(context, new StubActiveContractChecker(hasActive: false));

        Assert.False(nextCalled);
        Assert.Equal(StatusCodes.Status403Forbidden, context.Response.StatusCode);
        var body = await ReadBodyAsync(context);
        using var doc = JsonDocument.Parse(body);
        Assert.False(doc.RootElement.GetProperty("success").GetBoolean());
        Assert.Equal(403, doc.RootElement.GetProperty("statusCode").GetInt32());
        Assert.Contains("kết thúc", doc.RootElement.GetProperty("message").GetString() ?? string.Empty, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("/api/hostels")]
    [InlineData("/api/hostels/nearby")]
    [InlineData("/api/rooms/5")]
    [InlineData("/api/auth/me")]
    [InlineData("/api/health")]
    public async Task ActiveContractMiddleware_AllowsTenantWithoutActiveContract_OnPublicAndProfileRoutes(string path)
    {
        var nextCalled = false;
        var middleware = new ActiveContractMiddleware(_ =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        });

        var context = CreateHttpContext(path, userId: 10, role: UserRoles.Tenant);

        await middleware.InvokeAsync(context, new StubActiveContractChecker(hasActive: false));

        Assert.True(nextCalled);
        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
    }

    [Fact]
    public async Task ActiveContractMiddleware_AllowsTenantWithActiveContract_AndLandlord_OnPrivateRoutes()
    {
        var nextCalls = 0;
        var middleware = new ActiveContractMiddleware(_ =>
        {
            nextCalls++;
            return Task.CompletedTask;
        });

        var activeTenantCtx = CreateHttpContext("/api/rag/ask", userId: 10, role: UserRoles.Tenant);
        await middleware.InvokeAsync(activeTenantCtx, new StubActiveContractChecker(hasActive: true));

        var landlordCtx = CreateHttpContext("/api/rag/documents", userId: 1, role: UserRoles.Landlord);
        await middleware.InvokeAsync(landlordCtx, new StubActiveContractChecker(hasActive: false));

        Assert.Equal(2, nextCalls);
    }

    [Fact]
    public async Task SqliteActiveContractChecker_VerifiesActiveContractRowsAccurately()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"smartstay_test_{Guid.NewGuid():N}.db");
        try
        {
            var connStr = $"Data Source={dbPath};Pooling=False";
            await using (var conn = new SqliteConnection(connStr))
            {
                await conn.OpenAsync();
                await using var cmd = conn.CreateCommand();
                cmd.CommandText = """
                    CREATE TABLE TenancyContracts (
                        Id INTEGER PRIMARY KEY,
                        TenantId INTEGER NOT NULL,
                        Status TEXT NOT NULL,
                        IsDeleted INTEGER NOT NULL DEFAULT 0
                    );
                    INSERT INTO TenancyContracts (Id, TenantId, Status, IsDeleted) VALUES (1, 101, 'ACTIVE', 0);
                    INSERT INTO TenancyContracts (Id, TenantId, Status, IsDeleted) VALUES (2, 102, 'ENDED', 0);
                    INSERT INTO TenancyContracts (Id, TenantId, Status, IsDeleted) VALUES (3, 103, 'ACTIVE', 1);
                    """;
                await cmd.ExecuteNonQueryAsync();
            }

            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] = connStr
                })
                .Build();

            var checker = new SqliteActiveContractChecker(config, NullLogger<SqliteActiveContractChecker>.Instance);

            Assert.True(await checker.HasActiveContractAsync(101));
            Assert.False(await checker.HasActiveContractAsync(102));
            Assert.False(await checker.HasActiveContractAsync(103));
            Assert.False(await checker.HasActiveContractAsync(999));
        }
        finally
        {
            if (File.Exists(dbPath))
                File.Delete(dbPath);
        }
    }

    private static DefaultHttpContext CreateHttpContext(string path, long? userId = null, string? role = null)
    {
        var context = new DefaultHttpContext();
        context.Request.Path = path;
        context.Response.Body = new MemoryStream();

        if (userId.HasValue && !string.IsNullOrWhiteSpace(role))
        {
            var identity = new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, userId.Value.ToString()),
                    new Claim(ClaimTypes.Role, role)
                ],
                authenticationType: "TestAuth");
            context.User = new ClaimsPrincipal(identity);
        }

        return context;
    }

    private static async Task<string> ReadBodyAsync(HttpContext context)
    {
        context.Response.Body.Seek(0, SeekOrigin.Begin);
        using var reader = new StreamReader(context.Response.Body);
        return await reader.ReadToEndAsync();
    }

    private sealed class StubActiveContractChecker(bool hasActive) : IActiveContractChecker
    {
        public Task<bool> HasActiveContractAsync(long tenantUserId, CancellationToken cancellationToken = default) =>
            Task.FromResult(hasActive);
    }

    private sealed class StubHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "RentalManagement.MobileApi.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
