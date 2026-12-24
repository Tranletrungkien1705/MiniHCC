using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using MiniHCC.Data;
using MiniHCC.Models;
using MiniHCC.Services;
using VinaCore.Core.Consent;
using Xunit;

namespace MiniHCC.Tests;

public class SeedAdminTests
{
    [Fact]
    public async Task QuanTri_ChiTaoTuBienMoiTruong_KhoiDongLaiKhongGhiDeTaiKhoanDaCo()
    {
        using var factory = new HccTestFactory();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await HccSeeder.SeedAsync(db);

        await HccSeeder.UpsertGlobalAdminsAsync(db, "quantri@thu.vn", null);
        Assert.False(await db.AppUsers.AnyAsync(u => u.Email == "quantri@thu.vn"));

        await HccSeeder.UpsertGlobalAdminsAsync(db, "QuanTri@thu.vn; quantri@thu.vn", "Mk-ban-dau-1");
        var user = await db.AppUsers.SingleAsync(u => u.Email == "quantri@thu.vn");
        Assert.Equal(("Admin", true), (user.Role, user.FlagActive));
        Assert.True(HccAuthService.VerifyPassword("Mk-ban-dau-1", user.PasswordHash));

        user.PasswordHash = HccAuthService.HashPassword("Mk-moi-2");
        user.Role = "User";
        user.FlagActive = false;
        await db.SaveChangesAsync();
        var before = await db.AppUsers.AsNoTracking().OrderBy(u => u.Email).Select(u => u.Email + u.PasswordHash + u.Role + u.FlagActive).ToListAsync();
        for (var i = 0; i < 2; i++)
        {
            await HccSeeder.SeedAsync(db);
            await HccSeeder.UpsertGlobalAdminsAsync(db, "QuanTri@thu.vn; quantri@thu.vn", "Mk-ban-dau-1");
        }

        Assert.Equal(before, await db.AppUsers.AsNoTracking().OrderBy(u => u.Email).Select(u => u.Email + u.PasswordHash + u.Role + u.FlagActive).ToListAsync());
        Assert.True(HccAuthService.VerifyPassword("Mk-moi-2", user.PasswordHash));
    }

    [Theory]
    [InlineData(null)] // thiếu biến môi trường: tên mặc định của ASP.NET
    [InlineData("Staging")]
    [InlineData("Prodution")]
    public async Task TuDangKyTaiCho_BiTuChoi_KhiKhongPhaiMayThu(string? environment)
    {
        using var factory = new HccTestFactory();
        using var scope = factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<AppDbContext>();
        var env = new HostApplicationBuilder(new HostApplicationBuilderSettings { DisableDefaults = true, EnvironmentName = environment }).Environment;
        var auth = new HccAuthService(db, sp.GetRequiredService<VinaConsentStore>(), sp.GetRequiredService<IConfiguration>(), env);
        var (ok, code, _, _) = await auth.RegisterAsync(new RegisterRequest("tu.dang.ky@thu.vn", "Mk-thu-123", "Người Thử", null, null, null, true, false), null, null);
        Assert.False(ok);
        Assert.Equal("USE_MINISSO", code);
        Assert.False(await db.AppUsers.AnyAsync(u => u.Email == "tu.dang.ky@thu.vn"));
    }

    [Theory]
    [InlineData("https://minihcc-uwy3.onrender.com", true)]
    [InlineData("https://vinacore-minihcc.vercel.app", true)]
    [InlineData("https://minihcc-evil.onrender.com", false)]
    public async Task Cors_ChiNhanDiaChiCuaChinhApp(string origin, bool allowed)
    {
        using var factory = new HccTestFactory();
        using var client = factory.CreateClient();
        using var req = new HttpRequestMessage(HttpMethod.Get, "/healthz");
        req.Headers.Add("Origin", origin);
        Assert.Equal(allowed, (await client.SendAsync(req)).Headers.Contains("Access-Control-Allow-Origin"));
    }
}
