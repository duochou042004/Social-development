using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using FluentValidation;
using Microsoft.AspNetCore.SignalR;
using Serilog;
using Serilog.Events;
using StackExchange.Redis;
using MessagingApp.Api.Data;
using MessagingApp.Api.Configuration;
using MessagingApp.Api.Services;
using MessagingApp.Api.HealthChecks;
using MessagingApp.Api.Hubs;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Serializers;
using WebPush;

if (args.Contains("--generate-vapid-keys", StringComparer.Ordinal))
{
    var vapid = VapidHelper.GenerateVapidKeys();
    Console.WriteLine($"WebPush__PublicKey={vapid.PublicKey}");
    Console.WriteLine($"WebPush__PrivateKey={vapid.PrivateKey}");
    return;
}

// Configure MongoDB GUID serialization globally. WebApplicationFactory can boot
// more than one host in the same test process, so registration must be idempotent.
BsonSerializer.TryRegisterSerializer(new GuidSerializer(GuidRepresentation.Standard));

var builder = WebApplication.CreateBuilder(args);

var deploymentSettings = builder.Configuration
    .GetSection(DeploymentSettings.SectionName)
    .Get<DeploymentSettings>() ?? new DeploymentSettings();
var mediaStorageSettings = builder.Configuration
    .GetSection(MediaStorageSettings.SectionName)
    .Get<MediaStorageSettings>() ?? new MediaStorageSettings();
var malwareScanningSettings = builder.Configuration
    .GetSection(MalwareScanningSettings.SectionName)
    .Get<MalwareScanningSettings>() ?? new MalwareScanningSettings();
var jwtSettings = builder.Configuration.GetSection("JwtSettings").Get<JwtSettings>()
    ?? new JwtSettings();
var brevoSettings = builder.Configuration.GetSection("BrevoSettings").Get<BrevoSettings>()
    ?? new BrevoSettings();
var webPushSettings = builder.Configuration
    .GetSection(WebPushSettings.SectionName)
    .Get<WebPushSettings>() ?? new WebPushSettings();

StartupConfigurationValidator.ThrowIfInvalid(
    new StartupConfiguration(
        deploymentSettings,
        mediaStorageSettings,
        malwareScanningSettings,
        jwtSettings,
        brevoSettings,
        webPushSettings,
        builder.Configuration.GetConnectionString("SqlServerConnection"),
        builder.Configuration.GetConnectionString("MongoDbConnection"),
        builder.Configuration["MongoDbSettings:DatabaseName"],
        builder.Configuration["MongoDbSettings:MessagesCollectionName"],
        builder.Configuration["AllowedHosts"]),
    builder.Environment.IsProduction());

// Structured logging via Serilog (console). Reads optional overrides from the
// "Serilog" configuration section if present.
builder.Host.UseSerilog((context, loggerConfig) => loggerConfig
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft.AspNetCore", LogEventLevel.Warning)
    .Enrich.FromLogContext()
    .ReadFrom.Configuration(context.Configuration)
    .WriteTo.Console());

// Add services to the container
builder.Services.AddControllers(options =>
    options.Filters.Add(new MessagingApp.Api.Validators.FluentValidationActionFilter()));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// FluentValidation validators, run by FluentValidationActionFilter (registered with the
// controllers above) before [ApiController] builds its 400 (T2.3, replaces auto-validation).
builder.Services.AddValidatorsFromAssemblyContaining<Program>();

// Consistent RFC 7807 error responses + global unhandled-exception handler
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<MessagingApp.Api.Middleware.GlobalExceptionHandler>();

// Liveness/readiness health checks (readiness probes SQL Server and MongoDB).
builder.Services.AddHealthChecks()
    .AddTypeActivatedCheck<SqlServerHealthCheck>("sqlserver",
        failureStatus: Microsoft.Extensions.Diagnostics.HealthChecks.HealthStatus.Unhealthy,
        tags: new[] { "ready" })
    .AddTypeActivatedCheck<MongoDbHealthCheck>("mongodb",
        failureStatus: Microsoft.Extensions.Diagnostics.HealthChecks.HealthStatus.Unhealthy,
        tags: new[] { "ready" })
    .AddTypeActivatedCheck<MediaStorageHealthCheck>("media-storage",
        failureStatus: Microsoft.Extensions.Diagnostics.HealthChecks.HealthStatus.Unhealthy,
        tags: new[] { "ready" })
    .AddTypeActivatedCheck<MalwareScannerHealthCheck>("malware-scanner",
        failureStatus: Microsoft.Extensions.Diagnostics.HealthChecks.HealthStatus.Unhealthy,
        tags: new[] { "ready" });

// Configure SQL Server
builder.Services.AddDbContext<MessagingDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("SqlServerConnection"),
        sqlOptions => sqlOptions.EnableRetryOnFailure(
            maxRetryCount: 5,
            maxRetryDelay: TimeSpan.FromSeconds(10),
            errorNumbersToAdd: null)));

// Configure MongoDB
builder.Services.Configure<MongoDbSettings>(options =>
{
    options.ConnectionString = builder.Configuration.GetConnectionString("MongoDbConnection")!;
    options.DatabaseName = builder.Configuration["MongoDbSettings:DatabaseName"]!;
    options.MessagesCollectionName = builder.Configuration["MongoDbSettings:MessagesCollectionName"]!;
});

builder.Services.AddSingleton<MongoDbContext>(sp =>
{
    var settings = Microsoft.Extensions.Options.Options.Create(new MongoDbSettings
    {
        DatabaseName = builder.Configuration["MongoDbSettings:DatabaseName"]!,
        MessagesCollectionName = builder.Configuration["MongoDbSettings:MessagesCollectionName"]!
    });
    var connectionString = builder.Configuration.GetConnectionString("MongoDbConnection")!;
    return new MongoDbContext(settings, connectionString);
});

// Configure JWT
builder.Services.Configure<JwtSettings>(builder.Configuration.GetSection("JwtSettings"));
builder.Services.Configure<DeploymentSettings>(
    builder.Configuration.GetSection(DeploymentSettings.SectionName));
builder.Services.Configure<MediaStorageSettings>(
    builder.Configuration.GetSection(MediaStorageSettings.SectionName));
builder.Services.Configure<MalwareScanningSettings>(
    builder.Configuration.GetSection(MalwareScanningSettings.SectionName));
builder.Services.Configure<WebPushSettings>(
    builder.Configuration.GetSection(WebPushSettings.SectionName));

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.Secret)),
        ValidateIssuer = true,
        ValidIssuer = jwtSettings.Issuer,
        ValidateAudience = true,
        ValidAudience = jwtSettings.Audience,
        ValidateLifetime = true,
        ClockSkew = TimeSpan.Zero
    };

    // Configure JWT for SignalR
    options.Events = new JwtBearerEvents
    {
        OnMessageReceived = context =>
        {
            var accessToken = context.Request.Query["access_token"];
            var path = context.HttpContext.Request.Path;

            if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs/chat"))
            {
                context.Token = accessToken;
            }

            return Task.CompletedTask;
        }
    };
});

builder.Services.AddAuthorization();

// Register Services
builder.Services.AddScoped<IJwtService, JwtService>();
builder.Services.AddSingleton<IOtpService, OtpService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.Configure<BrevoSettings>(builder.Configuration.GetSection("BrevoSettings"));
builder.Services.AddScoped<IEmailSender, BrevoEmailSender>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IMessageService, MessageService>();
builder.Services.AddScoped<IConversationService, ConversationService>();
builder.Services.AddScoped<MessageDeliveryService>();
builder.Services.AddScoped<
    IWebPushSubscriptionService,
    WebPushSubscriptionService>();
builder.Services.AddScoped<
    INotificationDeliveryService,
    NotificationDeliveryService>();
builder.Services.AddSingleton<IWebPushSender, WebPushSender>();
builder.Services.AddSingleton<Amazon.S3.IAmazonS3>(sp =>
    MediaStorageRegistration.CreateS3Client(
        sp.GetRequiredService<
            Microsoft.Extensions.Options.IOptions<MediaStorageSettings>>().Value));
builder.Services.AddSingleton<IMediaObjectStorage>(sp =>
{
    var settings = sp.GetRequiredService<
        Microsoft.Extensions.Options.IOptions<MediaStorageSettings>>().Value;
    return string.Equals(
        settings.Provider,
        MediaStorageSettings.S3Provider,
        StringComparison.OrdinalIgnoreCase)
        ? ActivatorUtilities.CreateInstance<S3MediaObjectStorage>(sp)
        : ActivatorUtilities.CreateInstance<FileSystemMediaObjectStorage>(sp);
});
builder.Services.AddSingleton<IMalwareScanner>(sp =>
{
    var settings = sp.GetRequiredService<
        Microsoft.Extensions.Options.IOptions<MalwareScanningSettings>>().Value;
    return settings.Enabled
        ? ActivatorUtilities.CreateInstance<ClamAvMalwareScanner>(sp)
        : new DisabledMalwareScanner();
});
builder.Services.AddScoped<IMediaService, MediaService>();
builder.Services.AddScoped<IStickerService, StickerService>();
builder.Services.AddScoped<IGroupService, GroupService>();
builder.Services.AddScoped<IChannelService, ChannelService>();
builder.Services.AddSingleton<ConversationGroupEvictor>();
builder.Services.AddSingleton<Microsoft.AspNetCore.SignalR.IUserIdProvider, NameIdentifierUserIdProvider>();
builder.Services.AddSingleton<
    IPushNotificationService,
    AggregatingPushNotificationService>();
// Integration tests replace the data stores and do not exercise scheduled channel
// publishing. Avoid starting the poller there: it would otherwise contact the local
// MongoDB/Redis defaults, emit misleading errors, and hold the test host open for a
// full polling interval.
if (!builder.Environment.IsEnvironment("Testing"))
{
    builder.Services.AddHostedService<ChannelPostSchedulerHostedService>();
    builder.Services.AddHostedService<RefreshTokenCleanupHostedService>();
}

// Add HttpClient for external API calls (Giphy)
builder.Services.AddHttpClient();

// Add SignalR with Redis backplane when configured
var signalRBuilder = builder.Services.AddSignalR(options => options.AddFilter<MessagingApp.Api.Hubs.HubGuardFilter>());
var redisConnectionString = builder.Configuration.GetConnectionString("RedisConnection");
if (!string.IsNullOrWhiteSpace(redisConnectionString))
{
    signalRBuilder.AddStackExchangeRedis(redisConnectionString, options =>
    {
        options.Configuration.ChannelPrefix = StackExchange.Redis.RedisChannel.Literal("messaging-app");
    });
}

// Distributed cache for OTP storage. Redis when configured so codes are shared
// across API instances; falls back to an in-memory distributed cache otherwise.
if (!string.IsNullOrWhiteSpace(redisConnectionString))
{
    builder.Services.AddStackExchangeRedisCache(options =>
    {
        options.Configuration = redisConnectionString;
        options.InstanceName = "messaging-otp:";
    });

    // Shared multiplexer for presence and the readiness check. AbortOnConnectFail=false so
    // a momentarily unavailable Redis does not block API startup.
    var redisOptions = ConfigurationOptions.Parse(redisConnectionString);
    redisOptions.AbortOnConnectFail = false;
    builder.Services.AddSingleton<IConnectionMultiplexer>(ConnectionMultiplexer.Connect(redisOptions));
    builder.Services.AddSingleton<IAttemptCounter, RedisAttemptCounter>();

    // Presence shared by all API nodes; the same instance runs the heartbeat.
    builder.Services.AddSingleton<RedisConnectionRegistry>();
    builder.Services.AddSingleton<IConnectionRegistry>(sp => sp.GetRequiredService<RedisConnectionRegistry>());
    builder.Services.AddHostedService(sp => sp.GetRequiredService<RedisConnectionRegistry>());

    builder.Services.AddHealthChecks()
        .AddTypeActivatedCheck<RedisHealthCheck>("redis",
            failureStatus: Microsoft.Extensions.Diagnostics.HealthChecks.HealthStatus.Unhealthy,
            tags: new[] { "ready" });
}
else
{
    builder.Services.AddDistributedMemoryCache();
    builder.Services.AddSingleton<IAttemptCounter, InMemoryAttemptCounter>();
    builder.Services.AddSingleton<IConnectionRegistry, ConnectionRegistry>();
}

// Configure Rate Limiting
builder.Services.AddMemoryCache();
builder.Services.Configure<IpRateLimitSettings>(
    builder.Configuration.GetSection(IpRateLimitSettings.SectionName));

// Add CORS
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        var allowedOrigins = deploymentSettings.GetCorsAllowedOrigins()
            .Select(origin => origin.Trim().TrimEnd('/'))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        policy.WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});

var app = builder.Build();

// Resolve the client address and scheme first: the rate limits, HSTS, the HTTPS redirect and the
// refresh cookie use them. Without configured proxies, forwarded headers are ignored.
if (deploymentSettings.GetTrustedProxies().Length > 0)
{
    app.UseForwardedHeaders(deploymentSettings.CreateForwardedHeadersOptions());
}
else if (app.Environment.IsProduction())
{
    app.Logger.LogWarning(
        "Deployment:TrustedProxies is empty: behind a reverse proxy all clients share one IP rate limit, and behind TLS termination the refresh cookie is not Secure.");
}

// Global exception handling must sit at the front of the pipeline.
app.UseExceptionHandler();

// Structured HTTP request logging.
app.UseSerilogRequestLogging();

// Configure the HTTP request pipeline
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
else
{
    app.UseHsts();
}

app.UseHttpsRedirection();

// Apply the configured credentialed CORS policy before controllers, SignalR,
// and static media. Do not append a wildcard header to media responses: mixing
// "*" with a credentialed origin creates invalid duplicate CORS headers.
app.UseCors();

app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        var headers = ctx.Context.Response.Headers;
        // Prevent MIME sniffing of user-uploaded content.
        headers["X-Content-Type-Options"] = "nosniff";

        // Force uploaded documents to download instead of rendering inline, so a
        // crafted file cannot execute in the API origin.
        var path = ctx.Context.Request.Path.Value ?? string.Empty;
        if (path.Contains("/media/files/", StringComparison.OrdinalIgnoreCase))
        {
            headers["Content-Disposition"] = "attachment";
        }
    }
});

// Rate Limiting (off under Testing, so integration tests are deterministic, unless a test asks for it).
if (!app.Environment.IsEnvironment("Testing")
    || app.Configuration.GetValue<bool>("IpRateLimiting:EnableInTesting"))
{
    app.UseMiddleware<MessagingApp.Api.Middleware.IpRateLimitMiddleware>();
}

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHub<ChatHub>("/hubs/chat");

// Liveness: process is up (no dependency checks). Readiness: dependencies reachable.
app.MapHealthChecks("/health", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = _ => false
});
app.MapHealthChecks("/health/ready", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready")
});

// Initialize MongoDB indexes and apply migrations. Skipped under the Testing
// environment (integration tests run with an in-memory database and no Mongo).
if (!app.Environment.IsEnvironment("Testing"))
{
    using var scope = app.Services.CreateScope();
    var mongoContext = scope.ServiceProvider.GetRequiredService<MongoDbContext>();
    await mongoContext.CreateIndexesAsync(app.Logger);

    // Seed default sticker packs
    var dbContext = scope.ServiceProvider.GetRequiredService<MessagingDbContext>();
    await dbContext.Database.MigrateAsync();
    await MessagingApp.Api.Migrations.StickerSeeder.SeedDefaultStickersAsync(dbContext);
}

app.Run();

// Exposed for WebApplicationFactory-based integration tests.
public partial class Program { }
