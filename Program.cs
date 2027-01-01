using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using MiniHCC.Data;
using MiniHCC.Endpoints;
using MiniHCC.Services;
using VinaCore.Core;
using VinaCore.Core.Auth;
using VinaCore.Core.Consent;
using VinaCore.Core.Copilot;
using VinaCore.Core.Data;

JwtSecurityTokenHandler.DefaultMapInboundClaims = false;
AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

var builder = WebApplication.CreateBuilder(args);
var port = Environment.GetEnvironmentVariable("PORT") ?? "8080";
builder.WebHost.UseUrls($"http://0.0.0.0:{port}");

var rawConn = builder.Environment.IsEnvironment("Testing")
    ? (builder.Configuration.GetConnectionString("DefaultConnection")
        ?? Environment.GetEnvironmentVariable("CONNECTION_STRING")
        ?? "Data Source=minihcc.db")
    : (Environment.GetEnvironmentVariable("CONNECTION_STRING")
        ?? Environment.GetEnvironmentVariable("DATABASE_URL")
        ?? builder.Configuration.GetConnectionString("DefaultConnection")
        ?? "Data Source=minihcc.db");

var isPostgres = VinaDbUtil.IsPostgreSql(rawConn);
var resolvedConn = isPostgres ? VinaDbUtil.ToNpgsql(rawConn) : rawConn;

builder.Services.AddDbContext<AppDbContext>(opts =>
{
    if (isPostgres) opts.UseNpgsql(resolvedConn);
    else opts.UseSqlite(resolvedConn);
});

builder.Services.AddHttpClient();

var jwtSecret = builder.Configuration["Jwt:Secret"]
    ?? Environment.GetEnvironmentVariable("JWT_SIGNING_KEY")
    ?? Environment.GetEnvironmentVariable("JWT_SECRET");
if (string.IsNullOrWhiteSpace(jwtSecret))
{
    if (!builder.Environment.IsDevelopment() && !builder.Environment.IsEnvironment("Testing"))
    {
        throw new InvalidOperationException("JWT_SIGNING_KEY environment variable is required in Production.");
    }
    jwtSecret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
    Console.Error.WriteLine("[WARN] JWT_SIGNING_KEY not set: generated an ephemeral random 32-byte key (dev/test only). Tokens are invalid after restart.");
    // HccAuthService (token issuer) reads JWT_SECRET when Jwt:Secret is not set; publish the resolved key so issuer and validator match.
    Environment.SetEnvironmentVariable("JWT_SECRET", jwtSecret);
}
var signingKey = new SymmetricSecurityKey(SHA256.HashData(Encoding.UTF8.GetBytes(jwtSecret)));

var ssoAuthority = Environment.GetEnvironmentVariable("SSO_AUTHORITY") ?? "https://minisso-pw2f.onrender.com";
var ssoClientSecret = Environment.GetEnvironmentVariable("SSO_CLIENT_SECRET") ?? string.Empty;

static string? ExtractBearerOrCookieToken(HttpContext ctx)
{
    var auth = ctx.Request.Headers.Authorization.ToString();
    if (auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
    {
        return auth["Bearer ".Length..].Trim();
    }
    if (ctx.Request.Cookies.TryGetValue("vc_access_token", out var cookieToken) && !string.IsNullOrWhiteSpace(cookieToken))
    {
        return cookieToken.Trim();
    }
    return null;
}

builder.Services.AddAuthentication(options =>
{
    options.DefaultScheme = "MultiJwt";
    options.DefaultChallengeScheme = "MultiJwt";
})
.AddPolicyScheme("MultiJwt", "Local or MiniSSO JWT", options =>
{
    options.ForwardDefaultSelector = ctx =>
    {
        var token = ExtractBearerOrCookieToken(ctx);
        if (!string.IsNullOrWhiteSpace(token))
        {
            try
            {
                var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);
                if (string.Equals(jwt.Issuer, "MiniHCC", StringComparison.Ordinal))
                {
                    return "LocalJwt";
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[MiniHCC] ForwardDefaultSelector JWT parse fallback: {ex.GetType().Name}");
            }
        }
        return "MiniSsoJwt";
    };
})
.AddJwtBearer("LocalJwt", opts =>
{
    opts.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidIssuer = "MiniHCC",
        ValidateAudience = true,
        ValidAudience = "MiniHCC",
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = signingKey,
        ValidateLifetime = true,
        NameClaimType = "name",
        RoleClaimType = "role"
    };
    opts.Events = new JwtBearerEvents
    {
        OnMessageReceived = ctx =>
        {
            ctx.Token ??= ExtractBearerOrCookieToken(ctx.HttpContext);
            return Task.CompletedTask;
        }
    };
})
.AddJwtBearer("MiniSsoJwt", o =>
{
    o.Authority = ssoAuthority;
    o.RequireHttpsMetadata = ssoAuthority.StartsWith("https", StringComparison.OrdinalIgnoreCase);
    o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidIssuer = ssoAuthority,
        ValidateAudience = false,
        ValidateLifetime = true,
        NameClaimType = "name",
        RoleClaimType = "role"
    };
    o.Events = new JwtBearerEvents
    {
        OnMessageReceived = ctx =>
        {
            ctx.Token ??= ExtractBearerOrCookieToken(ctx.HttpContext);
            return Task.CompletedTask;
        }
    };
});
static bool IsAnonymousAllowedPath(PathString p) =>
    p.StartsWithSegments("/health") || p.StartsWithSegments("/healthz")
    || p.StartsWithSegments("/api/auth") || p.StartsWithSegments("/api/v1/auth")
    || p.StartsWithSegments("/api/v1/consent") || p.StartsWithSegments("/api/v1/copilot");

builder.Services.AddAuthorization(o =>
{
    // Endpoints without explicit auth metadata require an authenticated user,
    // except health checks and auth endpoints (we cannot annotate library-mapped auth endpoints).
    o.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAssertion(c =>
            c.User.Identity?.IsAuthenticated == true
            || (c.Resource is HttpContext hc && IsAnonymousAllowedPath(hc.Request.Path)))
        .Build();
});

// Chỉ địa chỉ của chính app: ai cũng đăng ký được tên bất kỳ trên onrender.com.
var localOrigins = builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment("Testing");
bool IsAllowedOrigin(string origin) =>
    origin is "https://minihcc-uwy3.onrender.com" or "https://vinacore-minihcc.vercel.app"
    || (localOrigins && Uri.TryCreate(origin, UriKind.Absolute, out var u) && u.Host is ("localhost" or "127.0.0.1"));

builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .SetIsOriginAllowed(IsAllowedOrigin)
    .AllowAnyHeader()
    .AllowAnyMethod()
    .AllowCredentials()));

builder.Services.Configure<ForwardedHeadersOptions>(opts =>
{
    opts.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
    opts.KnownIPNetworks.Clear();
    opts.KnownProxies.Clear();
});

// Enforce-only outer header filter, registered before VinaCore startup filters (host wraps in reverse order).
var hccAuthorityMode = new HccAuthorityRuntimeMode(builder.Configuration["HccAuthority:Mode"]);
builder.Services.AddSingleton(hccAuthorityMode);
builder.Services.AddSingleton<IHccCentralAuthorityProof, DenyHccCentralAuthorityProof>();
if (hccAuthorityMode.IsEnforce)
    builder.Services.AddTransient<Microsoft.AspNetCore.Hosting.IStartupFilter, HccAuthorityNoStoreStartupFilter>();

// Register VinaCore Platform (PdfSharpCore FontResolver, ND 13/2023 Consent, Actionable Copilot)
builder.Services.AddVinaCorePlatform(opts =>
{
    opts.ConnectionString = resolvedConn;
    opts.SystemCode = "MiniHCC";
    opts.AiProvider = Environment.GetEnvironmentVariable("AI_PROVIDER") ?? "auto";
    opts.GeminiApiKey = Environment.GetEnvironmentVariable("GEMINI_API_KEY");
    opts.OpenAiApiKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY");
    opts.ResolveActor = HccAuthService.ResolveCopilotActor;
    opts.Persona = new VinaCopilotPersona(
        BotName: "HccCareCopilot",
        SystemCode: "MiniHCC",
        RoleTitle: "Trợ lý CSKH & Điều phối Xưởng VinaCore",
        WelcomeMessage: "Xin chào! Tôi là HccCareCopilot. Tôi hỗ trợ tra cứu cuộc gọi 72h, giải cứu No-Show, khảo sát VIN và chuẩn bị tạo lịch hẹn / khiếu nại / chiến dịch ZNS (luôn xác nhận trước khi ghi DB).",
        SuggestedPrompts:
        [
            "Danh sách cần gọi CSKH 72h",
            "Kiểm tra danh sách giải cứu No-Show",
            "Báo cáo khảo sát VIN theo đại lý",
            "Ghi nhận kết quả gọi 72h CSI72-2605-001 đạt 5 điểm",
            "Đặt lịch hẹn bảo dưỡng cho anh Hùng 0903888999 ngày mai",
            "Mở khiếu nại khách Nguyễn Minh Khang 0910123400 xe kêu phanh",
            "Gửi Zalo ZNS chiến dịch ZCP-2605-001 50 khách"
        ],
        SystemInstruction: "Bạn là HccCareCopilot của hệ thống MiniHCC. Luôn trả lời ngắn gọn bằng tiếng Việt chuẩn nghiệp vụ chăm sóc khách hàng ô tô.");
});

// Register 7 Actionable Copilot Tools
builder.Services.AddSingleton<IVinaCopilotTool, ListDue72hCallsTool>();
builder.Services.AddSingleton<IVinaCopilotTool, Log72hCareResultTool>();
builder.Services.AddSingleton<IVinaCopilotTool, CreateAppointmentTool>();
builder.Services.AddSingleton<IVinaCopilotTool, OpenComplaintTicketTool>();
builder.Services.AddSingleton<IVinaCopilotTool, DispatchZaloZnsSurveyTool>();
builder.Services.AddSingleton<IVinaCopilotTool, CheckNoShowRescueTool>();
builder.Services.AddSingleton<IVinaCopilotTool, ExportVinSurveyReportTool>();

// Domain Services
builder.Services.AddScoped<HccAuthService>();
builder.Services.AddScoped<HccCareService>();
builder.Services.AddScoped<HccExportService>();

var app = builder.Build();

app.UseForwardedHeaders();
app.UseCors();
if (hccAuthorityMode.IsOff)
{
    // Exact legacy pipeline while authority is Off; no authority-only headers or auth/client changes.
    app.UseDefaultFiles();
    app.UseStaticFiles();
    app.UseAuthentication();
    app.UseAuthorization();
}
else
{
    app.UseWhen(HccAuthorityBoundary.AllowStatic, branch => { branch.UseDefaultFiles(); branch.UseStaticFiles(); });
    app.UseRouting();
    app.UseAuthentication();
    app.Use((HttpContext ctx, RequestDelegate next) => HccAuthorityBoundary.InvokeAsync(ctx, next, ssoAuthority));
    app.UseAuthorization();
}
app.Use(MiniHCC.Services.AccountGate.InvokeAsync);

// Lỗi do dữ liệu nhập phải trả 400/409 kèm lý do, không phải 500 trống.
app.Use(async (ctx, next) =>
{
    try { await next(); }
    catch (Exception ex) when (!ctx.Response.HasStarted && ctx.Request.Path.StartsWithSegments("/api")
        && ex is DbUpdateException or InvalidOperationException { Source: "MiniHCC" } or System.Text.Json.JsonException)
    {
        if (ex is DbUpdateException) app.Logger.LogWarning(ex, "Không lưu được dữ liệu ở {Path}", ctx.Request.Path);
        ctx.Response.StatusCode = ex is System.Text.Json.JsonException ? 400 : 409;
        await ctx.Response.WriteAsJsonAsync(new { error = "INVALID_DATA", message = ex switch
        {
            DbUpdateException => "Mã đã tồn tại hoặc dữ liệu thiếu trường bắt buộc, chưa lưu.",
            System.Text.Json.JsonException => "Dữ liệu gửi lên sai kiểu, chưa lưu.",
            _ => ex.Message
        } });
    }
});

// Non-blocking /healthz returns 200 OK immediately on Render cold start
var seedCoordinator = app.Services.GetRequiredService<VinaSeedCoordinator>();
app.MapGet("/healthz", () => Results.Ok(new
{
    status = "ok",
    service = "MiniHCC",
    seedState = seedCoordinator.State.ToString(),
    timestampUtc = DateTimeOffset.UtcNow
})).AllowAnonymous();
app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "MiniHCC" })).AllowAnonymous();

// Initialize database: non-blocking background seed on PostgreSQL Production; fast synchronous on local SQLite / Testing
if (isPostgres && !app.Environment.IsEnvironment("Testing"))
{
    app.Lifetime.ApplicationStarted.Register(() =>
    {
        seedCoordinator.StartBackgroundSeed(async ct =>
        {
            await using var startupLock = await VinaCore.Core.Data.VinaSafeMigrator.LockStartupAsync(resolvedConn, "minihcc");
            using var scope = app.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var consent = scope.ServiceProvider.GetRequiredService<VinaConsentStore>();
            await HccSeeder.SeedAsync(db, consent, ct);
        }, app.Logger, maxRetries: 3, app.Lifetime.ApplicationStopping);
    });
}
else
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var consent = scope.ServiceProvider.GetRequiredService<VinaConsentStore>();
    await HccSeeder.SeedAsync(db, consent);
}

// Platform & Domain Endpoints
app.UseVinaCorePlatform();
app.MapVinaSsoAuthEndpoints(o =>
{
    o.Authority = ssoAuthority;
    o.LegacyPasswordClientSecret = ssoClientSecret;
    o.EnableLegacyPasswordLoginApi = false;
});
app.MapHccEndpoints();
app.MapMasterEndpoints();
app.MapRecordMedia();

// SPA Fallback (zero .cshtml, zero extra .html)
app.MapFallback(async ctx =>
{
    if (ctx.Request.Path.StartsWithSegments("/api") || ctx.Request.Path.StartsWithSegments("/healthz"))
    {
        ctx.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }
    var indexFile = Path.Combine(app.Environment.WebRootPath ?? Path.Combine(AppContext.BaseDirectory, "wwwroot"), "index.html");
    if (File.Exists(indexFile))
    {
        ctx.Response.ContentType = "text/html; charset=utf-8";
        await ctx.Response.SendFileAsync(indexFile);
        return;
    }
    ctx.Response.StatusCode = StatusCodes.Status200OK;
    await ctx.Response.WriteAsync("<!doctype html><html><body>MiniHCC API Ready</body></html>");
}).AllowAnonymous().WithMetadata(new HccSpaShell());

app.Run();

public partial class Program;
