using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using MiniHCC.Data;

namespace MiniHCC.Endpoints
{
    /// <summary>Ảnh và tài liệu gắn với một bản ghi (dòng xe, thẻ, xe của khách): lưu ở máy chủ để mọi máy cùng thấy.</summary>
    public static class RecordMediaEndpoints
    {
        const int MaxChars = 1_500_000; // about 1 MB of file: the browser shrinks photos first, larger files go to the media vault

        public static void MapRecordMedia(this IEndpointRouteBuilder app)
        {
            app.MapGet("/api/record-media/{kind}", async (string kind, AppDbContext db, CancellationToken ct) =>
                Results.Ok(new
                {
                    items = await db.RecordMedia.AsNoTracking().Where(x => x.Kind == kind)
                        .Select(x => new { key = x.RecordKey, x.ImageUrl, x.MediaUrls }).ToListAsync(ct)
                })).RequireAuthorization();

            app.MapPut("/api/record-media/{kind}/{key}", async (string kind, string key, RecordMediaDto? dto, ClaimsPrincipal user, AppDbContext db, CancellationToken ct) =>
            {
                kind = kind.Trim(); key = key.Trim().ToUpperInvariant();
                if (dto is null || kind.Length is 0 or > 80 || key.Length is 0 or > 200) return Results.BadRequest(new { error = "Thiếu mã bản ghi." });
                var image = (dto.ImageUrl ?? "").Trim(); var media = (dto.MediaUrls ?? "").Trim();
                if (image.Length + media.Length > MaxChars) return Results.BadRequest(new { error = "Ảnh quá lớn, hãy chọn ảnh nhỏ hơn." });
                if ($"{image}\n{media}".Split(['\n', ';'], StringSplitOptions.TrimEntries).Any(u => u.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase) || u.StartsWith("data:text", StringComparison.OrdinalIgnoreCase)))
                    return Results.BadRequest(new { error = "Đường dẫn không hợp lệ." });
                var row = await db.RecordMedia.FirstOrDefaultAsync(x => x.Kind == kind && x.RecordKey == key, ct);
                if (row is null) db.RecordMedia.Add(row = new RecordMedia { Kind = kind, RecordKey = key });
                row.ImageUrl = image; row.MediaUrls = media; row.UpdatedAt = DateTime.UtcNow; row.UpdatedBy = user.Identity?.Name;
                await db.SaveChangesAsync(ct);
                return Results.Ok(new { key, row.ImageUrl, row.MediaUrls });
            }).RequireAuthorization();
        }
    }

    public sealed record RecordMediaDto(string? ImageUrl, string? MediaUrls);
}

namespace MiniHCC.Data
{
    public sealed class RecordMedia
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Kind { get; set; } = "";
        public string RecordKey { get; set; } = "";
        public string ImageUrl { get; set; } = "";
        public string MediaUrls { get; set; } = "";
        public DateTime UpdatedAt { get; set; }
        public string? UpdatedBy { get; set; }
    }
}
