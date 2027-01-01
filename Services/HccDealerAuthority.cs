using System.Security.Claims;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using MiniHCC.Data;

namespace MiniHCC.Services;

// An explicit owner-approved server configuration, never a customer-supplied header.
// No grants ship in the repository. Mode is Off unless deliberately enabled.
public sealed record HccAuthorityRuntimeMode(string? Value)
{
    // Immutable boot decision. Reloading config never turns an Off process into Enforce.
    public bool IsOff => Value is null or "" or "Off";
    public bool IsEnforce => Value == "Enforce";
}

public sealed class HccAuthorityOptions
{
    public string Mode { get; set; } = "Off";
    public string? MappingVersion { get; set; }
    public string? MiniSsoAudience { get; set; }
    public HccDealerGrant[] Grants { get; set; } = [];
}

public sealed class HccDealerGrant
{
    public string Issuer { get; set; } = "";
    public string Subject { get; set; } = "";
    public string Tenant { get; set; } = "";
    public string Role { get; set; } = "";
    public string Kind { get; set; } = ""; // Dealer or Hq; HQ selects one explicit dealer per request
    public string DealerCode { get; set; } = "";
    public string[] Actions { get; set; } = [];
}

public static class HccReadAction
{
    public const string Complaints = "complaints.read";
    public const string Garage = "garage.read";
    public static bool Known(string action) => action is Complaints or Garage;
}
public sealed record HccScopedRead(string Action);
public sealed class HccSpaShell;
public sealed record HccReadDecision(bool Allowed, string? DealerCode, int Status, string Error)
{
    public static HccReadDecision Legacy() => new(true, null, 200, "");
    internal static HccReadDecision Scoped(string dealer) => new(true, dealer, 200, "");
    internal static HccReadDecision Denied(int status = 403, string reason = "HCC_SCOPE_DENIED") => new(false, null, status, reason);
}

// This interface intentionally has no real provider implementation. A future implementation
// must return positive, fresh evidence of the exact current central issuer/user/session/tenant/role
// and app entitlement, not a bare session-status active flag. Never infer dealer rights from it.
public sealed record HccCentralProofRequest(string Issuer, string Subject, string SessionId,
    string Tenant, string Role, string Audience, string AppCode, Guid Challenge);
public sealed record HccCentralProofEvidence(HccCentralProofRequest Request, bool Active, DateTimeOffset ObservedAtUtc);
public interface IHccCentralAuthorityProof
{
    Task<HccCentralProofEvidence?> VerifyCurrentAsync(HccCentralProofRequest request, CancellationToken ct);
}
public sealed class DenyHccCentralAuthorityProof : IHccCentralAuthorityProof
{
    public Task<HccCentralProofEvidence?> VerifyCurrentAsync(HccCentralProofRequest request, CancellationToken ct) =>
        Task.FromResult<HccCentralProofEvidence?>(null);
}

public static class HccDealerAuthority
{
    private const string LocalIssuer = "MiniHCC";
    private static bool Safe(string? value, int max) => value is not null && value.Length > 0 && value.Length <= max &&
        value == value.Trim() && !value.Contains('*') && !value.Contains(',') && !value.Any(char.IsControl);
    private static bool SafeTenant(string? value) => Safe(value, 128) && !string.Equals(value, "CHUA-GAN", StringComparison.OrdinalIgnoreCase);
    private static string? Single(ClaimsPrincipal actor, string type)
    {
        var values = actor.FindAll(type).Select(c => c.Value).ToArray();
        return values.Length == 1 ? values[0] : null;
    }
    private static string[] Roles(ClaimsPrincipal actor) => actor.Claims
        .Where(c => c.Type == "role" || c.Type == ClaimTypes.Role)
        .Select(c => c.Value).Distinct(StringComparer.Ordinal).ToArray();
    private static bool IsLocal(string issuer) => string.Equals(issuer, LocalIssuer, StringComparison.Ordinal);
    // Native HCC supports SQLite and PostgreSQL; never depend on an implicit case-insensitive collation.
    public static string ExactCollation(AppDbContext db) => db.Database.IsNpgsql() ? "C" : db.Database.IsSqlite() ? "BINARY" :
        throw new InvalidOperationException("HCC authority provider not reviewed.");

    // All configuration entries must be structurally valid. Duplicate identity+dealer grants are
    // held rather than unioned. A dealer identity has exactly one dealer; HQ is explicit per dealer.
    public static bool ValidConfiguration(HccAuthorityOptions cfg, string centralIssuer)
    {
        if (cfg.Mode != "Enforce" || !Safe(cfg.MappingVersion, 128) || cfg.Grants is null || cfg.Grants.Length == 0 ||
            cfg.Grants.Length > 10000 || !Safe(centralIssuer, 256) || centralIssuer == LocalIssuer ||
            !Uri.TryCreate(centralIssuer, UriKind.Absolute, out var authority) || authority.Scheme != Uri.UriSchemeHttps ||
            !string.IsNullOrEmpty(authority.Query) || !string.IsNullOrEmpty(authority.Fragment)) return false;
        foreach (var g in cfg.Grants)
        {
            if (g is null || (g.Issuer != LocalIssuer && g.Issuer != centralIssuer) ||
                !Guid.TryParseExact(g.Subject, IsLocal(g.Issuer) ? "N" : "D", out var subject) || subject == Guid.Empty ||
                !SafeTenant(g.Tenant) || !Safe(g.Role, 64) || !Safe(g.DealerCode, 32) ||
                g.Kind is not ("Dealer" or "Hq") || (IsLocal(g.Issuer) && (g.Kind != "Dealer" || g.Tenant != g.DealerCode)) ||
                g.Actions is null || g.Actions.Length == 0 || g.Actions.Any(x => !HccReadAction.Known(x)) ||
                g.Actions.Distinct(StringComparer.Ordinal).Count() != g.Actions.Length) return false;
            if (!IsLocal(g.Issuer) && !Safe(cfg.MiniSsoAudience, 128)) return false;
        }
        foreach (var identity in cfg.Grants.GroupBy(g => (g.Issuer, g.Subject)))
        {
            var first = identity.First();
            if (identity.Any(g => g.Kind != first.Kind || g.Tenant != first.Tenant || g.Role != first.Role) ||
                identity.Select(g => g.DealerCode).Distinct(StringComparer.Ordinal).Count() != identity.Count() ||
                (first.Kind == "Dealer" && identity.Count() != 1)) return false;
        }
        return true;
    }

    public static async Task<HccReadDecision> ResolveAsync(ClaimsPrincipal actor, HccAuthorityOptions cfg,
        string centralIssuer, string action, string? selectedDealer, AppDbContext db, IHccCentralAuthorityProof centralProof, CancellationToken ct)
    {
        if (actor.Identity?.IsAuthenticated != true) return HccReadDecision.Denied(401, "HCC_AUTH_REQUIRED");
        if (!ValidConfiguration(cfg, centralIssuer) || !HccReadAction.Known(action))
            return HccReadDecision.Denied(503, "HCC_AUTHORITY_UNAVAILABLE");
        var issuer = Single(actor, "iss");
        var sub = Single(actor, "sub");
        var tenant = Single(actor, "tenant");
        var roles = Roles(actor);
        if (issuer is null || sub is null || !SafeTenant(tenant) || (issuer != LocalIssuer && issuer != centralIssuer))
            return HccReadDecision.Denied();
        var identity = cfg.Grants.Where(g => g.Issuer == issuer && g.Subject == sub && g.Tenant == tenant &&
            roles.Contains(g.Role, StringComparer.Ordinal)).ToArray();
        if (identity.Length == 0) return HccReadDecision.Denied();
        var local = IsLocal(issuer);
        if (!local)
        {
            // MiniSSO access token, not a wildcard ALL entitlement or identity-only token.
            if (Single(actor, "aud") != cfg.MiniSsoAudience || Single(actor, "client_id") != cfg.MiniSsoAudience ||
                !actor.FindAll("app_access").Any(c => string.Equals(c.Value, "MiniHCC", StringComparison.OrdinalIgnoreCase)))
                return HccReadDecision.Denied();
            // Signed central dealer claims are not an alternative mapping source.
            if (actor.FindAll("dealer_code").Any()) return HccReadDecision.Denied();
        }
        var kind = identity[0].Kind;
        if (kind == "Hq" && !Safe(selectedDealer, 32)) return HccReadDecision.Denied();
        var candidates = identity.Where(g => (selectedDealer is null || g.DealerCode == selectedDealer) &&
            g.Actions.Contains(action, StringComparer.Ordinal)).ToArray();
        if (candidates.Length != 1) return HccReadDecision.Denied();
        var grant = candidates[0];
        if (!local)
        {
            // The native session-status endpoint is fail-open/liveness only; never call or substitute it here.
            var sid = Single(actor, "sid");
            if (!Guid.TryParseExact(sid, "D", out var sessionId) || sessionId == Guid.Empty)
                return HccReadDecision.Denied();
            var request = new HccCentralProofRequest(issuer, sub, sid!, tenant!, grant.Role, cfg.MiniSsoAudience!, "MiniHCC", Guid.NewGuid());
            HccCentralProofEvidence? evidence;
            try { evidence = await centralProof.VerifyCurrentAsync(request, ct); }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch { evidence = null; }
            var now = DateTimeOffset.UtcNow;
            if (evidence is null || !evidence.Active || evidence.Request != request ||
                evidence.ObservedAtUtc > now || now - evidence.ObservedAtUtc > TimeSpan.FromSeconds(5))
                return HccReadDecision.Denied(503, "HCC_CENTRAL_PROOF_UNAVAILABLE");
        }
        if (local)
        {
            // Current DB state is authoritative for local legacy users; old JWT role/dealer cannot win.
            var collation = ExactCollation(db);
            var users = await db.AppUsers.AsNoTracking().Where(u => EF.Functions.Collate(u.Id, collation) == sub).Take(2).ToListAsync(ct);
            if (users.Count != 1 || users[0].Id != sub || !users[0].FlagActive || users[0].DealerCode != grant.DealerCode ||
                users[0].Role != grant.Role || Single(actor, "dealer_code") != grant.DealerCode ||
                Single(actor, "aud") != LocalIssuer) return HccReadDecision.Denied();
        }
        var dealerCollation = ExactCollation(db);
        var dealers = await db.MstDealers.AsNoTracking().Where(d => EF.Functions.Collate(d.DealerCode, dealerCollation) == grant.DealerCode)
            .Select(d => new { d.DealerCode, d.FlagActive }).Take(2).ToListAsync(ct);
        if (dealers.Count != 1 || dealers[0].DealerCode != grant.DealerCode || !dealers[0].FlagActive) return HccReadDecision.Denied();
        return HccReadDecision.Scoped(grant.DealerCode);
    }
}

public static class HccAuthorityBoundary
{
    private static readonly object RequestDecision = new();
    private static readonly HashSet<string> PublicRoutes = new(StringComparer.OrdinalIgnoreCase)
    {
        "GET /health", "GET /healthz", "POST /api/auth/login", "GET /api/auth/session",
        "POST /api/auth/refresh", "POST /api/auth/logout", "GET /sso-signin",
        "GET /sso-handoff", "GET /auth/callback", "GET /api/auth/sso/login"
    };
    private static HccAuthorityOptions Config(HttpContext ctx) => ctx.RequestServices.GetRequiredService<IConfiguration>()
        .GetSection("HccAuthority").Get<HccAuthorityOptions>() ?? new();
    private static HccAuthorityRuntimeMode Mode(HttpContext ctx) => ctx.RequestServices.GetRequiredService<HccAuthorityRuntimeMode>();
    private static bool Off(HttpContext ctx) => Mode(ctx).IsOff;
    public static bool AllowStatic(HttpContext ctx)
    {
        if (Off(ctx)) return true;
        if (!HttpMethods.IsGet(ctx.Request.Method) && !HttpMethods.IsHead(ctx.Request.Method)) return false;
        var path = ctx.Request.Path.Value ?? "";
        if (path is "/" or "/index.html" or "/favicon.ico") return true;
        // Only generated asset filenames, no arbitrary record/media paths or nested directories.
        if (!path.StartsWith("/assets/", StringComparison.Ordinal)) return false;
        var file = path["/assets/".Length..];
        return System.Text.RegularExpressions.Regex.IsMatch(file, @"^[A-Za-z0-9_.-]+\.(js|css|woff2?|svg|png|webp|ico)$",
            System.Text.RegularExpressions.RegexOptions.CultureInvariant) && !file.Contains("..");
    }

    // Header even on native auth/404/403/errors. Never rely on a viewer's cache mode.
    public static async Task NoStoreAsync(HttpContext ctx, RequestDelegate next)
    {
        if (Mode(ctx).IsEnforce && (ctx.Request.Path.StartsWithSegments("/api") || ctx.Request.Path.StartsWithSegments("/auth") ||
            ctx.Request.Path.StartsWithSegments("/edge") || ctx.Request.Path.StartsWithSegments("/hubs") ||
            ctx.Request.Path.StartsWithSegments("/sso-signin") || ctx.Request.Path.StartsWithSegments("/sso-handoff")))
        {
            ctx.Response.OnStarting(() =>
            {
                ctx.Response.Headers.CacheControl = "private, no-store, max-age=0";
                ctx.Response.Headers.Pragma = "no-cache";
                ctx.Response.Headers.Expires = "0";
                return Task.CompletedTask;
            });
        }
        await next(ctx);
    }

    private static async Task Deny(HttpContext ctx, HccReadDecision decision)
    {
        ctx.Response.StatusCode = decision.Status;
        // Invalid boot is a direct fail-closed denial, not a cacheable authority result.
        ctx.Response.Headers.CacheControl = "private, no-store, max-age=0";
        ctx.Response.Headers.Pragma = "no-cache";
        ctx.Response.Headers.Expires = "0";
        await ctx.Response.WriteAsJsonAsync(new { error = decision.Error, message = "Chua co pham vi du lieu duoc phe duyet." }, ctx.RequestAborted);
    }

    public static async Task InvokeAsync(HttpContext ctx, RequestDelegate next, string centralIssuer)
    {
        if (Off(ctx))
        {
            ctx.Items[RequestDecision] = HccReadDecision.Legacy();
            await next(ctx);
            return;
        }
        var endpoint = ctx.GetEndpoint();
        if (endpoint is RouteEndpoint route && PublicRoutes.Contains(ctx.Request.Method + " " + route.RoutePattern.RawText))
        {
            await next(ctx);
            return;
        }
        if (endpoint?.Metadata.GetMetadata<HccSpaShell>() is not null &&
            (HttpMethods.IsGet(ctx.Request.Method) || HttpMethods.IsHead(ctx.Request.Method)) &&
            !ctx.Request.Path.StartsWithSegments("/api") && !ctx.Request.Path.StartsWithSegments("/edge") &&
            !ctx.Request.Path.StartsWithSegments("/hubs"))
        {
            await next(ctx);
            return;
        }
        // Immutable boot mode is required; live config reload cannot turn invalid boot into authority.
        if (!Mode(ctx).IsEnforce)
        {
            await Deny(ctx, HccReadDecision.Denied(503, "HCC_AUTHORITY_UNAVAILABLE"));
            return;
        }
        // Unknown, future, linked, mutation, export, Copilot, media, mesh and vendor endpoints are
        // deliberately held until their own resource/action authority is implemented and reviewed.
        var marker = endpoint?.Metadata.GetMetadata<HccScopedRead>();
        if (marker is null || !HttpMethods.IsGet(ctx.Request.Method))
        {
            await Deny(ctx, HccReadDecision.Denied(ctx.User.Identity?.IsAuthenticated == true ? 403 : 401));
            return;
        }
        HccReadDecision decision;
        try
        {
            var query = ctx.Request.Query;
            var allowed = marker.Action == HccReadAction.Complaints ? new[] { "status", "dealerCode" } : new[] { "dealerCode" };
            if (query.Any(pair => !allowed.Contains(pair.Key, StringComparer.Ordinal) || pair.Value.Count != 1))
                decision = HccReadDecision.Denied(400, "HCC_INVALID_FILTER");
            else
            {
                var selected = query.TryGetValue("dealerCode", out var values) ? values[0] : null;
                if (selected is not null && string.IsNullOrWhiteSpace(selected)) decision = HccReadDecision.Denied();
                else decision = await HccDealerAuthority.ResolveAsync(ctx.User, Config(ctx), centralIssuer, marker.Action, selected,
                    ctx.RequestServices.GetRequiredService<AppDbContext>(), ctx.RequestServices.GetRequiredService<IHccCentralAuthorityProof>(), ctx.RequestAborted);
            }
        }
        catch (OperationCanceledException) when (ctx.RequestAborted.IsCancellationRequested) { return; }
        catch
        {
            // Mapping/DB unavailable does not permit a legacy unscoped lookup; no identity or body logging.
            decision = HccReadDecision.Denied(503, "HCC_AUTHORITY_UNAVAILABLE");
        }
        if (!decision.Allowed) { await Deny(ctx, decision); return; }
        ctx.Items[RequestDecision] = decision;
        await next(ctx);
    }

    public static HccReadDecision ReadScope(HttpContext ctx, string expectedAction) =>
        Off(ctx) ? HccReadDecision.Legacy() :
        Mode(ctx).IsEnforce && ctx.GetEndpoint()?.Metadata.GetMetadata<HccScopedRead>()?.Action == expectedAction &&
        ctx.Items.TryGetValue(RequestDecision, out var value) && value is HccReadDecision decision && decision.Allowed
            ? decision : HccReadDecision.Denied(503, "HCC_AUTHORITY_UNAVAILABLE");
}

// Registered before AddVinaCorePlatform, whose startup filters may return early RBAC403.
public sealed class HccAuthorityNoStoreStartupFilter : Microsoft.AspNetCore.Hosting.IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use(HccAuthorityBoundary.NoStoreAsync);
        next(app);
    };
}
