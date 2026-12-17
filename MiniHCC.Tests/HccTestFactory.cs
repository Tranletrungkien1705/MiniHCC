using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;

namespace MiniHCC.Tests;

public sealed class HccTestFactory : WebApplicationFactory<Program>
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"minihcc_test_{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:DefaultConnection", $"Data Source={_dbPath}");
        Environment.SetEnvironmentVariable("CONNECTION_STRING", $"Data Source={_dbPath}");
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
            Environment.SetEnvironmentVariable("CONNECTION_STRING", null);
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
