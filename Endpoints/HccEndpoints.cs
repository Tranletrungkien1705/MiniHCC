using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using MiniHCC.Data;
using MiniHCC.Models;
using MiniHCC.Services;

namespace MiniHCC.Endpoints;

public static class HccEndpoints
{
    private static IResult? BadStatus(string? value, params string[] allowed) =>
        allowed.Contains(value) ? null : Results.BadRequest(new { error = "INVALID_STATUS", message = $"Trạng thái '{value}' không hợp lệ." });

    public static IEndpointRouteBuilder MapHccEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api");

        // --- Auth & Demo Role Switch ---
        api.MapPost("/auth/login", async (HttpContext http, LoginRequest req, HccAuthService auth, CancellationToken ct) =>
        {
            var res = await auth.LoginAsync(req, ct);
            if (!res.Ok || res.Data is null)
            {
                return Results.Json(new { error = res.ErrorCode, message = res.Message }, statusCode: StatusCodes.Status401Unauthorized);
            }
            http.Response.Cookies.Append("vc_access_token", res.Data.Token, new CookieOptions
            {
                HttpOnly = true,
                SameSite = SameSiteMode.Lax,
                Secure = http.Request.IsHttps,
                Expires = DateTimeOffset.UtcNow.AddDays(3),
                Path = "/"
            });
            return Results.Ok(res.Data);
        });

        api.MapPost("/auth/register", async (HttpContext http, RegisterRequest req, HccAuthService auth, CancellationToken ct) =>
        {
            var ip = http.Request.Headers["X-Forwarded-For"].FirstOrDefault() ?? http.Connection.RemoteIpAddress?.ToString();
            var ua = http.Request.Headers.UserAgent.ToString();
            var res = await auth.RegisterAsync(req, ip, ua, ct);
            if (!res.Ok || res.Data is null)
            {
                return Results.BadRequest(new { error = res.ErrorCode, message = res.Message });
            }
            http.Response.Cookies.Append("vc_access_token", res.Data.Token, new CookieOptions
            {
                HttpOnly = true,
                SameSite = SameSiteMode.Lax,
                Secure = http.Request.IsHttps,
                Expires = DateTimeOffset.UtcNow.AddDays(3),
                Path = "/"
            });
            return Results.Ok(res.Data);
        });

        api.MapGet("/auth/me", (HttpContext http) =>
        {
            if (http.User.Identity?.IsAuthenticated != true)
            {
                return Results.Ok(new
                {
                    authenticated = false,
                    user = new { userId = "guest", email = "", fullName = "Khách truy cập", role = "Guest", dealerCode = "" }
                });
            }
            return Results.Ok(new
            {
                authenticated = true,
                user = new
                {
                    userId = http.User.FindFirstValue("sub") ?? http.User.FindFirstValue(ClaimTypes.NameIdentifier),
                    email = http.User.FindFirstValue("email") ?? http.User.FindFirstValue(ClaimTypes.Email),
                    fullName = http.User.Identity?.Name ?? http.User.FindFirstValue("name") ?? http.User.FindFirstValue(ClaimTypes.Name),
                    role = http.User.FindFirstValue("role") ?? http.User.FindFirstValue(ClaimTypes.Role) ?? "User",
                    dealerCode = http.User.FindFirstValue("dealer_code") ?? http.User.FindFirstValue("tenant") ?? "VinaCore"
                }
            });
        });

        // --- Dashboard ---
        api.MapGet("/dashboard", async (HccCareService svc, CancellationToken ct) =>
            Results.Ok(await svc.GetDashboardSummaryAsync(ct)));

        // --- 72h Post-Service Care ---
        api.MapGet("/care72h", async (AppDbContext db, string? dealerCode, string? status, CancellationToken ct) =>
        {
            var q = db.HccCusCare72hs.AsNoTracking().AsQueryable();
            if (!string.IsNullOrWhiteSpace(dealerCode)) q = q.Where(x => x.DealerCode == dealerCode);
            if (!string.IsNullOrWhiteSpace(status)) q = q.Where(x => x.CusCareStatus == status);
            var list = await q.ToListAsync(ct);
            return Results.Ok(list.OrderByDescending(x => x.ActualDeliveryDTimeUtc).ToList());
        });

        api.MapGet("/care72h/calls", async (AppDbContext db, string? cusCareCodeSys, CancellationToken ct) =>
        {
            var q = db.HccCusCare72hCalls.AsNoTracking().AsQueryable();
            if (!string.IsNullOrWhiteSpace(cusCareCodeSys)) q = q.Where(x => x.CusCareCodeSys == cusCareCodeSys);
            var list = await q.ToListAsync(ct);
            return Results.Ok(list.OrderByDescending(x => x.StartDTime).ToList());
        });

        api.MapPost("/care72h/{code}/call", async (
            string code,
            Log72hCallRequest req,
            HttpContext http,
            HccCareService svc,
            CancellationToken ct) =>
        {
            var actorEmail = http.User.FindFirstValue("email") ?? "care72h@vinahcc.vn";
            var (item, complaint, ticket) = await svc.Log72hCallAsync(code, req, actorEmail, ct);
            if (item is null) return Results.NotFound(new { error = "NOT_FOUND", message = $"Không tìm thấy hồ sơ 72h '{code}'." });
            return Results.Ok(new { item, escalatedComplaint = complaint, ticket });
        });

        api.MapGet("/reports/care72h-summary", async (HccCareService svc, CancellationToken ct) =>
            Results.Ok(await svc.Get72hSummaryReportAsync(ct)));

        // --- VIN Delivery Survey ---
        api.MapGet("/vin-surveys", async (AppDbContext db, string? dealerCode, CancellationToken ct) =>
        {
            var q = db.HccDlsVinSurveys.AsNoTracking().AsQueryable();
            if (!string.IsNullOrWhiteSpace(dealerCode)) q = q.Where(x => x.DealerCode == dealerCode);
            var list = await q.ToListAsync(ct);
            return Results.Ok(list.OrderByDescending(x => x.DeliveryDate).ToList());
        });

        api.MapPost("/vin-surveys/import", async (ImportVinSurveyBatchRequest req, HccCareService svc, CancellationToken ct) =>
        {
            if (req.Items is null || req.Items.Count == 0)
            {
                return Results.BadRequest(new { error = "EMPTY_BATCH", message = "Danh sách import VIN không được để trống." });
            }
            var created = await svc.ImportVinSurveysAsync(req, ct);
            return Results.Ok(created);
        });

        api.MapPost("/vin-surveys/{id}/send-zalo", async (string id, HccCareService svc, CancellationToken ct) =>
        {
            var updated = await svc.SendVinSurveyZaloAsync(id, ct);
            return updated is null ? Results.NotFound() : Results.Ok(updated);
        });

        api.MapPost("/vin-surveys/{id}/submit", async (string id, SubmitVinSurveyRequest req, HccCareService svc, CancellationToken ct) =>
        {
            var updated = await svc.SubmitVinSurveyAsync(id, req, ct);
            return updated is null ? Results.NotFound() : Results.Ok(updated);
        });

        api.MapGet("/zalo-surveys", async (AppDbContext db, CancellationToken ct) =>
        {
            var list = await db.HccZaloSurveys.AsNoTracking().ToListAsync(ct);
            return Results.Ok(list.OrderByDescending(x => x.CreateDTimeUtc).ToList());
        });

        api.MapGet("/reports/vin-survey-by-dealer", async (HccCareService svc, CancellationToken ct) =>
            Results.Ok(await svc.GetVinSurveyByDealerReportAsync(ct)));

        // --- Appointments, No-Show, CareCar, Reminders, RO Status ---
        api.MapGet("/appointments", async (AppDbContext db, string? status, CancellationToken ct) =>
        {
            var q = db.HccAppointments.AsNoTracking().AsQueryable();
            if (!string.IsNullOrWhiteSpace(status)) q = q.Where(x => x.AppointmentStatus == status);
            var list = await q.ToListAsync(ct);
            return Results.Ok(list.OrderByDescending(x => x.AppointmentDTimeUtc).ToList());
        });

        api.MapPost("/appointments", async (CreateAppointmentRequest req, HccCareService svc, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(req.CustomerName) || string.IsNullOrWhiteSpace(req.CustomerPhone))
            {
                return Results.BadRequest(new { error = "INVALID_INPUT", message = "Cần nhập tên và SĐT khách hàng." });
            }
            var created = await svc.CreateAppointmentAsync(req, ct);
            return Results.Ok(created);
        });

        api.MapPatch("/appointments/{id}/status", async (string id, Dictionary<string, string> body, HccCareService svc, CancellationToken ct) =>
        {
            var status = body.GetValueOrDefault("status", "C");
            if (BadStatus(status, "P", "C", "W", "F", "R", "N") is { } bad) return bad;
            var updated = await svc.UpdateAppointmentStatusAsync(id, status, ct);
            return updated is null ? Results.NotFound() : Results.Ok(updated);
        });

        api.MapGet("/noshows", async (AppDbContext db, CancellationToken ct) =>
        {
            var list = await db.HccNoShows.AsNoTracking().ToListAsync(ct);
            return Results.Ok(list.OrderByDescending(x => x.NoShowDTimeUtc).ToList());
        });

        api.MapPost("/noshows/{id}/rescue", async (string id, RescueNoShowRequest req, HccCareService svc, CancellationToken ct) =>
        {
            var (noShow, apt) = await svc.RescueNoShowAsync(id, req, ct);
            return noShow is null ? Results.NotFound() : Results.Ok(new { noShow, rebookedAppointment = apt });
        });

        api.MapGet("/reminders", async (AppDbContext db, CancellationToken ct) =>
        {
            var list = await db.HccCustomerReminders.AsNoTracking().ToListAsync(ct);
            return Results.Ok(list.OrderBy(x => x.CusReminderDTimeUtc).ToList());
        });

        api.MapPost("/reminders/{id}/send-zalo", async (string id, AppDbContext db, CancellationToken ct) =>
        {
            var rem = await db.HccCustomerReminders.FirstOrDefaultAsync(x => x.CusReminderCodeSys == id || x.Id == id, ct);
            if (rem is null) return Results.NotFound();
            rem.FlagSendZalo = true;
            rem.ReminderStatus = "Đã gửi Zalo ZNS";
            await db.SaveChangesAsync(ct);
            return Results.Ok(rem);
        });

        api.MapGet("/care-cars", async (AppDbContext db, CancellationToken ct) =>
        {
            var list = await db.HccCareCars.AsNoTracking().ToListAsync(ct);
            return Results.Ok(list.OrderByDescending(x => x.CreateDTimeUtc).ToList());
        });

        api.MapGet("/ro-history", async (AppDbContext db, CancellationToken ct) =>
        {
            var list = await db.SerRoStatusHistories.AsNoTracking().ToListAsync(ct);
            return Results.Ok(list.OrderByDescending(x => x.CheckInDate).ToList());
        });

        api.MapPatch("/ro-history/{id}/stage", async (string id, Dictionary<string, string>? body, AppDbContext db, CancellationToken ct) =>
        {
            for (var attempt = 0; attempt < 3; attempt++)
            {
                var ro = await db.SerRoStatusHistories.FirstOrDefaultAsync(x => x.RONo == id || x.Id == id, ct);
                if (ro is null) return Results.NotFound();
                var nextStage = body is not null && body.TryGetValue("stageStatus", out var st) && !string.IsNullOrWhiteSpace(st)
                    ? st
                    : ro.StageStatus;
                if (BadStatus(nextStage, "TiepNhan", "DangSuaChua", "ChoPhuTung", "KiemTraCL", "SanSangGiao", "DaGiaoXe") is { } bad) return bad;
                ro.StageStatus = nextStage;
                if (ro.StageStatus == "DaGiaoXe") ro.ActualDeliveryDate ??= DateTimeOffset.UtcNow;
                try
                {
                    await db.SaveChangesAsync(ct);
                    return Results.Ok(ro);
                }
                catch (DbUpdateException) when (attempt < 2)
                {
                    db.ChangeTracker.Clear();
                    await Task.Delay(60 * (attempt + 1), ct);
                }
                catch (Microsoft.Data.Sqlite.SqliteException) when (attempt < 2)
                {
                    db.ChangeTracker.Clear();
                    await Task.Delay(60 * (attempt + 1), ct);
                }
            }
            return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
        });

        // --- Complaints, eTickets, Voice Callbacks ---
        api.MapGet("/complaints", async (HttpContext http, AppDbContext db, string? status, CancellationToken ct) =>
        {
            var scope = HccAuthorityBoundary.ReadScope(http, HccReadAction.Complaints);
            if (!scope.Allowed) return Results.Json(new { error = scope.Error }, statusCode: scope.Status);
            var q = db.HccComplaints.AsNoTracking().AsQueryable();
            if (scope.DealerCode is { } dealer)
            {
                var collation = HccDealerAuthority.ExactCollation(db);
                q = q.Where(x => EF.Functions.Collate(x.DealerCode, collation) == dealer);
            }
            if (!string.IsNullOrWhiteSpace(status)) q = q.Where(x => x.ComplaintStatus == status);
            var list = await q.ToListAsync(ct);
            return Results.Ok(list.OrderByDescending(x => x.ComplaintDTimeUtc).ToList());
        }).WithMetadata(new HccScopedRead(HccReadAction.Complaints));

        api.MapPost("/complaints", async (CreateComplaintRequest req, HccCareService svc, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(req.CustomerName) || string.IsNullOrWhiteSpace(req.ComplaintDescriptions))
            {
                return Results.BadRequest(new { error = "INVALID_INPUT", message = "Cần nhập tên khách hàng và nội dung phản ánh." });
            }
            var (complaint, ticket) = await svc.CreateComplaintAsync(req, ct);
            return Results.Ok(new { complaint, ticket });
        });

        api.MapPatch("/complaints/{id}/status", async (string id, UpdateComplaintStatusRequest req, HccCareService svc, CancellationToken ct) =>
        {
            if (BadStatus(req.Status, "P", "A1", "A2", "F", "C") is { } bad) return bad;
            var updated = await svc.UpdateComplaintStatusAsync(id, req, ct);
            return updated is null ? Results.NotFound() : Results.Ok(updated);
        });

        api.MapGet("/tickets", async (AppDbContext db, CancellationToken ct) =>
        {
            var list = await db.EtTickets.AsNoTracking().ToListAsync(ct);
            return Results.Ok(list.OrderByDescending(x => x.CreateDTimeUtc).ToList());
        });

        api.MapPatch("/tickets/{id}/status", async (string id, Dictionary<string, string> body, AppDbContext db, CancellationToken ct) =>
        {
            var ticket = await db.EtTickets.FirstOrDefaultAsync(x => x.TicketID == id || x.Id == id, ct);
            if (ticket is null) return Results.NotFound();
            var next = body.GetValueOrDefault("status", ticket.TicketStatus);
            if (BadStatus(next, "OPEN", "IN_PROGRESS", "ESCALATED", "RESOLVED", "CLOSED") is { } bad) return bad;
            ticket.TicketStatus = next;
            await db.SaveChangesAsync(ct);
            return Results.Ok(ticket);
        });

        api.MapGet("/callbacks", async (AppDbContext db, CancellationToken ct) =>
        {
            var list = await db.CallCallbacks.AsNoTracking().ToListAsync(ct);
            return Results.Ok(list.OrderByDescending(x => x.StartDTime).ToList());
        });

        api.MapPatch("/callbacks/{id}/status", async (string id, Dictionary<string, string> body, AppDbContext db, CancellationToken ct) =>
        {
            var cb = await db.CallCallbacks.FirstOrDefaultAsync(x => x.CallBackId == id || x.Id == id, ct);
            if (cb is null) return Results.NotFound();
            var next = body.GetValueOrDefault("status", cb.CallBackStatus);
            if (BadStatus(next, "PENDING", "ASSIGNED", "COMPLETED", "REJECTED") is { } bad) return bad;
            cb.CallBackStatus = next;
            if (cb.CallBackStatus == "COMPLETED")
            {
                cb.CallDTime ??= DateTimeOffset.UtcNow;
                cb.StateName = "Đã gọi lại xong";
            }
            if (body.TryGetValue("remark", out var r) && !string.IsNullOrWhiteSpace(r)) cb.Remark = r;
            await db.SaveChangesAsync(ct);
            return Results.Ok(cb);
        });

        api.MapGet("/reports/call-detail", async (HccCareService svc, CancellationToken ct) =>
            Results.Ok(await svc.GetCallDetailReportAsync(ct)));

        // --- Zalo MiniApp, Templates, Campaigns, Members & Garage ---
        api.MapGet("/zalo-templates", async (AppDbContext db, CancellationToken ct) =>
            Results.Ok(await db.ZaloTemplates.AsNoTracking().OrderBy(x => x.TemplateId).ToListAsync(ct)));

        api.MapPost("/zalo-templates", async (ZaloTemplate item, AppDbContext db, CancellationToken ct) =>
        {
            item.Id = string.IsNullOrWhiteSpace(item.Id) ? Guid.NewGuid().ToString("N") : item.Id;
            if (string.IsNullOrWhiteSpace(item.TemplateId)) item.TemplateId = HccCareService.NewCode("ZNS");
            db.ZaloTemplates.Add(item);
            await db.SaveChangesAsync(ct);
            return Results.Ok(item);
        });

        api.MapGet("/zalo-campaigns", async (AppDbContext db, CancellationToken ct) =>
        {
            var list = await db.CpnZaloCampaigns.AsNoTracking().ToListAsync(ct);
            return Results.Ok(list.OrderByDescending(x => x.CreateDTimeUtc).ToList());
        });

        api.MapPost("/zalo-campaigns", async (CpnZaloCampaign item, AppDbContext db, CancellationToken ct) =>
        {
            item.Id = string.IsNullOrWhiteSpace(item.Id) ? Guid.NewGuid().ToString("N") : item.Id;
            if (string.IsNullOrWhiteSpace(item.ZaloCpnCode)) item.ZaloCpnCode = HccCareService.NewCode("ZCP");
            db.CpnZaloCampaigns.Add(item);
            await db.SaveChangesAsync(ct);
            return Results.Ok(item);
        });

        api.MapPost("/zalo-campaigns/{id}/dispatch", async (string id, DispatchCampaignRequest? req, HccCareService svc, CancellationToken ct) =>
        {
            var updated = await svc.DispatchZaloCampaignAsync(id, req, ct);
            return updated is null ? Results.NotFound() : Results.Ok(updated);
        });

        api.MapGet("/members", async (AppDbContext db, CancellationToken ct) =>
        {
            var list = await db.ReqMemberRegisters.AsNoTracking().ToListAsync(ct);
            return Results.Ok(list.OrderByDescending(x => x.RegisterDate).ToList());
        });

        api.MapPost("/members", async (HttpContext http, CreateMemberRegisterRequest req, HccCareService svc, CancellationToken ct) =>
        {
            var ip = http.Request.Headers["X-Forwarded-For"].FirstOrDefault() ?? http.Connection.RemoteIpAddress?.ToString();
            var ua = http.Request.Headers.UserAgent.ToString();
            var res = await svc.CreateMemberRegisterAsync(req, ip, ua, ct);
            if (!res.Ok)
            {
                return Results.BadRequest(new { error = res.ErrorCode, message = res.Message });
            }
            return Results.Ok(res.Data);
        });

        api.MapPatch("/members/{id}/status", async (string id, Dictionary<string, string> body, HccCareService svc, CancellationToken ct) =>
        {
            var next = body.GetValueOrDefault("status", "F");
            if (BadStatus(next, "P", "A1", "A2", "F", "C") is { } bad) return bad;
            var updated = await svc.AdvanceMemberRegisterStatusAsync(id, next, ct);
            return updated is null ? Results.NotFound() : Results.Ok(updated);
        });

        api.MapGet("/garage", async (HttpContext http, AppDbContext db, CancellationToken ct) =>
        {
            var scope = HccAuthorityBoundary.ReadScope(http, HccReadAction.Garage);
            if (!scope.Allowed) return Results.Json(new { error = scope.Error }, statusCode: scope.Status);
            var q = db.SerCustomerCars.AsNoTracking().AsQueryable();
            if (scope.DealerCode is { } dealer)
            {
                var collation = HccDealerAuthority.ExactCollation(db);
                q = q.Where(x => EF.Functions.Collate(x.DealerCode, collation) == dealer);
            }
            return Results.Ok(await q.OrderBy(x => x.CustomerCode).ToListAsync(ct));
        }).WithMetadata(new HccScopedRead(HccReadAction.Garage));

        api.MapPost("/garage", async (SerCustomerCar item, AppDbContext db, CancellationToken ct) =>
        {
            item.Id = string.IsNullOrWhiteSpace(item.Id) ? Guid.NewGuid().ToString("N") : item.Id;
            if (string.IsNullOrWhiteSpace(item.CustomerCode)) item.CustomerCode = HccCareService.NewCode("KH");
            db.SerCustomerCars.Add(item);
            await db.SaveChangesAsync(ct);
            return Results.Ok(item);
        });

        // --- Real Binary Exports (.xlsx / .pdf) ---
        api.MapGet("/export/excel", async (string? scope, HccExportService exporter, CancellationToken ct) =>
        {
            var (bytes, fileName) = await exporter.ExportExcelAsync(scope ?? "overview", ct);
            return Results.File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
        });

        api.MapGet("/export/pdf", async (string? scope, HccExportService exporter, CancellationToken ct) =>
        {
            var (bytes, fileName) = await exporter.ExportPdfAsync(scope ?? "overview", ct);
            return Results.File(bytes, "application/pdf", fileName);
        });

        api.MapPost("/export/table.xlsx", (ExportTableRequest req, HccExportService exporter) =>
        {
            if (req.Columns is null || req.Columns.Count == 0)
                return Results.BadRequest(new { error = "Cần danh sách Columns." });
            var (bytes, fileName) = exporter.ExportTableExcel(req);
            return Results.File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
        });

        api.MapPost("/export/table.pdf", (ExportTableRequest req, HccExportService exporter) =>
        {
            if (req.Columns is null || req.Columns.Count == 0)
                return Results.BadRequest(new { error = "Cần danh sách Columns." });
            var (bytes, fileName) = exporter.ExportTablePdf(req);
            return Results.File(bytes, "application/pdf", fileName);
        });

        api.MapPost("/v1/export/table.xlsx", (ExportTableRequest req, HccExportService exporter) =>
        {
            if (req.Columns is null || req.Columns.Count == 0)
                return Results.BadRequest(new { error = "Cần danh sách Columns." });
            var (bytes, fileName) = exporter.ExportTableExcel(req);
            return Results.File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
        });

        api.MapPost("/v1/export/table.pdf", (ExportTableRequest req, HccExportService exporter) =>
        {
            if (req.Columns is null || req.Columns.Count == 0)
                return Results.BadRequest(new { error = "Cần danh sách Columns." });
            var (bytes, fileName) = exporter.ExportTablePdf(req);
            return Results.File(bytes, "application/pdf", fileName);
        });

        return app;
    }
}
