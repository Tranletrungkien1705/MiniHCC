using System.Net;
using System.Net.Http.Json;
using System.Net.Http.Headers;
using System.IdentityModel.Tokens.Jwt;
using Microsoft.IdentityModel.Tokens;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MiniHCC.Data;
using MiniHCC.Models;
using MiniHCC.Services;
using Xunit;

namespace MiniHCC.Tests;

// Synthetic identities only. No real token, remote provider, grants, or customer data.
[Collection("HccAuthorityR3Isolated")]
public sealed class HccDealerAuthorityR3Tests
{
    private const string Central = "https://minisso-pw2f.onrender.com";
    private const string Audience = "zz-hcc-fixture";
    private const string A = "ZZ-DEALER-A", B = "ZZ-DEALER-B", Tenant = "ZZ-TENANT";
    private const string LocalId = "02000000000040008000000000000001";
    private const string LocalBId = "02000000000040008000000000000004";
    private const string CentralId = "02000000-0000-4000-8000-000000000002";
    private const string HqId = "02000000-0000-4000-8000-000000000003";

    private static HccAuthorityOptions Configuration() => new()
    {
        Mode = "Enforce", MappingVersion = "SYNTHETIC-UNDEPLOYED", MiniSsoAudience = Audience,
        Grants = [
            new() { Issuer = "MiniHCC", Subject = LocalId, Tenant = A, Role = "CareAgent", Kind = "Dealer", DealerCode = A,
                Actions = [HccReadAction.Complaints, HccReadAction.Garage] },
            new() { Issuer = "MiniHCC", Subject = LocalBId, Tenant = B, Role = "CareAgent", Kind = "Dealer", DealerCode = B,
                Actions = [HccReadAction.Complaints, HccReadAction.Garage] },
            new() { Issuer = Central, Subject = CentralId, Tenant = Tenant, Role = "Dealer", Kind = "Dealer", DealerCode = B,
                Actions = [HccReadAction.Complaints, HccReadAction.Garage] },
            new() { Issuer = Central, Subject = HqId, Tenant = Tenant, Role = "Manager", Kind = "Hq", DealerCode = A,
                Actions = [HccReadAction.Complaints] },
            new() { Issuer = Central, Subject = HqId, Tenant = Tenant, Role = "Manager", Kind = "Hq", DealerCode = B,
                Actions = [HccReadAction.Garage] }
        ]
    };

    private static ClaimsPrincipal Actor(string fixture)
    {
        if (fixture == "anonymous") return new(new ClaimsIdentity());
        var local = fixture.StartsWith("local", StringComparison.Ordinal);
        var hq = fixture.StartsWith("hq", StringComparison.Ordinal);
        var sub = local ? LocalId : hq ? HqId : CentralId;
        var tenant = local ? A : Tenant;
        var role = local ? "CareAgent" : hq ? "Manager" : "Dealer";
        if (fixture == "hq-wrong-role") role = "Admin";
        if (fixture == "central-wrong-tenant") tenant = A;
        if (fixture == "central-unknown") sub = "02000000-0000-4000-8000-000000000099";
        var claims = new List<Claim> { new("iss", local ? "MiniHCC" : Central), new("sub", sub), new("tenant", tenant), new("role", role),
            new("aud", local ? "MiniHCC" : fixture == "central-wrong-aud" ? "zz-other" : Audience) };
        if (local) claims.Add(new("dealer_code", fixture == "local-wrong-dealer" ? B : A));
        else
        {
            claims.Add(new("client_id", Audience));
            claims.Add(new("sid", "02000000-0000-4000-8000-000000000090"));
            if (fixture != "central-no-app") claims.Add(new("app_access", fixture == "central-all" ? "ALL" : "MiniHCC"));
        }
        if (fixture == "central-conflict-sub") claims.Add(new("sub", HqId));
        if (fixture == "central-conflict-tenant") claims.Add(new("tenant", A));
        if (fixture == "central-conflict-dealer") claims.Add(new("dealer_code", A));
        if (fixture == "central-wrong-issuer") claims.Add(new("iss", "https://other.fixture.invalid"));
        return new(new ClaimsIdentity(claims, "SyntheticOnly", "name", "role"));
    }

    private static async Task SeedSynthetic(AppDbContext db)
    {
        db.MstDealers.AddRange(new MstDealer { DealerCode = A, DealerName = "Synthetic A" }, new MstDealer { DealerCode = B, DealerName = "Synthetic B" });
        db.AppUsers.Add(new AppUser { Id = LocalId, UserCode = "ZZ-LOCAL", Email = "zz-local@fixture.invalid", FullName = "Synthetic Local",
            Role = "CareAgent", DealerCode = A, FlagActive = true });
        db.AppUsers.Add(new AppUser { Id = LocalBId, UserCode = "ZZ-LOCAL-B", Email = "zz-local-b@fixture.invalid", FullName = "Synthetic Local B", Role = "CareAgent", DealerCode = B, FlagActive = true });
        db.HccComplaints.AddRange(
            new HccComplaint { ComplaintCodeSys = "ZZ-C-A", ComplaintCode = "ZZ-C-A", DealerCode = A, DealerCodeAssign = A, ComplaintStatus = "P", CustomerName = "Synthetic A" },
            new HccComplaint { ComplaintCodeSys = "ZZ-C-B", ComplaintCode = "ZZ-C-B", DealerCode = B, DealerCodeAssign = A, ComplaintStatus = "P", CustomerName = "Synthetic B" });
        db.SerCustomerCars.AddRange(
            new SerCustomerCar { CustomerCode = "ZZ-G-A", DealerCode = A, CustomerName = "Synthetic A", VIN = "ZZ-VIN-A", PlateNo = "ZZ-PLATE-A" },
            new SerCustomerCar { CustomerCode = "ZZ-G-B", DealerCode = B, CustomerName = "Synthetic B", VIN = "ZZ-VIN-B", PlateNo = "ZZ-PLATE-B" });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task ExplicitIdentityDealerActionOnly_NoWildcardOrStaleLocalAccount()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        await SeedSynthetic(db);
        var cfg = Configuration();
        async Task<HccReadDecision> Find(string actor, string action, string? selected = null) =>
            await HccDealerAuthority.ResolveAsync(Actor(actor), cfg, Central, action, selected, db, new SyntheticProof(), default);
        Assert.Equal(A, (await Find("local", HccReadAction.Complaints)).DealerCode);
        Assert.False((await HccDealerAuthority.ResolveAsync(Actor("central"), cfg, Central, HccReadAction.Garage, null, db, new DenyHccCentralAuthorityProof(), default)).Allowed);
        foreach (var mode in new[] { "inactive", "stale", "wrong-sub", "wrong-challenge", "unknown", "throws" })
            Assert.False((await HccDealerAuthority.ResolveAsync(Actor("central"), cfg, Central, HccReadAction.Garage, null, db, new SyntheticProof(mode), default)).Allowed, mode);
        Assert.Equal(B, (await Find("central", HccReadAction.Garage)).DealerCode);
        Assert.Equal(A, (await Find("hq", HccReadAction.Complaints, A)).DealerCode);
        Assert.Equal(B, (await Find("hq", HccReadAction.Garage, B)).DealerCode);
        foreach (var test in new[] { "central-all", "central-no-app", "central-wrong-tenant", "central-wrong-aud", "central-unknown",
                 "central-conflict-sub", "central-conflict-tenant", "central-conflict-dealer", "central-wrong-issuer", "local-wrong-dealer", "hq-wrong-role" })
            Assert.False((await Find(test, HccReadAction.Complaints, test.StartsWith("hq", StringComparison.Ordinal) ? A : null)).Allowed, test);
        Assert.Equal(401, (await Find("anonymous", HccReadAction.Complaints)).Status);
        Assert.False((await Find("local", HccReadAction.Complaints, B)).Allowed);
        Assert.False((await Find("central", HccReadAction.Garage, A)).Allowed);
        Assert.False((await Find("hq", HccReadAction.Complaints)).Allowed);
        Assert.False((await Find("hq", HccReadAction.Complaints, B)).Allowed);
        Assert.False((await Find("hq", HccReadAction.Garage, A)).Allowed);
        Assert.False((await Find("hq", HccReadAction.Garage, "*")).Allowed);
        Assert.False((await Find("local", HccReadAction.Garage, A.ToLowerInvariant())).Allowed);
        cfg.Grants = [.. cfg.Grants, cfg.Grants[0]];
        Assert.Equal(503, (await Find("local", HccReadAction.Garage)).Status);
        cfg = Configuration();
        var u = await db.AppUsers.SingleAsync(x => x.Id == LocalId);
        u.DealerCode = B; await db.SaveChangesAsync();
        Assert.False((await Find("local", HccReadAction.Garage)).Allowed);
        u.DealerCode = A; u.Role = "Admin"; await db.SaveChangesAsync();
        Assert.False((await Find("local", HccReadAction.Garage)).Allowed);
        u.Role = "CareAgent"; u.FlagActive = false; await db.SaveChangesAsync();
        Assert.False((await Find("local", HccReadAction.Garage)).Allowed);
        var dealer = await db.MstDealers.SingleAsync(x => x.DealerCode == B);
        dealer.FlagActive = false; await db.SaveChangesAsync();
        Assert.False((await Find("central", HccReadAction.Garage)).Allowed);
        Assert.False((await Find("hq", HccReadAction.Garage, B)).Allowed);
    }

    private sealed class SyntheticProof(string mode = "current") : IHccCentralAuthorityProof
    {
        public Task<HccCentralProofEvidence?> VerifyCurrentAsync(HccCentralProofRequest request, CancellationToken ct)
        {
            if (mode == "throws") throw new InvalidOperationException("synthetic unavailable");
            if (mode == "unknown") return Task.FromResult<HccCentralProofEvidence?>(null);
            var echoed = mode == "wrong-sub" ? request with { Subject = HqId } : mode == "wrong-challenge" ? request with { Challenge = Guid.NewGuid() } : request;
            return Task.FromResult<HccCentralProofEvidence?>(new(echoed, mode != "inactive",
                mode == "stale" ? DateTimeOffset.UtcNow.AddMinutes(-5) : DateTimeOffset.UtcNow));
        }
    }

    // Every network request via native shared auth transport goes to this in-memory handler,
    // never a real socket. Local JWTs are intentionally synthetic and use HccTestFactory key.
    private sealed class FixtureOutboundFactory : IHttpClientFactory
    {
        public int Known, Unknown;
        public bool Active = true;
        public HttpClient CreateClient(string name) => new(new Handler(this));
        private sealed class Handler(FixtureOutboundFactory owner) : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken ct)
            {
                var u = req.RequestUri;
                if (u is { IsAbsoluteUri: true } && u.Scheme == "https" &&
                    u.Host is ("minisso-pw2f.onrender.com" or "vinacore-minisso.vercel.app") &&
                    u.AbsolutePath == "/api/auth/session-status" && req.Method == HttpMethod.Get)
                {
                    var q = QueryHelpers.ParseQuery(u.Query);
                    if (q.Count == 2 && q.TryGetValue("uid", out var uid) && uid.Count == 1 &&
                        (uid[0] == LocalId || uid[0] == LocalBId) &&
                        q.TryGetValue("sid", out var sid) && sid.Count == 1 && Guid.TryParse(sid[0], out _))
                    {
                        Interlocked.Increment(ref owner.Known);
                        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                        {
                            Content = new StringContent(owner.Active ? "{\"active\":true}" : "{\"active\":false,\"reason\":\"synthetic_revoked\"}", Encoding.UTF8, "application/json")
                        });
                    }
                }
                Interlocked.Increment(ref owner.Unknown);
                throw new HttpRequestException("fixture blocks all other outbound requests");
            }
        }
    }

    private static Dictionary<string, string?> Settings(string mode)
    {
        var cfg = Configuration();
        var settings = new Dictionary<string, string?>
        {
            ["HccAuthority:Mode"] = mode, ["HccAuthority:MappingVersion"] = cfg.MappingVersion, ["HccAuthority:MiniSsoAudience"] = cfg.MiniSsoAudience
        };
        for (var i = 0; i < cfg.Grants.Length; i++)
        {
            var g = cfg.Grants[i]; var k = $"HccAuthority:Grants:{i}:";
            settings[k + "Issuer"] = g.Issuer; settings[k + "Subject"] = g.Subject; settings[k + "Tenant"] = g.Tenant;
            settings[k + "Role"] = g.Role; settings[k + "Kind"] = g.Kind; settings[k + "DealerCode"] = g.DealerCode;
            for (var j = 0; j < g.Actions.Length; j++) settings[k + $"Actions:{j}"] = g.Actions[j];
        }
        return settings;
    }

    // WebApplicationFactory's ConfigureAppConfiguration is applied after Program's early immutable
    // boot capture. Native process configuration is the real startup path; mutate only this synthetic
    // test process, never the canonical app or deployment, and restore after factory disposal.
    private sealed class SyntheticBootModeEnvironment : IDisposable
    {
        private const string Key = "HccAuthority__Mode";
        private readonly string? _previous;
        public SyntheticBootModeEnvironment(string mode)
        {
            if (mode is not ("Enforce" or "Off" or "Invalid"))
                throw new ArgumentOutOfRangeException(nameof(mode));
            _previous = Environment.GetEnvironmentVariable(Key);
            Assert.Null(_previous); // isolated runner never inherits authority configuration
            Environment.SetEnvironmentVariable(Key, mode);
        }
        public void Dispose() => Environment.SetEnvironmentVariable(Key, _previous);
    }

    [Theory]
    [InlineData("Enforce")]
    [InlineData("Off")]
    [InlineData("Invalid")]
    public async Task RealSyntheticLocalJwt_NativePipeline_AndEarlyRbac403NoStoreOnlyEnforce(string mode)
    {
        // Runner prerequisite: isolated child process env VINACORE_APPCODE=MiniHCC and
        // VINACORE_APPCODE_STRICT=false; SSO_AUTHORITY exact native default, no live auth secrets.
        Assert.Equal("MINIHCC", VinaCore.Core.Security.VinaScreenRbacEndpoints.ResolveAppCode());
        Assert.False(string.Equals(Environment.GetEnvironmentVariable("VINACORE_APPCODE_STRICT"), "true", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(Central, Environment.GetEnvironmentVariable("SSO_AUTHORITY") ?? Central);
        using var bootMode = new SyntheticBootModeEnvironment(mode);
        using var baseFactory = new HccTestFactory();
        var outbound = new FixtureOutboundFactory();
        using var factory = baseFactory.WithWebHostBuilder(b =>
        {
            b.ConfigureAppConfiguration((_, c) => c.AddInMemoryCollection(Settings(mode)));
            b.ConfigureTestServices(s =>
            {
                s.RemoveAll<IHttpClientFactory>();
                s.AddSingleton<IHttpClientFactory>(outbound);
            });
        });
        using var http = factory.CreateClient(new() { AllowAutoRedirect = false, HandleCookies = false });
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await SeedSynthetic(db);
        Assert.IsType<DenyHccCentralAuthorityProof>(scope.ServiceProvider.GetRequiredService<IHccCentralAuthorityProof>());
        Assert.Equal(mode, scope.ServiceProvider.GetRequiredService<HccAuthorityRuntimeMode>().Value);
        var auth = scope.ServiceProvider.GetRequiredService<HccAuthService>();
        var aUser = await db.AppUsers.SingleAsync(x => x.Id == LocalId);
        var bUser = await db.AppUsers.SingleAsync(x => x.Id == LocalBId);
        // Real native LocalJwt signatures with only test key and synthetic local DB identity.
        var tokenA = auth.GenerateJwt(aUser);
        var tokenB = auth.GenerateJwt(bUser);
        string WrongAppToken()
        {
            var parsed = new JwtSecurityTokenHandler().ReadJwtToken(auth.GenerateJwt(aUser));
            var claims = parsed.Claims.Where(c => c.Type is not ("iss" or "aud" or "exp" or "nbf" or "iat" or "sid"))
                .Append(new Claim("sid", Guid.NewGuid().ToString("N"))).Append(new Claim("app_access", "ZZ-OTHER-APP"));
            return new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken("MiniHCC", "MiniHCC", claims,
                expires: DateTime.UtcNow.AddMinutes(10), signingCredentials: new SigningCredentials(auth.GetSigningKey(), SecurityAlgorithms.HmacSha256)));
        }
        static bool AuthorityNoStore(HttpResponseMessage r) =>
            r.Headers.CacheControl is { Private: true, NoStore: true, MaxAge: { } age } && age == TimeSpan.Zero;
        async Task<HttpResponseMessage> Call(string? token, string path, string method = "GET")
        {
            using var req = new HttpRequestMessage(new HttpMethod(method), path);
            if (token is not null) req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            if (method is "POST" or "PUT" or "PATCH") req.Content = new StringContent("{\"dealerCode\":\"ZZ-DEALER-B\",\"customerName\":\"Synthetic only\"}", Encoding.UTF8, "application/json");
            return await http.SendAsync(req);
        }
        async Task Deny(string? token, string path, string method = "GET", HttpStatusCode expected = HttpStatusCode.Forbidden)
        {
            using var r = await Call(token, path, method);
            Assert.Equal(expected, r.StatusCode);
            Assert.True(AuthorityNoStore(r), path);
            Assert.DoesNotContain("ZZ-C-B", await r.Content.ReadAsStringAsync());
        }
        async Task Read(string token, string path, string field, string seen, string hidden)
        {
            using var r = await Call(token, path);
            Assert.Equal(HttpStatusCode.OK, r.StatusCode);
            Assert.Equal(mode == "Enforce", AuthorityNoStore(r));
            using var body = JsonDocument.Parse(await r.Content.ReadAsStringAsync());
            var rows = body.RootElement.EnumerateArray().ToArray();
            Assert.Contains(rows, row => row.GetProperty(field).GetString() == seen);
            if (mode == "Enforce")
            {
                Assert.Single(rows);
                Assert.DoesNotContain(hidden, body.RootElement.GetRawText());
            }
            else Assert.Contains(hidden, body.RootElement.GetRawText()); // synthetic Off legacy baseline only
        }
        var beforeComplaints = await db.HccComplaints.AsNoTracking().CountAsync();
        var beforeCars = await db.SerCustomerCars.AsNoTracking().CountAsync();
        var beforeTickets = await db.EtTickets.AsNoTracking().CountAsync();
        if (mode == "Invalid")
        {
            // Valid mapping values were present at boot; editing live Mode cannot activate the immutable invalid host.
            scope.ServiceProvider.GetRequiredService<IConfiguration>()["HccAuthority:Mode"] = "Enforce";
            using var denied = await Call(tokenA, "/api/complaints");
            Assert.Equal(HttpStatusCode.ServiceUnavailable, denied.StatusCode);
            Assert.True(AuthorityNoStore(denied));
            Assert.Contains("HCC_AUTHORITY_UNAVAILABLE", await denied.Content.ReadAsStringAsync());
            using var invalidHealth = await Call(null, "/healthz");
            Assert.Equal(HttpStatusCode.OK, invalidHealth.StatusCode);
            Assert.True(outbound.Known > 0);
            Assert.Equal(0, outbound.Unknown);
            return;
        }
        if (mode == "Off")
            scope.ServiceProvider.GetRequiredService<IConfiguration>()["HccAuthority:Mode"] = "Enforce"; // still legacy until restart
        await Read(tokenA, "/api/complaints?status=P", "complaintCode", "ZZ-C-A", "ZZ-C-B");
        await Read(tokenA, "/api/garage", "customerCode", "ZZ-G-A", "ZZ-G-B");
        await Read(tokenB, "/api/complaints", "complaintCode", "ZZ-C-B", "ZZ-C-A");
        // This must be the genuine native early RBAC short-circuit, not a downstream authority deny.
        using (var early = await Call(WrongAppToken(), "/api/complaints"))
        {
            Assert.Equal(HttpStatusCode.Forbidden, early.StatusCode);
            Assert.Contains("FORBIDDEN_BY_RBAC", await early.Content.ReadAsStringAsync());
            Assert.Equal(mode == "Enforce", AuthorityNoStore(early));
        }
        if (mode == "Enforce")
        {
            await Deny(tokenA, "/api/complaints?dealerCode=ZZ-DEALER-B");
            await Deny(tokenA, "/api/complaints?dealerCode=ZZ-DEALER-A&dealerCode=ZZ-DEALER-B", expected: HttpStatusCode.BadRequest);
            await Deny(tokenA, "/api/garage?tenant=ZZ-DEALER-B", expected: HttpStatusCode.BadRequest);
            await Deny(null, "/api/complaints", expected: HttpStatusCode.Unauthorized);
            foreach (var path in new[] { "/api/dashboard", "/api/tickets", "/api/callbacks", "/api/care72h", "/api/appointments", "/api/noshows",
                     "/api/masters/dealers", "/api/zalo-templates", "/api/export/excel", "/api/export/pdf", "/api/record-media/vin",
                     "/api/v1/copilot/meta", "/api/v1/copilot/history", "/api/v1/vina-media/", "/api/v1/vina-media/file/00000000-0000-0000-0000-000000000001",
                     "/api/v1/mesh/events/inbox", "/api/v1/saved-views/" })
                await Deny(tokenA, path);
            foreach (var (method, path) in new[] { ("POST", "/api/complaints"), ("PATCH", "/api/complaints/ZZ-C-B/status"), ("POST", "/api/garage"),
                     ("POST", "/api/v1/copilot/confirm/00000000-0000-0000-0000-000000000001"), ("PUT", "/api/record-media/vin/ZZ-VIN-B"),
                     ("POST", "/api/export/table.xlsx"), ("POST", "/api/v1/mesh/events/receive"), ("POST", "/api/v1/vina-media/upload") })
                await Deny(tokenA, path, method);
            // DB revalidation despite old still-valid signed JWT (no authority from stale role/dealer).
            aUser.Role = "Admin"; await db.SaveChangesAsync(); await Deny(tokenA, "/api/garage");
            aUser.Role = "CareAgent"; aUser.DealerCode = B; await db.SaveChangesAsync(); await Deny(tokenA, "/api/garage");
            aUser.DealerCode = A; aUser.FlagActive = false; await db.SaveChangesAsync(); await Deny(tokenA, "/api/garage");
            // Native central revocation can strip local credentials too; keep it rather than bypass.
            outbound.Active = false;
            await Deny(auth.GenerateJwt(bUser), "/api/garage", expected: HttpStatusCode.Unauthorized);
            Assert.Equal(beforeComplaints, await db.HccComplaints.AsNoTracking().CountAsync());
            Assert.Equal(beforeCars, await db.SerCustomerCars.AsNoTracking().CountAsync());
            Assert.Equal(beforeTickets, await db.EtTickets.AsNoTracking().CountAsync());
        }
        using var health = await Call(null, "/healthz");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        Assert.True(outbound.Known > 0);
        Assert.Equal(0, outbound.Unknown);
    }
}

[CollectionDefinition("HccAuthorityR3Isolated", DisableParallelization = true)]
public sealed class HccAuthorityR3IsolatedCollection { }
