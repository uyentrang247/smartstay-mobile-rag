using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using RentalManagement.MobileApi.Common;
using RentalManagement.MobileApi.Data;
using RentalManagement.MobileApi.Models.DTOs;
using RentalManagement.MobileApi.Services;

namespace RentalManagement.MobileApi.Tests;

public class AuthServiceTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"smartstay_auth_test_{Guid.NewGuid():N}.db");
    private readonly AppDbContext _db;
    private readonly AuthService _auth;

    public AuthServiceTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite($"Data Source={_dbPath};Pooling=False")
            .Options;
        _db = new AppDbContext(options);
        _auth = new AuthService(_db, new JwtSettings(), new StubEnv());
    }

    public void Dispose()
    {
        _db.Dispose();
        if (File.Exists(_dbPath))
            File.Delete(_dbPath);
    }

    [Fact]
    public async Task Login_WithSeededLandlordAndTenant_ReturnsJwtAndActiveContractFlag()
    {
        await AppDbSeeder.SeedDevelopmentAsync(_db);

        var landlordLogin = await _auth.LoginAsync(new LoginRequest
        {
            Identifier = "0900000001",
            Password = AppDbSeeder.DemoPassword
        });
        Assert.NotEmpty(landlordLogin.Token);
        Assert.Equal(UserRoles.Landlord, landlordLogin.Role);
        Assert.False(landlordLogin.ActiveContract);

        var tenantLogin = await _auth.LoginAsync(new LoginRequest
        {
            Identifier = "tenant1@example.invalid",
            Password = AppDbSeeder.DemoPassword
        });
        Assert.NotEmpty(tenantLogin.Token);
        Assert.Equal(UserRoles.Tenant, tenantLogin.Role);
        Assert.True(tenantLogin.ActiveContract);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            _auth.LoginAsync(new LoginRequest { Identifier = "0900000001", Password = "wrong-password" }));
    }

    [Fact]
    public async Task ChangePassword_AndUpdateProfile_PersistCorrectly()
    {
        await AppDbSeeder.SeedDevelopmentAsync(_db);
        var login = await _auth.LoginAsync(new LoginRequest
        {
            Identifier = "0910000001",
            Password = AppDbSeeder.DemoPassword
        });

        var updated = await _auth.UpdateProfileAsync(login.User.Id, new UpdateProfileRequest
        {
            FullName = "Nguyễn Văn An",
            Email = "an.tenant@example.invalid"
        });
        Assert.Equal("Nguyễn Văn An", updated.FullName);

        await _auth.ChangePasswordAsync(login.User.Id, new ChangePasswordRequest
        {
            CurrentPassword = AppDbSeeder.DemoPassword,
            NewPassword = "NewPassword123"
        });

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            _auth.LoginAsync(new LoginRequest { Identifier = "0910000001", Password = AppDbSeeder.DemoPassword }));

        var relogin = await _auth.LoginAsync(new LoginRequest
        {
            Identifier = "an.tenant@example.invalid",
            Password = "NewPassword123"
        });
        Assert.NotEmpty(relogin.Token);
    }

    private sealed class StubEnv : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "RentalManagement.MobileApi.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
