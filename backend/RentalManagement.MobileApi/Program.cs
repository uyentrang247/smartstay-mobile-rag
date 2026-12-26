using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Microsoft.EntityFrameworkCore;
using RentalManagement.MobileApi.Data;
using RentalManagement.MobileApi.Common;
using RentalManagement.MobileApi.Middleware;
using RentalManagement.MobileApi.Rag.Data;
using RentalManagement.MobileApi.Rag.Models;
using RentalManagement.MobileApi.Rag.Services;
using RentalManagement.MobileApi.Services;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlite(
    builder.Configuration.GetConnectionString("DefaultConnection") ?? "Data Source=rental_mobile.db"));

var jwtSettings = builder.Configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>() ?? new JwtSettings();
builder.Services.Configure<JwtSettings>(builder.Configuration.GetSection(JwtSettings.SectionName));
builder.Services.AddSingleton(jwtSettings);

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    });

builder.Services.AddCors(options =>
{
    options.AddPolicy("MobileClients", policy =>
        policy.AllowAnyOrigin()
              .AllowAnyHeader()
              .AllowAnyMethod());
});

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtSettings.Issuer,
            ValidAudience = jwtSettings.Audience,
            IssuerSigningKey = jwtSettings.CreateSecurityKey(builder.Environment),
            ClockSkew = TimeSpan.FromMinutes(1)
        };
    });

builder.Services.AddAuthorization();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<IActiveContractChecker, SqliteActiveContractChecker>();
builder.Services.AddScoped<IFileStorageService, FileStorageService>();
builder.Services.AddScoped<HostelService>();
builder.Services.AddScoped<RoomService>();
builder.Services.Configure<RagOptions>(builder.Configuration.GetSection(RagOptions.SectionName));
builder.Services.Configure<OllamaOptions>(builder.Configuration.GetSection(OllamaOptions.SectionName));
builder.Services.Configure<NvidiaOptions>(builder.Configuration.GetSection(NvidiaOptions.SectionName));
builder.Services.Configure<GeminiOptions>(builder.Configuration.GetSection(GeminiOptions.SectionName));
builder.Services.Configure<LlmOptions>(builder.Configuration.GetSection(LlmOptions.SectionName));
builder.Services.AddSingleton<RagVectorStore>();
builder.Services.AddSingleton<RagResponseCache>();
builder.Services.AddSingleton<RedisRagCacheService>();
builder.Services.AddSingleton<DocumentExtractor>();
builder.Services.AddSingleton<TextChunker>();
builder.Services.AddSingleton<QueryRouter>();
builder.Services.AddSingleton<AnswerVerifier>();
builder.Services.AddHttpClient<AgenticChunker>((sp, client) =>
{
    var ollama = builder.Configuration.GetSection(OllamaOptions.SectionName).Get<OllamaOptions>() ?? new OllamaOptions();
    client.Timeout = TimeSpan.FromSeconds(Math.Clamp(ollama.TimeoutSeconds, 10, 300));
});
builder.Services.AddHttpClient<NvidiaLlmClient>((sp, client) =>
{
    var nvidia = builder.Configuration.GetSection(NvidiaOptions.SectionName).Get<NvidiaOptions>() ?? new NvidiaOptions();
    client.Timeout = TimeSpan.FromSeconds(Math.Clamp(nvidia.TimeoutSeconds, 5, 120));
});
builder.Services.AddHttpClient<GeminiLlmClient>((sp, client) =>
{
    var gemini = builder.Configuration.GetSection(GeminiOptions.SectionName).Get<GeminiOptions>() ?? new GeminiOptions();
    client.Timeout = TimeSpan.FromSeconds(Math.Clamp(gemini.TimeoutSeconds, 5, 120));
});
builder.Services.AddHttpClient<OllamaLlmClient>((sp, client) =>
{
    var ollama = builder.Configuration.GetSection(OllamaOptions.SectionName).Get<OllamaOptions>() ?? new OllamaOptions();
    client.Timeout = TimeSpan.FromSeconds(Math.Clamp(ollama.TimeoutSeconds, 10, 300));
});
builder.Services.AddScoped<ILlmGenerator, CompositeLlmClient>();
builder.Services.AddScoped<DocumentIngestionService>();
builder.Services.AddScoped<HybridRetriever>();
builder.Services.AddScoped<RagAskService>();
builder.Services.AddScoped<RagEvaluationService>();
builder.Services.AddScoped<NotificationService>();
builder.Services.AddSingleton<CccdStorageService>();
builder.Services.AddSingleton<IEmailSender, SmtpEmailSender>();
builder.Services.AddScoped<EmailService>();
builder.Services.AddScoped<ContractService>();
builder.Services.AddSingleton<MaintenanceImageStorage>();
builder.Services.AddScoped<MaintenanceService>();
builder.Services.AddScoped<MeterService>();
builder.Services.AddSingleton<VietQrService>();
builder.Services.AddScoped<InvoiceService>();
builder.Services.AddHttpClient<RerankerService>();
builder.Services.AddHttpClient<IEmbeddingClient, OllamaEmbeddingClient>((sp, client) =>
{
    var ollama = builder.Configuration.GetSection(OllamaOptions.SectionName).Get<OllamaOptions>() ?? new OllamaOptions();
    client.Timeout = TimeSpan.FromSeconds(Math.Clamp(ollama.TimeoutSeconds, 10, 300));
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "SmartStay Mobile API",
        Version = "v1",
        Description = "ASP.NET Core 8 Monolith API for SmartStay Mobile App with Hybrid RAG"
    });

    var bearerScheme = new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Nhập JWT token (không cần gõ tiền tố Bearer).",
        Reference = new OpenApiReference
        {
            Type = ReferenceType.SecurityScheme,
            Id = JwtBearerDefaults.AuthenticationScheme
        }
    };

    options.AddSecurityDefinition(JwtBearerDefaults.AuthenticationScheme, bearerScheme);
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        { bearerScheme, Array.Empty<string>() }
    });
});

var app = builder.Build();
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await AppDbSeeder.SeedDevelopmentAsync(db);
    var ingestion = scope.ServiceProvider.GetRequiredService<DocumentIngestionService>();
    await ingestion.SeedSamplePoliciesIfEmptyAsync(db);
}

app.UseMiddleware<ApiExceptionMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseStaticFiles();
app.UseCors("MobileClients");
app.UseAuthentication();
app.UseMiddleware<ActiveContractMiddleware>();
app.UseAuthorization();

app.MapControllers();

app.Run();

public partial class Program { }
