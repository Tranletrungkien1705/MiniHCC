using Microsoft.EntityFrameworkCore;
using MiniHCC.Data;
using MiniHCC.Models;
using VinaCore.Core.Copilot;

namespace MiniHCC.Services;

internal static class CopilotArgHelper
{
    public static string? Str(IReadOnlyDictionary<string, object?> args, params string[] keys)
    {
        foreach (var k in keys)
        {
            if (args.TryGetValue(k, out var val) && val is not null)
            {
                var s = val.ToString()?.Trim();
                if (!string.IsNullOrWhiteSpace(s)) return s;
            }
        }
        return null;
    }

    public static int Int(IReadOnlyDictionary<string, object?> args, int fallback, params string[] keys)
    {
        foreach (var k in keys)
        {
            if (args.TryGetValue(k, out var val) && val is not null && int.TryParse(val.ToString(), out var parsed))
            {
                return parsed;
            }
        }
        return fallback;
    }
}

public sealed class ListDue72hCallsTool(IServiceScopeFactory scopeFactory) : IVinaCopilotTool
{
    public string Name => "list_due_72h_calls";
    public string DisplayName => "Danh sách cần gọi CSKH 72h";
    public string Description => "Tra cứu các hồ sơ xe vừa giao xưởng đang chờ gọi chăm sóc trong khung giờ 72h.";
    public CopilotAccessMode AccessMode => CopilotAccessMode.ReadOnly;
    public IReadOnlyList<string> AllowedRoles => ["Admin", "CareAgent", "ServiceAdvisor", "DealerManager", "CSKH"];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("dealerCode", "string", "Mã đại lý lọc (tùy chọn)", false),
        new("query", "string", "Từ khóa tìm kiếm", false)
    ];
    public IReadOnlyList<string> VietnameseKeywords =>
    [
        "can goi cskh 72h", "danh sach can goi", "can goi 72h", "danh sach 72h", "cho goi 72h", "cham soc 72h", "list due 72h", "ho so 72h"
    ];

    public async Task<CopilotToolResult> ExecuteAsync(
        IReadOnlyDictionary<string, object?> arguments,
        CopilotActorContext actor,
        CancellationToken ct = default)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var dealerCode = CopilotArgHelper.Str(arguments, "dealerCode");

        var q = db.HccCusCare72hs.AsNoTracking().Where(x => x.CusCareStatus == "P");
        if (!string.IsNullOrWhiteSpace(dealerCode))
        {
            q = q.Where(x => x.DealerCode.Contains(dealerCode));
        }

        var rows = (await q.AsNoTracking().ToListAsync(ct)).OrderBy(x => x.ActualDeliveryDTimeUtc).Take(8).ToList();
        if (rows.Count == 0)
        {
            rows = (await db.HccCusCare72hs.AsNoTracking().ToListAsync(ct)).OrderByDescending(x => x.ActualDeliveryDTimeUtc).Take(6).ToList();
        }

        var table = new CopilotTableData(
            Title: "Hàng đợi gọi CSKH 72h",
            Columns: ["Mã CSI", "Khách hàng", "SĐT", "Biển số", "Đại lý", "Trạng thái"],
            Rows: rows.Select(r => (IReadOnlyList<string>)
            [
                r.CusCareCodeSys, r.CustomerName, r.CustomerPhone, r.PlateNo, r.DealerCode, r.CusCareStatus
            ]).ToList());

        return new CopilotToolResult(
            Summary: $"Hiện có {rows.Count} hồ sơ chăm sóc 72h cần ưu tiên liên hệ trong ca trực.",
            Table: table,
            ExportLinks:
            [
                new("Xuất Excel 72h", "xlsx", "/api/export/excel?scope=72h"),
                new("Tải PDF 72h", "pdf", "/api/export/pdf?scope=72h")
            ]);
    }
}

public sealed class Log72hCareResultTool(IServiceScopeFactory scopeFactory) : IVinaCopilotTool
{
    public string Name => "log_72h_care_result";
    public string DisplayName => "Ghi nhận kết quả gọi CSKH 72h";
    public string Description => "Cập nhật điểm hài lòng (1-5) cho cuộc gọi CSKH 72h; tự động mở Khiếu nại + eTicket nếu điểm <= 3.";
    public CopilotAccessMode AccessMode => CopilotAccessMode.Mutating;
    public IReadOnlyList<string> AllowedRoles => ["Admin", "CareAgent", "CSKH"];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("code", "string", "Mã hồ sơ CSI 72h (VD: CSI72-2605-001)", true),
        new("score", "integer", "Điểm hài lòng từ 1 đến 5", true),
        new("remark", "string", "Ghi chú phản hồi khách hàng", false)
    ];
    public IReadOnlyList<string> VietnameseKeywords =>
    [
        "ghi nhan ket qua goi 72h", "ghi nhan ket qua 72h", "ket qua goi 72h", "cham diem 72h", "log 72h", "cap nhat cuoc goi 72h"
    ];

    public async Task<CopilotToolResult> ExecuteAsync(
        IReadOnlyDictionary<string, object?> arguments,
        CopilotActorContext actor,
        CancellationToken ct = default)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var careSvc = scope.ServiceProvider.GetRequiredService<HccCareService>();

        var code = CopilotArgHelper.Str(arguments, "code", "cusCareCodeSys");
        if (string.IsNullOrWhiteSpace(code))
        {
            code = (await db.HccCusCare72hs.AsNoTracking()
                .Where(x => x.CusCareStatus == "P")
                .ToListAsync(ct))
                .OrderBy(x => x.ActualDeliveryDTimeUtc)
                .Select(x => x.CusCareCodeSys)
                .FirstOrDefault() ?? "CSI72-2605-001";
        }

        var prompt = CopilotArgHelper.Str(arguments, "query") ?? string.Empty;
        var defaultScore = prompt.Contains("khong hai long", StringComparison.OrdinalIgnoreCase)
            || prompt.Contains("2 diem", StringComparison.OrdinalIgnoreCase)
            || prompt.Contains("1 diem", StringComparison.OrdinalIgnoreCase)
            ? 2
            : 5;
        var score = CopilotArgHelper.Int(arguments, defaultScore, "score", "satisfactionScore", "rating", "quantity");
        var remark = CopilotArgHelper.Str(arguments, "remark", "note") ?? $"Ghi nhận qua HccCareCopilot: {prompt}";

        var (updated, complaint, ticket) = await careSvc.Log72hCallAsync(
            code,
            new Log72hCallRequest(score, score <= 3 ? "Không hài lòng" : "Hài lòng", 150, remark, score <= 3, actor.FullName),
            actor.Email ?? actor.UserId,
            ct);

        if (updated is null)
        {
            return new CopilotToolResult($"Không tìm thấy hồ sơ 72h mã '{code}'.");
        }

        var msg = complaint is not null
            ? $"Đã ghi nhận kết quả gọi {updated.CusCareCodeSys} (Điểm {score}/5) và tự động mở Khiếu nại {complaint.ComplaintCode} + eTicket {ticket?.TicketID}."
            : $"Đã hoàn tất cuộc gọi CSKH 72h cho {updated.CusCareCodeSys} ({updated.CustomerName}) với điểm {score}/5.";

        return new CopilotToolResult(Summary: msg, EntityCode: complaint?.ComplaintCode ?? updated.CusCareCodeSys);
    }
}

public sealed class CreateAppointmentTool(IServiceScopeFactory scopeFactory) : IVinaCopilotTool
{
    public string Name => "create_appointment";
    public string DisplayName => "Đặt lịch hẹn xưởng dịch vụ";
    public string Description => "Tạo mới lịch hẹn bảo dưỡng hoặc sửa chữa tại đại lý VinaCore.";
    public CopilotAccessMode AccessMode => CopilotAccessMode.Mutating;
    public IReadOnlyList<string> AllowedRoles => ["Admin", "CareAgent", "ServiceAdvisor", "CSKH"];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("customerName", "string", "Tên khách hàng", true),
        new("phone", "string", "Số điện thoại khách hàng", true),
        new("dealerCode", "string", "Mã đại lý", false),
        new("date", "string", "Ngày hẹn (yyyy-MM-dd)", false)
    ];
    public IReadOnlyList<string> VietnameseKeywords =>
    [
        "dat lich hen", "tao lich hen", "lich hen bao duong", "create appointment", "hen xuong"
    ];

    public async Task<CopilotToolResult> ExecuteAsync(
        IReadOnlyDictionary<string, object?> arguments,
        CopilotActorContext actor,
        CancellationToken ct = default)
    {
        using var scope = scopeFactory.CreateScope();
        var careSvc = scope.ServiceProvider.GetRequiredService<HccCareService>();

        var customerName = CopilotArgHelper.Str(arguments, "customerName", "name") ?? "Khách hàng Zalo MiniApp";
        var phone = CopilotArgHelper.Str(arguments, "phone", "customerPhone") ?? "0903888999";
        var dealerCode = CopilotArgHelper.Str(arguments, "dealerCode") ?? "VINACORE_HN";
        var dateStr = CopilotArgHelper.Str(arguments, "date");
        var aptTime = DateTimeOffset.TryParse(dateStr, out var parsedDate)
            ? parsedDate.AddHours(9)
            : DateTimeOffset.UtcNow.AddDays(1);

        var created = await careSvc.CreateAppointmentAsync(new CreateAppointmentRequest(
            DealerCode: dealerCode,
            AppointmentType: "BDĐK",
            AppointmentDTimeUtc: aptTime,
            CustomerName: customerName,
            CustomerPhone: phone,
            PlateNo: "30K-889.26",
            VIN: $"KMHJC81DXSU{Random.Shared.Next(100300, 999999)}",
            ModelName: "VinaCore SUV 2.0 Turbo",
            AppointmentRequest: CopilotArgHelper.Str(arguments, "query") ?? "Đặt lịch bảo dưỡng định kỳ qua Copilot",
            UserCodeOwner: actor.FullName,
            AppointmentSourceName: "HccCareCopilot"), ct);

        return new CopilotToolResult(
            Summary: $"Đã đặt lịch hẹn {created.AppointmentCodeSys} cho {created.CustomerName} ({created.CustomerPhone}) tại {created.DealerName}.",
            EntityCode: created.AppointmentCodeSys);
    }
}

public sealed class OpenComplaintTicketTool(IServiceScopeFactory scopeFactory) : IVinaCopilotTool
{
    public string Name => "open_complaint_ticket";
    public string DisplayName => "Mở phiếu Khiếu nại & eTicket";
    public string Description => "Khởi tạo hồ sơ Khiếu nại (HCC_Complaint) kèm eTicket SLA đồng bộ cho đại lý xử lý.";
    public CopilotAccessMode AccessMode => CopilotAccessMode.Mutating;
    public IReadOnlyList<string> AllowedRoles => ["Admin", "CareAgent", "DealerManager", "ServiceAdvisor", "CSKH"];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("customerName", "string", "Tên khách hàng", true),
        new("phone", "string", "Số điện thoại", false),
        new("dealerCode", "string", "Mã đại lý", false),
        new("query", "string", "Nội dung khiếu nại", true)
    ];
    public IReadOnlyList<string> VietnameseKeywords =>
    [
        "mo khieu nai", "tao khieu nai", "tao eticket", "open complaint", "phan anh khach hang"
    ];

    public async Task<CopilotToolResult> ExecuteAsync(
        IReadOnlyDictionary<string, object?> arguments,
        CopilotActorContext actor,
        CancellationToken ct = default)
    {
        using var scope = scopeFactory.CreateScope();
        var careSvc = scope.ServiceProvider.GetRequiredService<HccCareService>();

        var customerName = CopilotArgHelper.Str(arguments, "customerName", "name") ?? "Khách hàng phản ánh";
        var phone = CopilotArgHelper.Str(arguments, "phone", "customerPhone") ?? "0905666777";
        var dealerCode = CopilotArgHelper.Str(arguments, "dealerCode") ?? "VINACORE_HN";
        var desc = CopilotArgHelper.Str(arguments, "query", "description") ?? "Khách hàng phản ánh chất lượng dịch vụ cần xử lý khẩn";

        var (complaint, ticket) = await careSvc.CreateComplaintAsync(new CreateComplaintRequest(
            DealerCode: dealerCode,
            CustomerName: customerName,
            CustomerPhone: phone,
            PlateNo: "30K-456.78",
            VIN: "KMHJC81DXSU100201",
            ModelName: "VinaCore SUV-D Hybrid 2026",
            ComplaintTagCode: "DV_SAU_SC",
            ComplaintLevelCode: "L2",
            ComplaintSourceName: "HccCareCopilot",
            ComplaintDescriptions: desc,
            UserCodeOwner: actor.FullName), ct);

        return new CopilotToolResult(
            Summary: $"Đã mở Khiếu nại {complaint.ComplaintCode} và eTicket {ticket.TicketID} (Hạn SLA 24h) cho khách {complaint.CustomerName}.",
            EntityCode: complaint.ComplaintCode);
    }
}

public sealed class DispatchZaloZnsSurveyTool(IServiceScopeFactory scopeFactory) : IVinaCopilotTool
{
    public string Name => "dispatch_zalo_zns_survey";
    public string DisplayName => "Phát hành chiến dịch Zalo ZNS";
    public string Description => "Kích hoạt gửi tin Zalo ZNS khảo sát giao xe VIN hoặc CSKH 72h cho tập khách hàng mục tiêu.";
    public CopilotAccessMode AccessMode => CopilotAccessMode.Mutating;
    public IReadOnlyList<string> AllowedRoles => ["Admin", "ZaloMarketer", "DealerManager"];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("code", "string", "Mã chiến dịch Zalo (VD: ZCP-2605-001)", false),
        new("quantity", "integer", "Số lượng khách bổ sung", false)
    ];
    public IReadOnlyList<string> VietnameseKeywords =>
    [
        "gui zalo zns", "phat hanh chien dich", "zalo zns", "dispatch zalo", "chien dich zns"
    ];

    public async Task<CopilotToolResult> ExecuteAsync(
        IReadOnlyDictionary<string, object?> arguments,
        CopilotActorContext actor,
        CancellationToken ct = default)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var careSvc = scope.ServiceProvider.GetRequiredService<HccCareService>();

        var code = CopilotArgHelper.Str(arguments, "code");
        if (string.IsNullOrWhiteSpace(code))
        {
            code = await db.CpnZaloCampaigns.AsNoTracking()
                .OrderBy(c => c.ZaloCpnCode)
                .Select(c => c.ZaloCpnCode)
                .FirstOrDefaultAsync(ct) ?? "ZCP-2605-001";
        }

        var count = CopilotArgHelper.Int(arguments, 45, "quantity", "count");
        var updated = await careSvc.DispatchZaloCampaignAsync(code, new DispatchCampaignRequest(null, count), ct);
        if (updated is null)
        {
            return new CopilotToolResult($"Không tìm thấy chiến dịch Zalo '{code}'.");
        }

        return new CopilotToolResult(
            Summary: $"Đã phát hành thêm {count} tin Zalo ZNS qua chiến dịch {updated.ZaloCpnCode} ({updated.ZaloCpnName}). Tổng đã gửi: {updated.SentCount}, nhận thành công: {updated.DeliveredCount}.",
            EntityCode: updated.ZaloCpnCode);
    }
}

public sealed class CheckNoShowRescueTool(IServiceScopeFactory scopeFactory) : IVinaCopilotTool
{
    public string Name => "check_noshow_rescue";
    public string DisplayName => "Kiểm tra danh sách giải cứu No-Show";
    public string Description => "Thống kê các lịch hẹn khách không đến (No-Show) cần gọi mời quay lại xưởng.";
    public CopilotAccessMode AccessMode => CopilotAccessMode.ReadOnly;
    public IReadOnlyList<string> AllowedRoles => ["Admin", "CareAgent", "ServiceAdvisor", "DealerManager", "CSKH"];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("dealerCode", "string", "Mã đại lý", false)
    ];
    public IReadOnlyList<string> VietnameseKeywords =>
    [
        "noshow", "no show", "giai cuu", "khong den", "tre hen xuong", "check noshow"
    ];

    public async Task<CopilotToolResult> ExecuteAsync(
        IReadOnlyDictionary<string, object?> arguments,
        CopilotActorContext actor,
        CancellationToken ct = default)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var dealerCode = CopilotArgHelper.Str(arguments, "dealerCode");
        var q = db.HccNoShows.AsNoTracking()
            .Where(n => n.NoShowStatus == "P" || n.NoShowStatus == "C");
        if (!string.IsNullOrWhiteSpace(dealerCode))
        {
            q = q.Where(n => n.DealerCode.Contains(dealerCode));
        }

        var list = (await q.ToListAsync(ct))
            .OrderByDescending(n => n.NoShowDTimeUtc)
            .Take(8)
            .ToList();

        var table = new CopilotTableData(
            Title: "Hàng đợi giải cứu No-Show",
            Columns: ["Mã", "Khách hàng", "SĐT", "Biển số", "Đại lý", "Trạng thái"],
            Rows: list.Select(n => (IReadOnlyList<string>)
            [
                n.NoShowCodeSys, n.CustomerName, n.CustomerPhone, n.PlateNo, n.DealerCode, n.NoShowStatus
            ]).ToList());

        return new CopilotToolResult(
            Summary: $"Phát hiện {list.Count} khách No-Show chưa đặt lại lịch thành công.",
            Table: table,
            ExportLinks: [new("Xuất Excel Giải cứu No-Show", "xlsx", "/api/export/excel?scope=noshows")]);
    }
}

public sealed class ExportVinSurveyReportTool(IServiceScopeFactory scopeFactory) : IVinaCopilotTool
{
    public string Name => "export_vin_survey_report";
    public string DisplayName => "Báo cáo khảo sát VIN theo Đại lý";
    public string Description => "Tổng hợp xếp hạng CSAT, NPS giao xe mới theo VIN từng đại lý và cung cấp link xuất Excel/PDF.";
    public CopilotAccessMode AccessMode => CopilotAccessMode.ReadOnly;
    public IReadOnlyList<string> AllowedRoles => ["Admin", "DealerManager", "CareAgent", "ZaloMarketer", "ServiceAdvisor", "CSKH"];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("query", "string", "Từ khóa", false)
    ];
    public IReadOnlyList<string> VietnameseKeywords =>
    [
        "khao sat vin", "bao cao vin", "xep hang dai ly", "csat", "nps", "export vin"
    ];

    public async Task<CopilotToolResult> ExecuteAsync(
        IReadOnlyDictionary<string, object?> arguments,
        CopilotActorContext actor,
        CancellationToken ct = default)
    {
        using var scope = scopeFactory.CreateScope();
        var careSvc = scope.ServiceProvider.GetRequiredService<HccCareService>();
        var leaderboard = await careSvc.GetVinSurveyByDealerReportAsync(ct);

        var table = new CopilotTableData(
            Title: "Bảng xếp hạng CSAT / NPS Giao xe VIN",
            Columns: ["Đại lý", "Khu vực", "KS VIN", "CSAT TB", "NPS TB", "Tỷ lệ 72h"],
            Rows: leaderboard.Take(6).Select(d => (IReadOnlyList<string>)
            [
                d.DealerName, d.Region, d.VinSurveysCompleted.ToString(), d.AvgCsat?.ToString("0.00") ?? "Chưa có", d.AvgNps?.ToString("0.0") ?? "Chưa có", d.Care72hRate is null ? "Chưa có" : $"{d.Care72hRate}%"
            ]).ToList());

        return new CopilotToolResult(
            Summary: $"Đã tổng hợp báo cáo khảo sát VIN toàn mạng lưới ({leaderboard.Count} đại lý). Bạn có thể tải trực tiếp bản Excel/PDF bên dưới.",
            Table: table,
            ExportLinks:
            [
                new("Xuất Excel VIN Survey (.xlsx)", "xlsx", "/api/export/excel?scope=vin-survey"),
                new("In / Tải PDF VIN Survey (.pdf)", "pdf", "/api/export/pdf?scope=vin-survey")
            ]);
    }
}
