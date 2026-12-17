using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MiniHCC.Data;
using MiniHCC.Models;

namespace MiniHCC.Endpoints;

public static class MasterEndpoints
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    public static IEndpointRouteBuilder MapMasterEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/masters").RequireAuthorization();

        group.MapGet("/{entity}", async (string entity, AppDbContext db, CancellationToken ct) =>
        {
            return entity.ToLowerInvariant() switch
            {
                "dealers" => Results.Ok(await db.MstDealers.AsNoTracking().OrderBy(x => x.DealerCode).ToListAsync(ct)),
                "dealer-locations" => Results.Ok(await db.MstDealerLocations.AsNoTracking().OrderBy(x => x.DealerLocationCode).ToListAsync(ct)),
                "car-models" => Results.Ok(await db.MstCarModels.AsNoTracking().OrderBy(x => x.ModelCode).ToListAsync(ct)),
                "appointment-types" => Results.Ok(await db.MstAppointmentTypes.AsNoTracking().OrderBy(x => x.AppointmentType).ToListAsync(ct)),
                "complaint-groups" => Results.Ok(await db.MstComplaintGroupTypes.AsNoTracking().OrderBy(x => x.ComplaintGroupType).ToListAsync(ct)),
                "complaint-tags" => Results.Ok(await db.MstComplaintTags.AsNoTracking().OrderBy(x => x.ComplaintTagCode).ToListAsync(ct)),
                "customer-sources" => Results.Ok(await db.MstCustomerSources.AsNoTracking().OrderBy(x => x.CustomerSourceCode).ToListAsync(ct)),
                "customer-tags" => Results.Ok(await db.MstCustomerTags.AsNoTracking().OrderBy(x => x.CustomerTagCode).ToListAsync(ct)),
                "trademarks" => Results.Ok(await db.MstTradeMarks.AsNoTracking().OrderBy(x => x.TradeMarkCode).ToListAsync(ct)),
                "sys-configs" => Results.Ok(await db.MstSysConfigs.AsNoTracking().OrderBy(x => x.ConfigKey).ToListAsync(ct)),
                _ => Results.NotFound(new { error = "UNKNOWN_MASTER", message = $"Không hỗ trợ danh mục '{entity}'." })
            };
        });

        group.MapPost("/{entity}", async (string entity, JsonElement body, HttpContext http, AppDbContext db, CancellationToken ct) =>
        {
            if (http.User.IsInRole("Guest")) return Results.Forbid();
            if (entity.Equals("sys-configs", StringComparison.OrdinalIgnoreCase) && !HasMasterAdminRole(http.User))
                return Results.Forbid();
            switch (entity.ToLowerInvariant())
            {
                case "dealers": return await SaveNew(db, db.MstDealers, Deserialize<MstDealer>(body), x => x.Id = NewId(x.Id), ct);
                case "dealer-locations": return await SaveNew(db, db.MstDealerLocations, Deserialize<MstDealerLocation>(body), x => x.Id = NewId(x.Id), ct);
                case "car-models": return await SaveNew(db, db.MstCarModels, Deserialize<MstCarModel>(body), x => x.Id = NewId(x.Id), ct);
                case "appointment-types": return await SaveNew(db, db.MstAppointmentTypes, Deserialize<MstAppointmentType>(body), x => x.Id = NewId(x.Id), ct);
                case "complaint-groups": return await SaveNew(db, db.MstComplaintGroupTypes, Deserialize<MstComplaintGroupType>(body), x => x.Id = NewId(x.Id), ct);
                case "complaint-tags": return await SaveNew(db, db.MstComplaintTags, Deserialize<MstComplaintTag>(body), x => x.Id = NewId(x.Id), ct);
                case "customer-sources": return await SaveNew(db, db.MstCustomerSources, Deserialize<MstCustomerSource>(body), x => x.Id = NewId(x.Id), ct);
                case "customer-tags": return await SaveNew(db, db.MstCustomerTags, Deserialize<MstCustomerTag>(body), x => x.Id = NewId(x.Id), ct);
                case "trademarks": return await SaveNew(db, db.MstTradeMarks, Deserialize<MstTradeMark>(body), x => x.Id = NewId(x.Id), ct);
                case "sys-configs": return await SaveNew(db, db.MstSysConfigs, Deserialize<MstSysConfig>(body), x => x.Id = NewId(x.Id), ct);
                default: return Results.NotFound();
            }
        }).RequireAuthorization();

        group.MapPut("/{entity}/{id}", async (string entity, string id, JsonElement body, HttpContext http, AppDbContext db, CancellationToken ct) =>
        {
            if (http.User.IsInRole("Guest")) return Results.Forbid();
            if (entity.Equals("sys-configs", StringComparison.OrdinalIgnoreCase) && !HasMasterAdminRole(http.User))
                return Results.Forbid();
            switch (entity.ToLowerInvariant())
            {
                case "dealers":
                {
                    var cur = await db.MstDealers.FirstOrDefaultAsync(x => x.Id == id || x.DealerCode == id, ct);
                    if (cur is null) return Results.NotFound();
                    var p = Deserialize<MstDealer>(body);
                    cur.DealerName = p.DealerName; cur.Region = p.Region; cur.ProvinceName = p.ProvinceName;
                    cur.Hotline = p.Hotline; cur.ServiceBayCount = p.ServiceBayCount; cur.ManagerName = p.ManagerName;
                    cur.Email = p.Email; cur.FlagActive = p.FlagActive;
                    await db.SaveChangesAsync(ct);
                    return Results.Ok(cur);
                }
                case "dealer-locations":
                {
                    var cur = await db.MstDealerLocations.FirstOrDefaultAsync(x => x.Id == id || x.DealerLocationCode == id, ct);
                    if (cur is null) return Results.NotFound();
                    var p = Deserialize<MstDealerLocation>(body);
                    cur.DealerCode = p.DealerCode; cur.DealerLocationName = p.DealerLocationName;
                    cur.DealerAddress = p.DealerAddress; cur.DealerType = p.DealerType; cur.FlagActive = p.FlagActive;
                    await db.SaveChangesAsync(ct);
                    return Results.Ok(cur);
                }
                case "car-models":
                {
                    var cur = await db.MstCarModels.FirstOrDefaultAsync(x => x.Id == id || x.ModelCode == id, ct);
                    if (cur is null) return Results.NotFound();
                    var p = Deserialize<MstCarModel>(body);
                    cur.ModelName = p.ModelName; cur.Segment = p.Segment; cur.TradeMarkCode = p.TradeMarkCode;
                    cur.TradeMarkName = p.TradeMarkName; cur.FlagComplaint = p.FlagComplaint; cur.FlagActive = p.FlagActive;
                    await db.SaveChangesAsync(ct);
                    return Results.Ok(cur);
                }
                case "appointment-types":
                {
                    var cur = await db.MstAppointmentTypes.FirstOrDefaultAsync(x => x.Id == id || x.AppointmentType == id, ct);
                    if (cur is null) return Results.NotFound();
                    var p = Deserialize<MstAppointmentType>(body);
                    cur.AppointmentTypeName = p.AppointmentTypeName; cur.DefaultDurationMin = p.DefaultDurationMin;
                    cur.Remark = p.Remark; cur.FlagActive = p.FlagActive;
                    await db.SaveChangesAsync(ct);
                    return Results.Ok(cur);
                }
                case "complaint-groups":
                {
                    var cur = await db.MstComplaintGroupTypes.FirstOrDefaultAsync(x => x.Id == id || x.ComplaintGroupType == id, ct);
                    if (cur is null) return Results.NotFound();
                    var p = Deserialize<MstComplaintGroupType>(body);
                    cur.ComplaintGroupTypeName = p.ComplaintGroupTypeName; cur.DefaultSlaHours = p.DefaultSlaHours;
                    cur.Remark = p.Remark; cur.FlagActive = p.FlagActive;
                    await db.SaveChangesAsync(ct);
                    return Results.Ok(cur);
                }
                case "complaint-tags":
                {
                    var cur = await db.MstComplaintTags.FirstOrDefaultAsync(x => x.Id == id || x.ComplaintTagCode == id, ct);
                    if (cur is null) return Results.NotFound();
                    var p = Deserialize<MstComplaintTag>(body);
                    cur.ComplaintTagName = p.ComplaintTagName; cur.SeverityWeight = p.SeverityWeight;
                    cur.Remark = p.Remark; cur.FlagActive = p.FlagActive;
                    await db.SaveChangesAsync(ct);
                    return Results.Ok(cur);
                }
                case "customer-sources":
                {
                    var cur = await db.MstCustomerSources.FirstOrDefaultAsync(x => x.Id == id || x.CustomerSourceCode == id, ct);
                    if (cur is null) return Results.NotFound();
                    var p = Deserialize<MstCustomerSource>(body);
                    cur.CustomerSourceName = p.CustomerSourceName; cur.ChannelCategory = p.ChannelCategory;
                    cur.Remark = p.Remark; cur.FlagActive = p.FlagActive;
                    await db.SaveChangesAsync(ct);
                    return Results.Ok(cur);
                }
                case "customer-tags":
                {
                    var cur = await db.MstCustomerTags.FirstOrDefaultAsync(x => x.Id == id || x.CustomerTagCode == id, ct);
                    if (cur is null) return Results.NotFound();
                    var p = Deserialize<MstCustomerTag>(body);
                    cur.CustomerTagName = p.CustomerTagName; cur.BadgeColor = p.BadgeColor;
                    cur.Remark = p.Remark; cur.FlagActive = p.FlagActive;
                    await db.SaveChangesAsync(ct);
                    return Results.Ok(cur);
                }
                case "trademarks":
                {
                    var cur = await db.MstTradeMarks.FirstOrDefaultAsync(x => x.Id == id || x.TradeMarkCode == id, ct);
                    if (cur is null) return Results.NotFound();
                    var p = Deserialize<MstTradeMark>(body);
                    cur.TradeMarkName = p.TradeMarkName; cur.CountryOrigin = p.CountryOrigin; cur.FlagActive = p.FlagActive;
                    await db.SaveChangesAsync(ct);
                    return Results.Ok(cur);
                }
                case "sys-configs":
                {
                    var cur = await db.MstSysConfigs.FirstOrDefaultAsync(x => x.Id == id || x.ConfigKey == id, ct);
                    if (cur is null) return Results.NotFound();
                    var p = Deserialize<MstSysConfig>(body);
                    cur.ConfigGroup = p.ConfigGroup; cur.ConfigValue = p.ConfigValue;
                    cur.Description = p.Description; cur.FlagActive = p.FlagActive;
                    await db.SaveChangesAsync(ct);
                    return Results.Ok(cur);
                }
                default: return Results.NotFound();
            }
        }).RequireAuthorization();

        group.MapDelete("/{entity}/{id}", async (string entity, string id, HttpContext http, AppDbContext db, CancellationToken ct) =>
        {
            if (!HasMasterAdminRole(http.User)) return Results.Forbid();
            switch (entity.ToLowerInvariant())
            {
                case "dealers": return await RemoveBy(db, db.MstDealers, x => x.Id == id || x.DealerCode == id, ct);
                case "dealer-locations": return await RemoveBy(db, db.MstDealerLocations, x => x.Id == id || x.DealerLocationCode == id, ct);
                case "car-models": return await RemoveBy(db, db.MstCarModels, x => x.Id == id || x.ModelCode == id, ct);
                case "appointment-types": return await RemoveBy(db, db.MstAppointmentTypes, x => x.Id == id || x.AppointmentType == id, ct);
                case "complaint-groups": return await RemoveBy(db, db.MstComplaintGroupTypes, x => x.Id == id || x.ComplaintGroupType == id, ct);
                case "complaint-tags": return await RemoveBy(db, db.MstComplaintTags, x => x.Id == id || x.ComplaintTagCode == id, ct);
                case "customer-sources": return await RemoveBy(db, db.MstCustomerSources, x => x.Id == id || x.CustomerSourceCode == id, ct);
                case "customer-tags": return await RemoveBy(db, db.MstCustomerTags, x => x.Id == id || x.CustomerTagCode == id, ct);
                case "trademarks": return await RemoveBy(db, db.MstTradeMarks, x => x.Id == id || x.TradeMarkCode == id, ct);
                case "sys-configs": return await RemoveBy(db, db.MstSysConfigs, x => x.Id == id || x.ConfigKey == id, ct);
                default: return Results.NotFound();
            }
        }).RequireAuthorization();

        return app;
    }

    private static bool HasMasterAdminRole(ClaimsPrincipal user) =>
        user.FindAll(ClaimTypes.Role).Concat(user.FindAll("role"))
            .Any(c => c.Value.Equals("Admin", StringComparison.OrdinalIgnoreCase)
                   || c.Value.Equals("DealerManager", StringComparison.OrdinalIgnoreCase));

    private static string NewId(string? id) => string.IsNullOrWhiteSpace(id) ? Guid.NewGuid().ToString("N") : id;

    private static T Deserialize<T>(JsonElement el) =>
        JsonSerializer.Deserialize<T>(el.GetRawText(), JsonOpts)
        ?? throw new InvalidOperationException($"Invalid {typeof(T).Name} payload.");

    private static async Task<IResult> SaveNew<T>(AppDbContext db, DbSet<T> set, T item, Action<T> init, CancellationToken ct) where T : class
    {
        init(item);
        set.Add(item);
        await db.SaveChangesAsync(ct);
        return Results.Ok(item);
    }

    private static async Task<IResult> RemoveBy<T>(AppDbContext db, DbSet<T> set, System.Linq.Expressions.Expression<Func<T, bool>> predicate, CancellationToken ct) where T : class
    {
        var item = await set.FirstOrDefaultAsync(predicate, ct);
        if (item is null) return Results.NotFound();
        set.Remove(item);
        await db.SaveChangesAsync(ct);
        return Results.Ok(new { deleted = true });
    }
}
