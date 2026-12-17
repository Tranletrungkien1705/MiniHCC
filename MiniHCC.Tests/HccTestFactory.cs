using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;

namespace MiniHCC.Tests;

public sealed class HccTestFactory : WebApplicationFactory<Program>
{
    private static readonly string TestJwtSecret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"minihcc_test_{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:DefaultConnection", $"Data Source={_dbPath}");
        builder.UseSetting("Jwt:Secret", TestJwtSecret);
        Environment.SetEnvironmentVariable("AI_PROVIDER", "fallback");
        Environment.SetEnvironmentVariable("GEMINI_API_KEY", "");
        Environment.SetEnvironmentVariable("OPENAI_API_KEY", "");
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            SqliteConnection.ClearAllPools();
            try
            {
                if (File.Exists(_dbPath)) File.Delete(_dbPath);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[MiniHCC.Tests] HccTestFactory temp DB cleanup skipped: {ex.Message}");
            }
        }
    }
}
