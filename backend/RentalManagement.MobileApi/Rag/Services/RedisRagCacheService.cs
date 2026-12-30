using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using RentalManagement.MobileApi.Rag.Models;
using StackExchange.Redis;

namespace RentalManagement.MobileApi.Rag.Services;

public sealed class RedisRagCacheService : IAsyncDisposable
{
    private static readonly TimeSpan Ttl = TimeSpan.FromHours(24);
    private readonly Lazy<Task<ConnectionMultiplexer?>> _connection;
    private readonly ILogger<RedisRagCacheService> _logger;

    public RedisRagCacheService(IConfiguration configuration, IOptions<RagOptions> options,
        ILogger<RedisRagCacheService> logger)
    {
        _logger = logger;
        _connection = new(() => ConnectAsync(options.Value.EnableRedisCache
            ? configuration.GetConnectionString("Redis")
            : null));
    }

    public async Task<T?> GetAsync<T>(string key, CancellationToken ct) where T : class
    {
        try
        {
            var database = await GetDatabaseAsync(ct);
            if (database is null) return null;
            var value = await database.StringGetAsync(key).WaitAsync(ct);
            return value.HasValue ? JsonSerializer.Deserialize<T>(value.ToString()) : null;
        }
        catch (Exception ex) when (ex is RedisException or JsonException or TimeoutException)
        {
            _logger.LogDebug("Redis cache read failed ({ErrorType}).", ex.GetType().Name);
            return null;
        }
    }

    public async Task SetAsync<T>(string key, T value, CancellationToken ct) where T : class
    {
        try
        {
            var database = await GetDatabaseAsync(ct);
            if (database is not null)
                await database.StringSetAsync(key, JsonSerializer.Serialize(value), Ttl).WaitAsync(ct);
        }
        catch (Exception ex) when (ex is RedisException or JsonException or TimeoutException)
        {
            _logger.LogDebug("Redis cache write failed ({ErrorType}).", ex.GetType().Name);
        }
    }

    public static string Key(string kind, long landlordId, string version, string input) =>
        $"rag:{kind}:{landlordId}:{version}:{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(input)))}";

    public async Task InvalidatePolicyVersionAsync(long landlordId, string version)
    {
        if (landlordId <= 0 || version.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-'))
            return;

        using var budget = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        try
        {
            var connection = await _connection.Value.WaitAsync(budget.Token);
            if (connection?.IsConnected != true) return;

            var database = connection.GetDatabase();
            foreach (var endpoint in connection.GetEndPoints())
            {
                var server = connection.GetServer(endpoint);
                if (!server.IsConnected || server.IsReplica || !server.Features.Scan) continue;

                foreach (var kind in new[] { "ans", "emb" })
                {
                    var pattern = $"rag:{kind}:{landlordId}:{version}:*";
                    await foreach (var key in server.KeysAsync(database.Database, pattern, pageSize: 128)
                        .WithCancellation(budget.Token))
                    {
                        await database.KeyDeleteAsync(key).WaitAsync(budget.Token);
                    }
                }
            }
        }
        catch (Exception ex) when (ex is RedisException or OperationCanceledException or TimeoutException)
        {
            _logger.LogDebug("Redis policy cache cleanup incomplete ({ErrorType}).", ex.GetType().Name);
        }
    }

    private async Task<ConnectionMultiplexer?> ConnectAsync(string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString)) return null;
        try
        {
            var settings = ConfigurationOptions.Parse(connectionString);
            settings.AbortOnConnectFail = false;
            settings.ConnectRetry = 0;
            settings.ConnectTimeout = 500;
            settings.AsyncTimeout = 500;
            settings.BacklogPolicy = BacklogPolicy.FailFast;
            return await ConnectionMultiplexer.ConnectAsync(settings);
        }
        catch (Exception ex) when (ex is RedisException or ArgumentException or TimeoutException)
        {
            _logger.LogWarning("Redis cache connection unavailable ({ErrorType}).", ex.GetType().Name);
            return null;
        }
    }

    private async Task<IDatabase?> GetDatabaseAsync(CancellationToken ct)
    {
        var connection = await _connection.Value.WaitAsync(ct);
        return connection?.IsConnected == true ? connection.GetDatabase() : null;
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection.IsValueCreated && await _connection.Value is { } connection)
            await connection.DisposeAsync();
    }
}
