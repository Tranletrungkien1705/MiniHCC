using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MiniHCC.Data;
using MiniHCC.Models;
using VinaCore.Core.Excel;
using VinaCore.Core.Pdf;

namespace MiniHCC.Services;

public sealed class HccExportService(AppDbContext db, HccCareService careService)
{
    public (byte[] Bytes, string FileName) ExportTableExcel(ExportTableRequest req)
    {
        var title = string.IsNullOrWhiteSpace(req.Title) ? "Dữ liệu MiniHCC" : req.Title.Trim();
        var cols = req.Columns is { Count: > 0 } ? req.Columns : ["Dữ liệu"];
        var rows = (req.Rows ?? [])
            .Select(r => (IReadOnlyList<object?>)Enumerable.Range(0, cols.Count)
                .Select(i => (object?)(i < r.Count ? JsonCellToString(r[i]) : ""))
                .ToList())
            .ToList();

        var bytes = VinaExcelWriter.GenerateSingleSheet(
            SheetNameSlug(title),
            cols.Select(c => new VinaExcelColumn(c)).ToList(),
            rows,
            title,
            $"MiniHCC · Xuất lúc {DateTime.UtcNow.AddHours(7):dd/MM/yyyy HH:mm} (UTC+7)");

        return (bytes, $"{FileSlug(title)}_{DateTime.UtcNow.AddHours(7):yyyyMMdd}.xlsx");
    }

    public (byte[] Bytes, string FileName) ExportTablePdf(ExportTableRequest req)
    {
        VinaUnicodeFontResolver.EnsureRegistered();
        var title = string.IsNullOrWhiteSpace(req.Title) ? "BÁO CÁO DỮ LIỆU MINIHCC" : req.Title.Trim();
        var cols = req.Columns is { Count: > 0 } ? req.Columns : ["Nội dung"];
        var rows = (req.Rows ?? [])
            .Select(r => (IReadOnlyList<string>)Enumerable.Range(0, cols.Count)
                .Select(i => i < r.Count ? JsonCellToString(r[i]) : "")
                .ToList())
            .ToList();

        var bytes = VinaPdfWriter.Generate(new VinaPdfDocumentRequest
        {
            Title = title,
            Subtitle = $"Xuất từ hệ thống MiniHCC lúc {DateTime.UtcNow.AddHours(7):dd/MM/yyyy HH:mm} (UTC+7) · {rows.Count} bản ghi",
            SystemName = "MiniHCC · Hệ thống Chăm sóc Khách hàng",
            DocumentCode = $"HCC-TBL-{DateTime.UtcNow.AddHours(7):yyyyMMdd}",
            Landscape = cols.Count > 5,
            Columns = cols.Select(c => new VinaPdfColumn(c, 1.0)).ToList(),
            Rows = rows,
            SignOff = new VinaPdfSignOff("Người lập biểu", "Chuyên viên CSKH", "Quản lý Bộ phận", "Trưởng ca Điều hành")
        });

        return (bytes, $"{FileSlug(title)}_{DateTime.UtcNow.AddHours(7):yyyyMMdd}.pdf");
    }

    public async Task<(byte[] Bytes, string FileName)> ExportExcelAsync(string scope = "overview", CancellationToken ct = default)
    {
        var key = (scope ?? "overview").Trim().ToLowerInvariant();
        if (key is "overview" or "dashboard")
        {
            var summary = await careService.GetDashboardSummaryAsync(ct);
            var careRows = (await db.HccCusCare72hs.AsNoTracking().ToListAsync(ct)).OrderByDescending(x => x.ActualDeliveryDTimeUtc).ToList();
            var surveyRows = (await db.HccDlsVinSurveys.AsNoTracking().ToListAsync(ct)).OrderByDescending(x => x.DeliveryDate).ToList();
            var compRows = (await db.HccComplaints.AsNoTracking().ToListAsync(ct)).OrderByDescending(x => x.ComplaintDTimeUtc).ToList();

            var bytes = VinaExcelWriter.GenerateMultiSheet(
            [
                new VinaExcelSheet(
                    Name: "DieuHanh_KPI",
                    Title: "BÁO CÁO ĐIỀU HÀNH CHĂM SÓC KHÁCH HÀNG MINIHCC",
                    Subtitle: $"Xuất lúc {DateTime.UtcNow.AddHours(7):dd/MM/yyyy HH:mm} (UTC+7)",
                    Columns:
                    [
                        new VinaExcelColumn("Đại lý", VinaExcelFormat.Text),
                        new VinaExcelColumn("Khu vực", VinaExcelFormat.Text),
                        new VinaExcelColumn("Lượt CSKH 72h", VinaExcelFormat.Integer),
                        new VinaExcelColumn("Tỷ lệ 72h (%)", VinaExcelFormat.Decimal),
                        new VinaExcelColumn("Khảo sát VIN", VinaExcelFormat.Integer),
                        new VinaExcelColumn("CSAT TB", VinaExcelFormat.Decimal),
                        new VinaExcelColumn("NPS TB", VinaExcelFormat.Decimal),
                        new VinaExcelColumn("Khiếu nại mở", VinaExcelFormat.Integer)
                    ],
                    Rows: summary.DealerLeaderboard.Select(d => (IReadOnlyList<object?>)
                    [
                        d.DealerName, d.Region, d.Care72hTotal, (object?)d.Care72hRate ?? "Chưa có", d.VinSurveysCompleted, (object?)d.AvgCsat ?? "Chưa có", (object?)d.AvgNps ?? "Chưa có", d.OpenComplaints
                    ]).ToList()),
                new VinaExcelSheet(
                    Name: "ChamSoc_72h",
                    Title: "DANH SÁCH CHĂM SÓC 72H SAU DỊCH VỤ",
                    Columns:
                    [
                        new VinaExcelColumn("Mã CSI 72h"),
                        new VinaExcelColumn("Đại lý"),
                        new VinaExcelColumn("Số RO"),
                        new VinaExcelColumn("Khách hàng"),
                        new VinaExcelColumn("SĐT"),
                        new VinaExcelColumn("Biển số"),
                        new VinaExcelColumn("Dòng xe"),
                        new VinaExcelColumn("Trạng thái"),
                        new VinaExcelColumn("Điểm", VinaExcelFormat.Integer)
                    ],
                    Rows: careRows.Select(r => (IReadOnlyList<object?>)
                    [
                        r.CusCareCodeSys, r.DealerName, r.RONo, r.CustomerName, r.CustomerPhone, r.PlateNo, r.ModelName, r.CusCareStatus, r.SatisfactionScore
                    ]).ToList()),
                new VinaExcelSheet(
                    Name: "KhaoSat_VIN",
                    Title: "KHẢO SÁT GIAO XE THEO VIN",
                    Columns:
                    [
                        new VinaExcelColumn("Số Giao dịch"),
                        new VinaExcelColumn("Đại lý"),
                        new VinaExcelColumn("Khách hàng"),
                        new VinaExcelColumn("VIN"),
                        new VinaExcelColumn("Model"),
                        new VinaExcelColumn("CSKH"),
                        new VinaExcelColumn("Điểm TVBH", VinaExcelFormat.Integer),
                        new VinaExcelColumn("Điểm Xe", VinaExcelFormat.Integer),
                        new VinaExcelColumn("NPS", VinaExcelFormat.Integer)
                    ],
                    Rows: surveyRows.Select(s => (IReadOnlyList<object?>)
                    [
                        s.DealNo, s.DealerName, s.CustomerNameBuyer, s.VIN, s.ModelName, s.CSKHStatus, s.RatingSale, s.RatingVehicle, s.NpsScore
                    ]).ToList()),
                new VinaExcelSheet(
                    Name: "KhieuNai_SLA",
                    Title: "DANH SÁCH KHIẾU NẠI & ETICKET",
                    Columns:
                    [
                        new VinaExcelColumn("Mã KN"),
                        new VinaExcelColumn("eTicket"),
                        new VinaExcelColumn("Đại lý"),
                        new VinaExcelColumn("Khách hàng"),
                        new VinaExcelColumn("Biển số"),
                        new VinaExcelColumn("Phân loại"),
                        new VinaExcelColumn("Mức độ"),
                        new VinaExcelColumn("Trạng thái")
                    ],
                    Rows: compRows.Select(c => (IReadOnlyList<object?>)
                    [
                        c.ComplaintCode, c.TicketID, c.DealerCode, c.CustomerName, c.PlateNo, c.ComplaintTagName, c.ComplaintLevelName, c.ComplaintStatus
                    ]).ToList())
            ]);
            return (bytes, $"MiniHCC_BaoCaoDieuHanh_{DateTime.UtcNow.AddHours(7):yyyyMMdd}.xlsx");
        }

        if (key is "72h" or "care72h")
        {
            var rows = (await db.HccCusCare72hs.AsNoTracking().ToListAsync(ct)).OrderByDescending(x => x.ActualDeliveryDTimeUtc).ToList();
            var bytes = VinaExcelWriter.GenerateSingleSheet(
                "ChamSoc72h",
                [
                    new("Mã CSI"), new("Đại lý"), new("Số RO"), new("Khách hàng"), new("SĐT"),
                    new("Biển số"), new("VIN"), new("Dòng xe"), new("Trạng thái"), new("Điểm", VinaExcelFormat.Integer)
                ],
                rows.Select(r => (IReadOnlyList<object?>)[r.CusCareCodeSys, r.DealerName, r.RONo, r.CustomerName, r.CustomerPhone, r.PlateNo, r.VIN, r.ModelName, r.CusCareStatus, r.SatisfactionScore]).ToList(),
                "DANH SÁCH CHĂM SÓC 72H SAU DỊCH VỤ",
                "Hệ thống MiniHCC · Xuất chuẩn Unicode Excel");
            return (bytes, $"MiniHCC_ChamSoc72h_{DateTime.UtcNow.AddHours(7):yyyyMMdd}.xlsx");
        }

        if (key is "vin-survey" or "vinsurvey")
        {
            var rows = (await db.HccDlsVinSurveys.AsNoTracking().ToListAsync(ct)).OrderByDescending(x => x.DeliveryDate).ToList();
            var bytes = VinaExcelWriter.GenerateSingleSheet(
                "KhaoSatVIN",
                [
                    new("Số GD"), new("Đại lý"), new("TVBH"), new("Khách hàng"), new("SĐT"),
                    new("VIN"), new("Model"), new("Trạng thái CSKH"), new("Điểm TVBH", VinaExcelFormat.Integer), new("NPS", VinaExcelFormat.Integer)
                ],
                rows.Select(r => (IReadOnlyList<object?>)[r.DealNo, r.DealerName, r.SalesManName, r.CustomerNameBuyer, r.CustomerPhoneBuyer, r.VIN, r.ModelName, r.CSKHStatus, r.RatingSale, r.NpsScore]).ToList(),
                "KHẢO SÁT GIAO XE THEO VIN (HCCDlsVINSurvey)");
            return (bytes, $"MiniHCC_KhaoSatVIN_{DateTime.UtcNow.AddHours(7):yyyyMMdd}.xlsx");
        }

        if (key is "reports")
        {
            var rpt72 = await careService.Get72hSummaryReportAsync(ct);
            var board = await careService.GetVinSurveyByDealerReportAsync(ct);
            var bytes = VinaExcelWriter.GenerateMultiSheet(
            [
                new VinaExcelSheet(
                    "BaoCao72h_DaiLy",
                    [
                        new("Mã ĐL"), new("Tên Đại lý"), new("Tổng RO", VinaExcelFormat.Integer), new("RO Khách trả", VinaExcelFormat.Integer),
                        new("RO Bảo hiểm", VinaExcelFormat.Integer), new("Đã liên hệ", VinaExcelFormat.Integer), new("Chuyển KN", VinaExcelFormat.Integer),
                        new("Tỷ lệ (%)", VinaExcelFormat.Decimal), new("CSAT TB", VinaExcelFormat.Decimal)
                    ],
                    rpt72.Select(r => (IReadOnlyList<object?>)[r.DealerCode, r.DealerName, r.RoAll, r.RoCustomerPay, r.RoInsurance, r.ContactedCount, r.EscalatedCount, (object?)r.CompletionRate ?? "Chưa có", (object?)r.AvgScore ?? "Chưa có"]).ToList(),
                    "BÁO CÁO TỔNG HỢP CHĂM SÓC 72H THEO ĐẠI LÝ"),
                new VinaExcelSheet(
                    "XepHang_VIN_DaiLy",
                    [
                        new("Mã ĐL"), new("Tên Đại lý"), new("Khu vực"), new("Lượt KS VIN", VinaExcelFormat.Integer),
                        new("CSAT TB", VinaExcelFormat.Decimal), new("NPS TB", VinaExcelFormat.Decimal), new("Tỷ lệ 72h (%)", VinaExcelFormat.Decimal)
                    ],
                    board.Select(d => (IReadOnlyList<object?>)[d.DealerCode, d.DealerName, d.Region, d.VinSurveysCompleted, (object?)d.AvgCsat ?? "Chưa có", (object?)d.AvgNps ?? "Chưa có", (object?)d.Care72hRate ?? "Chưa có"]).ToList(),
                    "BẢNG XẾP HẠNG KHẢO SÁT VIN & CSAT THEO ĐẠI LÝ")
            ]);
            return (bytes, $"MiniHCC_BaoCaoTongHop_72h_VIN_{DateTime.UtcNow.AddHours(7):yyyyMMdd}.xlsx");
        }

        if (key is "appointments")
        {
            var apts = (await db.HccAppointments.AsNoTracking().ToListAsync(ct)).OrderByDescending(x => x.AppointmentDTimeUtc).ToList();
            var bytes = VinaExcelWriter.GenerateSingleSheet(
                "LichHenDichVu",
                [new("Mã hẹn"), new("Đại lý"), new("Loại hẹn"), new("Khách hàng"), new("SĐT"), new("Biển số"), new("Dòng xe"), new("Trạng thái"), new("Yêu cầu dịch vụ")],
                apts.Select(a => (IReadOnlyList<object?>)[a.AppointmentCodeSys, a.DealerName, a.AppointmentTypeName, a.CustomerName, a.CustomerPhone, a.PlateNo, a.ModelName, a.AppointmentStatus, a.AppointmentRequest ?? ""]).ToList(),
                "DANH SÁCH LỊCH HẸN DỊCH VỤ XƯỞNG 3S");
            return (bytes, $"MiniHCC_LichHenDichVu_{DateTime.UtcNow.AddHours(7):yyyyMMdd}.xlsx");
        }

        if (key is "noshows" or "noshow")
        {
            var ns = (await db.HccNoShows.AsNoTracking().ToListAsync(ct)).OrderByDescending(x => x.NoShowDTimeUtc).ToList();
            var bytes = VinaExcelWriter.GenerateSingleSheet(
                "GiaiCuuNoShow",
                [new("Mã No-Show"), new("Đại lý"), new("Khách hàng"), new("SĐT"), new("Biển số"), new("Dòng xe"), new("Số lần trễ", VinaExcelFormat.Integer), new("Trạng thái"), new("Mã lịch mới")],
                ns.Select(n => (IReadOnlyList<object?>)[n.NoShowCodeSys, n.DealerName, n.CustomerName, n.CustomerPhone, n.PlateNo, n.ModelName, n.QtyNoShow, n.NoShowStatus, n.RebookedAppointmentCode ?? ""]).ToList(),
                "DANH SÁCH GIẢI CỨU LỊCH HẸN NO-SHOW");
            return (bytes, $"MiniHCC_GiaiCuuNoShow_{DateTime.UtcNow.AddHours(7):yyyyMMdd}.xlsx");
        }

        if (key is "reminders")
        {
            var rems = (await db.HccCustomerReminders.AsNoTracking().ToListAsync(ct)).OrderBy(x => x.CusReminderDTimeUtc).ToList();
            var cars = (await db.HccCareCars.AsNoTracking().ToListAsync(ct)).OrderByDescending(x => x.CreateDTimeUtc).ToList();
            var bytes = VinaExcelWriter.GenerateMultiSheet(
            [
                new VinaExcelSheet(
                    "NhacBaoDuong",
                    [new("Mã Nhắc"), new("Loại nhắc"), new("Khách hàng"), new("SĐT"), new("Biển số"), new("Km hiện tại", VinaExcelFormat.Integer), new("Mốc nhắc Km", VinaExcelFormat.Integer), new("Trạng thái")],
                    rems.Select(r => (IReadOnlyList<object?>)[r.CusReminderCodeSys, r.CusReminderType, r.CustomerName, r.CustomerPhone, r.PlateNo, r.Km, r.CusReminderKm, r.ReminderStatus]).ToList(),
                    "DANH SÁCH NHẮC BẢO DƯỠNG ĐỊNH KỲ"),
                new VinaExcelSheet(
                    "CareCar",
                    [new("Mã CareCar"), new("Bản tin / Chiến dịch"), new("Chủ xe"), new("Biển số"), new("Dòng xe"), new("Liên hệ"), new("Trạng thái")],
                    cars.Select(c => (IReadOnlyList<object?>)[c.CareCarCodeSys, c.NewsletterType, c.CustomerNameHolder, c.PlateNo, c.ModelName, c.ContactStatus, c.CareCarStatus]).ToList(),
                    "CHIẾN DỊCH CHĂM SÓC XE CARECAR")
            ]);
            return (bytes, $"MiniHCC_NhacBaoDuong_CareCar_{DateTime.UtcNow.AddHours(7):yyyyMMdd}.xlsx");
        }

        if (key is "ro-history" or "ro")
        {
            var ros = (await db.SerRoStatusHistories.AsNoTracking().ToListAsync(ct)).OrderByDescending(x => x.CheckInDate).ToList();
            var bytes = VinaExcelWriter.GenerateSingleSheet(
                "TienDoXuongRO",
                [new("Số RO"), new("Đại lý"), new("Khách hàng"), new("SĐT"), new("Biển số"), new("Dòng xe"), new("CVDV"), new("Tổng dự toán", VinaExcelFormat.CurrencyVnd), new("Công đoạn")],
                ros.Select(r => (IReadOnlyList<object?>)[r.RONo, r.DealerName, r.CustomerName, r.CustomerPhone, r.PlateNo, r.ModelName, r.ServiceAdvisor, r.TotalAmount, r.StageStatus]).ToList(),
                "TIẾN ĐỘ SỬA CHỮA XƯỞNG DỊCH VỤ (SER_RO)");
            return (bytes, $"MiniHCC_TienDoXuongRO_{DateTime.UtcNow.AddHours(7):yyyyMMdd}.xlsx");
        }

        if (key is "complaints")
        {
            var comps = (await db.HccComplaints.AsNoTracking().ToListAsync(ct)).OrderByDescending(x => x.ComplaintDTimeUtc).ToList();
            var bytes = VinaExcelWriter.GenerateSingleSheet(
                "KhieuNaiSLA",
                [new("Mã KN"), new("eTicket"), new("Đại lý"), new("Khách hàng"), new("SĐT"), new("Biển số"), new("Phân loại"), new("Cấp độ"), new("Trạng thái")],
                comps.Select(c => (IReadOnlyList<object?>)[c.ComplaintCode, c.TicketID ?? "", c.DealerCode, c.CustomerName, c.CustomerPhone, c.PlateNo, c.ComplaintTagName, c.ComplaintLevelName, c.ComplaintStatus]).ToList(),
                "QUẢN LÝ KHIẾU NẠI & LEO THANG SLA");
            return (bytes, $"MiniHCC_KhieuNaiSLA_{DateTime.UtcNow.AddHours(7):yyyyMMdd}.xlsx");
        }

        if (key is "tickets")
        {
            var tks = (await db.EtTickets.AsNoTracking().ToListAsync(ct)).OrderByDescending(x => x.CreateDTimeUtc).ToList();
            var bytes = VinaExcelWriter.GenerateSingleSheet(
                "eTicketHoTro",
                [new("Mã Ticket"), new("Tiêu đề xử lý"), new("Khách hàng"), new("SĐT"), new("Bộ phận"), new("Mức SLA"), new("Ưu tiên"), new("Trạng thái")],
                tks.Select(t => (IReadOnlyList<object?>)[t.TicketID, t.TicketName, t.CustomerName, t.CustomerPhoneNo, t.DepartmentName, t.SlaLevel, t.TicketPriority, t.TicketStatus]).ToList(),
                "DANH SÁCH ETICKET HỖ TRỢ ĐA KÊNH");
            return (bytes, $"MiniHCC_eTicketHoTro_{DateTime.UtcNow.AddHours(7):yyyyMMdd}.xlsx");
        }

        if (key is "callbacks")
        {
            var cbs = (await db.CallCallbacks.AsNoTracking().ToListAsync(ct)).OrderByDescending(x => x.StartDTime).ToList();
            var rpt = await careService.GetCallDetailReportAsync(ct);
            var bytes = VinaExcelWriter.GenerateMultiSheet(
            [
                new VinaExcelSheet(
                    "TongDaiCallback",
                    [new("Mã Callback"), new("Đại lý"), new("SĐT Gọi nhỡ"), new("Nhánh Queue"), new("Agent"), new("Độ trễ (s)", VinaExcelFormat.Integer), new("Trạng thái"), new("Ghi chú")],
                    cbs.Select(c => (IReadOnlyList<object?>)[c.CallBackId, c.DealerName, c.RemoteNumber, c.CallBranchQueueName, c.AgentName, c.TimeDifferenceSec, c.CallBackStatus, c.Remark ?? ""]).ToList(),
                    "DANH SÁCH HÀNG ĐỢI TỔNG ĐÀI CALLBACK"),
                new VinaExcelSheet(
                    "BaoCaoCallDetail",
                    [new("Mã ĐL"), new("Đại lý"), new("Tổng gọi nhỡ", VinaExcelFormat.Integer), new("Đã gọi lại", VinaExcelFormat.Integer), new("Đang chờ", VinaExcelFormat.Integer), new("Phản hồi TB (s)", VinaExcelFormat.Decimal), new("Tỷ lệ (%)", VinaExcelFormat.Decimal)],
                    rpt.Select(r => (IReadOnlyList<object?>)[r.DealerCode, r.DealerName, r.TotalMissedCalls, r.CompletedCallbacks, r.PendingCallbacks, r.AvgResponseSec, (object?)r.CallbackRate ?? "Chưa có"]).ToList(),
                    "BÁO CÁO TỔNG ĐÀI CALLBACK THEO ĐẠI LÝ")
            ]);
            return (bytes, $"MiniHCC_TongDaiCallback_{DateTime.UtcNow.AddHours(7):yyyyMMdd}.xlsx");
        }

        if (key is "zalo-campaigns")
        {
            var cpns = (await db.CpnZaloCampaigns.AsNoTracking().ToListAsync(ct)).OrderByDescending(x => x.CreateDTimeUtc).ToList();
            var bytes = VinaExcelWriter.GenerateSingleSheet(
                "ChienDichZaloZNS",
                [new("Mã CD"), new("Tên Chiến dịch"), new("Nghiệp vụ"), new("Phân khúc mục tiêu"), new("Đã gửi", VinaExcelFormat.Integer), new("Thành công", VinaExcelFormat.Integer), new("Phản hồi", VinaExcelFormat.Integer), new("Trạng thái")],
                cpns.Select(c => (IReadOnlyList<object?>)[c.ZaloCpnCode, c.ZaloCpnName, c.CampaignTypeCode, c.TargetSegment, c.SentCount, c.DeliveredCount, c.SurveyCompletedCount, c.ZaloCpnStatus]).ToList(),
                "CHIẾN DỊCH ZALO ZNS & MINIAPP");
            return (bytes, $"MiniHCC_ChienDichZaloZNS_{DateTime.UtcNow.AddHours(7):yyyyMMdd}.xlsx");
        }

        if (key is "zalo-templates")
        {
            var tpls = await db.ZaloTemplates.AsNoTracking().OrderBy(x => x.TemplateId).ToListAsync(ct);
            var bytes = VinaExcelWriter.GenerateSingleSheet(
                "MauTinZaloZNS",
                [new("Template ID"), new("Tên mẫu Zalo"), new("Kênh"), new("SubForm"), new("Đơn giá (đ)", VinaExcelFormat.CurrencyVnd), new("Trạng thái"), new("Nội dung mẫu ZNS")],
                tpls.Select(t => (IReadOnlyList<object?>)[t.TemplateId, t.TemplateName, t.ChannelType, t.SubFormCode, t.PriceVnd, t.Status, t.PreviewContent]).ToList(),
                "DANH MỤC MẪU TIN ZALO ZNS");
            return (bytes, $"MiniHCC_MauTinZaloZNS_{DateTime.UtcNow.AddHours(7):yyyyMMdd}.xlsx");
        }

        if (key is "zalo" or "members")
        {
            var members = (await db.ReqMemberRegisters.AsNoTracking().ToListAsync(ct)).OrderByDescending(x => x.RegisterDate).ToList();
            var bytes = VinaExcelWriter.GenerateSingleSheet(
                "HoiVien_Zalo",
                [new("Mã ĐK"), new("Đại lý"), new("Khách hàng"), new("SĐT"), new("Biển số"), new("VIN"), new("Dòng xe"), new("Trạng thái"), new("NĐ 13 Mức 1"), new("NĐ 13 Mức 2")],
                members.Select(m => (IReadOnlyList<object?>)[m.ReqMemberRegisterCode, m.DLCodeRegis, m.CustomerName, m.CustomerPhoneNo, m.CarNo, m.VIN, m.ModelName, m.ReqMemberRegisterStatus, m.ConsentProfileAndLogin ? "Đã đồng ý" : "Chưa", m.ConsentPreferencesAndAiHistory ? "Có" : "Không"]).ToList(),
                "DANH SÁCH ĐĂNG KÝ HỘI VIÊN ZALO MINIAPP (NĐ 13/2023)");
            return (bytes, $"MiniHCC_DangKyHoiVien_{DateTime.UtcNow.AddHours(7):yyyyMMdd}.xlsx");
        }

        if (key is "garage")
        {
            var cars = await db.SerCustomerCars.AsNoTracking().OrderBy(x => x.CustomerCode).ToListAsync(ct);
            var bytes = VinaExcelWriter.GenerateSingleSheet(
                "GarageXeKH",
                [new("Mã KH"), new("Chủ xe"), new("SĐT"), new("Biển số"), new("Số VIN"), new("Dòng xe"), new("Số Km", VinaExcelFormat.Integer), new("Số Thẻ HV"), new("Hạng thẻ"), new("Điểm", VinaExcelFormat.Integer)],
                cars.Select(c => (IReadOnlyList<object?>)[c.CustomerCode, c.CustomerName, c.CustomerPhone, c.PlateNo, c.VIN, c.ModelName, c.CurrentKm, c.MemberNo ?? "Chưa cấp", c.CardTypeUse ?? "", c.PointAvail]).ToList(),
                "GARAGE XE KHÁCH HÀNG & THẺ HỘI VIÊN VINACORE");
            return (bytes, $"MiniHCC_GarageXeKhachHang_{DateTime.UtcNow.AddHours(7):yyyyMMdd}.xlsx");
        }

        // Master Data scopes (master or master:<entityKey>)
        var masterKey = key.StartsWith("master:", StringComparison.Ordinal) ? key["master:".Length..] : "dealers";
        var (sheetName, mTitle, mCols, mRows) = await LoadMasterExportDataAsync(masterKey, ct);
        var masterBytes = VinaExcelWriter.GenerateSingleSheet(sheetName, mCols, mRows, mTitle);
        return (masterBytes, $"MiniHCC_Master_{masterKey}_{DateTime.UtcNow.AddHours(7):yyyyMMdd}.xlsx");
    }

    public async Task<(byte[] Bytes, string FileName)> ExportPdfAsync(string scope = "overview", CancellationToken ct = default)
    {
        VinaUnicodeFontResolver.EnsureRegistered();
        var key = (scope ?? "overview").Trim().ToLowerInvariant();
        var summary = await careService.GetDashboardSummaryAsync(ct);

        if (key is "72h" or "care72h")
        {
            var rows = (await db.HccCusCare72hs.AsNoTracking().ToListAsync(ct)).OrderByDescending(x => x.ActualDeliveryDTimeUtc).Take(35).ToList();
            var bytes = VinaPdfWriter.Generate(new VinaPdfDocumentRequest
            {
                Title = "BÁO CÁO CHĂM SÓC KHÁCH HÀNG 72H SAU DỊCH VỤ",
                Subtitle = "Theo dõi cuộc gọi CSI 72h & tự động chuyển Khiếu nại (HCC_CusCare72h)",
                SystemName = "MiniHCC · Hệ thống Chăm sóc Khách hàng",
                DocumentCode = $"CSI72-{DateTime.UtcNow.AddHours(7):yyyyMMdd}",
                Landscape = true,
                Kpis =
                [
                    new("Tổng hồ sơ 72h", summary.Total72hQueue.ToString()),
                    new("Đã liên hệ", summary.Completed72hCalls.ToString()),
                    new("Tỷ lệ hoàn thành", $"{summary.Completion72hRate}%"),
                    new("Điểm hài lòng TB", $"{summary.Avg72hSatisfaction}/5")
                ],
                Columns =
                [
                    new("Mã CSI", 1.1),
                    new("Đại lý", 1.5),
                    new("Số RO", 1.1),
                    new("Khách hàng", 1.4),
                    new("Biển số", 0.9),
                    new("Dòng xe", 1.3),
                    new("TT", 0.5),
                    new("Điểm", 0.5, AlignRight: true)
                ],
                Rows = rows.Select(r => (IReadOnlyList<string>)
                [
                    r.CusCareCodeSys, r.DealerName, r.RONo, r.CustomerName, r.PlateNo, r.ModelName, r.CusCareStatus, r.SatisfactionScore?.ToString() ?? "—"
                ]).ToList(),
                SignOff = new VinaPdfSignOff("Trưởng nhóm Tổng đài 72h", "Trần Thị Minh Anh", "Giám đốc CSKH", "Nguyễn Hoàng Nam")
            });
            return (bytes, $"MiniHCC_ChamSoc72h_{DateTime.UtcNow.AddHours(7):yyyyMMdd}.pdf");
        }

        if (key is "vin-survey" or "vinsurvey")
        {
            var rows = (await db.HccDlsVinSurveys.AsNoTracking().ToListAsync(ct)).OrderByDescending(x => x.DeliveryDate).Take(35).ToList();
            var bytes = VinaPdfWriter.Generate(new VinaPdfDocumentRequest
            {
                Title = "BÁO CÁO KHẢO SÁT GIAO XE MỚI THEO VIN & CSAT ĐẠI LÝ",
                Subtitle = "Tổng hợp đánh giá TVBH, Chất lượng xe & NPS qua Zalo ZNS / Outbound",
                SystemName = "MiniHCC · Customer Care",
                DocumentCode = $"VIN-{DateTime.UtcNow.AddHours(7):yyyyMMdd}",
                Landscape = true,
                Kpis =
                [
                    new("Tổng xe giao VIN", summary.TotalVinSurveys.ToString()),
                    new("Đã khảo sát", summary.CompletedVinSurveys.ToString()),
                    new("Tỷ lệ phản hồi", $"{summary.VinSurveyResponseRate}%"),
                    new("NPS Trung bình", $"{summary.AvgNpsScore}/10")
                ],
                Columns =
                [
                    new("Số GD", 1.1),
                    new("Đại lý", 1.5),
                    new("Khách hàng", 1.3),
                    new("VIN", 1.3),
                    new("Model", 1.3),
                    new("Kênh", 0.8),
                    new("TVBH", 0.5, AlignRight: true),
                    new("NPS", 0.5, AlignRight: true)
                ],
                Rows = rows.Select(r => (IReadOnlyList<string>)
                [
                    r.DealNo, r.DealerName, r.CustomerNameBuyer, r.VIN, r.ModelName, r.SurveyChannel, r.RatingSale?.ToString() ?? "—", r.NpsScore?.ToString() ?? "—"
                ]).ToList(),
                SignOff = new VinaPdfSignOff("Chuyên viên Khảo sát", "Vũ Ngọc Thảo", "Quản lý Chất lượng", "Phạm Quốc Hưng")
            });
            return (bytes, $"MiniHCC_KhaoSatVIN_{DateTime.UtcNow.AddHours(7):yyyyMMdd}.pdf");
        }

        if (key is "reports")
        {
            var rpt72 = await careService.Get72hSummaryReportAsync(ct);
            var bytes = VinaPdfWriter.Generate(new VinaPdfDocumentRequest
            {
                Title = "BÁO CÁO TỔNG HỢP CHĂM SÓC 72H & XẾP HẠNG ĐẠI LÝ",
                Subtitle = "Thống kê RO, tỷ lệ hoàn thành gọi 72h, chuyển khiếu nại & điểm hài lòng theo Đại lý 3S",
                SystemName = "MiniHCC · Hệ thống Chăm sóc Khách hàng",
                DocumentCode = $"RPT72-{DateTime.UtcNow.AddHours(7):yyyyMMdd}",
                Landscape = true,
                Kpis =
                [
                    new("Hoàn thành 72h", $"{summary.Completion72hRate}%"),
                    new("CSAT 72h TB", $"{summary.Avg72hSatisfaction}/5"),
                    new("NPS Giao xe", $"{summary.AvgNpsScore}/10"),
                    new("Số Đại lý", rpt72.Count.ToString())
                ],
                Columns =
                [
                    new("Mã ĐL", 0.9),
                    new("Tên Đại lý", 1.8),
                    new("Tổng RO", 0.6, AlignRight: true),
                    new("RO Khách", 0.6, AlignRight: true),
                    new("RO BH", 0.6, AlignRight: true),
                    new("Đã LH", 0.6, AlignRight: true),
                    new("Chuyển KN", 0.6, AlignRight: true),
                    new("Tỷ lệ 72h", 0.7, AlignRight: true),
                    new("CSAT TB", 0.6, AlignRight: true)
                ],
                Rows = rpt72.Select(r => (IReadOnlyList<string>)
                [
                    r.DealerCode, r.DealerName, r.RoAll.ToString(), r.RoCustomerPay.ToString(), r.RoInsurance.ToString(),
                    r.ContactedCount.ToString(), r.EscalatedCount.ToString(), r.CompletionRate is null ? "Chưa có" : $"{r.CompletionRate}%", r.AvgScore?.ToString("0.00") ?? "Chưa có"
                ]).ToList(),
                SignOff = new VinaPdfSignOff("Trưởng nhóm Tổng đài 72h", "Trần Thị Minh Anh", "Giám đốc CSKH", "Nguyễn Hoàng Nam")
            });
            return (bytes, $"MiniHCC_BaoCaoTongHop_72h_VIN_{DateTime.UtcNow.AddHours(7):yyyyMMdd}.pdf");
        }

        if (key is "appointments")
        {
            var apts = (await db.HccAppointments.AsNoTracking().ToListAsync(ct)).OrderByDescending(x => x.AppointmentDTimeUtc).Take(40).ToList();
            var bytes = VinaPdfWriter.Generate(new VinaPdfDocumentRequest
            {
                Title = "DANH SÁCH LỊCH HẸN DỊCH VỤ XƯỞNG 3S",
                Subtitle = "Theo dõi đặt lịch hẹn bảo dưỡng định kỳ, sửa chữa chung & đồng sơn",
                SystemName = "MiniHCC · Điều phối Xưởng 3S",
                DocumentCode = $"APT-{DateTime.UtcNow.AddHours(7):yyyyMMdd}",
                Landscape = true,
                Kpis =
                [
                    new("Tổng lịch hẹn", apts.Count.ToString()),
                    new("Đã xác nhận", apts.Count(x => x.AppointmentStatus == "C").ToString()),
                    new("Hoàn tất", apts.Count(x => x.AppointmentStatus == "F").ToString()),
                    new("No-Show", apts.Count(x => x.AppointmentStatus == "N").ToString())
                ],
                Columns =
                [
                    new("Mã Hẹn", 1.1),
                    new("Đại lý", 1.4),
                    new("Loại hẹn", 1.0),
                    new("Khách hàng", 1.3),
                    new("SĐT", 0.9),
                    new("Biển số", 0.8),
                    new("Dòng xe", 1.2),
                    new("TT", 0.5)
                ],
                Rows = apts.Select(a => (IReadOnlyList<string>)
                [
                    a.AppointmentCodeSys, a.DealerName, a.AppointmentTypeName, a.CustomerName, a.CustomerPhone, a.PlateNo, a.ModelName, a.AppointmentStatus
                ]).ToList(),
                SignOff = new VinaPdfSignOff("Điều phối Xưởng", "Lê Đức Thịnh", "Quản đốc Dịch vụ", "Phạm Quốc Hưng")
            });
            return (bytes, $"MiniHCC_LichHenDichVu_{DateTime.UtcNow.AddHours(7):yyyyMMdd}.pdf");
        }

        if (key is "noshows" or "noshow")
        {
            var ns = (await db.HccNoShows.AsNoTracking().ToListAsync(ct)).OrderByDescending(x => x.NoShowDTimeUtc).Take(40).ToList();
            var bytes = VinaPdfWriter.Generate(new VinaPdfDocumentRequest
            {
                Title = "DANH SÁCH GIẢI CỨU LỊCH HẸN NO-SHOW",
                Subtitle = "Theo dõi khách lỡ hẹn xưởng dịch vụ & kết quả đặt lại lịch hẹn",
                SystemName = "MiniHCC · Điều phối Xưởng 3S",
                DocumentCode = $"NS-{DateTime.UtcNow.AddHours(7):yyyyMMdd}",
                Landscape = true,
                Kpis =
                [
                    new("Tổng No-Show", summary.TotalNoShows.ToString()),
                    new("Đã giải cứu", summary.RescuedNoShows.ToString()),
                    new("Tỷ lệ giải cứu", $"{summary.NoShowRescueRate}%"),
                    new("Chờ gọi lại", ns.Count(x => x.NoShowStatus == "P").ToString())
                ],
                Columns =
                [
                    new("Mã No-Show", 1.1),
                    new("Đại lý", 1.4),
                    new("Khách hàng", 1.3),
                    new("SĐT", 0.9),
                    new("Biển số", 0.8),
                    new("Dòng xe", 1.2),
                    new("Số lần", 0.5, AlignRight: true),
                    new("Trạng thái", 0.7),
                    new("Mã lịch mới", 1.0)
                ],
                Rows = ns.Select(n => (IReadOnlyList<string>)
                [
                    n.NoShowCodeSys, n.DealerName, n.CustomerName, n.CustomerPhone, n.PlateNo, n.ModelName, n.QtyNoShow.ToString(), n.NoShowStatus, n.RebookedAppointmentCode ?? "—"
                ]).ToList(),
                SignOff = new VinaPdfSignOff("Nhân viên Giải cứu", "Trần Thị Minh Anh", "Cố vấn Dịch vụ", "Lê Đức Thịnh")
            });
            return (bytes, $"MiniHCC_GiaiCuuNoShow_{DateTime.UtcNow.AddHours(7):yyyyMMdd}.pdf");
        }

        if (key is "reminders")
        {
            var rems = (await db.HccCustomerReminders.AsNoTracking().ToListAsync(ct)).OrderBy(x => x.CusReminderDTimeUtc).Take(40).ToList();
            var bytes = VinaPdfWriter.Generate(new VinaPdfDocumentRequest
            {
                Title = "DANH SÁCH NHẮC BẢO DƯỠNG & CHIẾN DỊCH CARECAR",
                Subtitle = "Nhắc mốc Km bảo dưỡng định kỳ qua Zalo ZNS & Tổng đài CSKH",
                SystemName = "MiniHCC · Hệ thống Chăm sóc Khách hàng",
                DocumentCode = $"REM-{DateTime.UtcNow.AddHours(7):yyyyMMdd}",
                Landscape = true,
                Columns =
                [
                    new("Mã Nhắc", 1.1),
                    new("Loại nhắc", 1.3),
                    new("Khách hàng", 1.3),
                    new("SĐT", 0.9),
                    new("Biển số", 0.8),
                    new("Km hiện tại", 0.7, AlignRight: true),
                    new("Mốc Km", 0.7, AlignRight: true),
                    new("Trạng thái", 1.1)
                ],
                Rows = rems.Select(r => (IReadOnlyList<string>)
                [
                    r.CusReminderCodeSys, r.CusReminderType, r.CustomerName, r.CustomerPhone, r.PlateNo, r.Km.ToString("N0"), r.CusReminderKm.ToString("N0"), r.ReminderStatus
                ]).ToList(),
                SignOff = new VinaPdfSignOff("Chuyên viên CSKH", "Trần Thị Minh Anh", "Quản lý Xưởng", "Lê Đức Thịnh")
            });
            return (bytes, $"MiniHCC_NhacBaoDuong_{DateTime.UtcNow.AddHours(7):yyyyMMdd}.pdf");
        }

        if (key is "ro-history" or "ro")
        {
            var ros = (await db.SerRoStatusHistories.AsNoTracking().ToListAsync(ct)).OrderByDescending(x => x.CheckInDate).Take(40).ToList();
            var bytes = VinaPdfWriter.Generate(new VinaPdfDocumentRequest
            {
                Title = "BÁO CÁO TIẾN ĐỘ SỬA CHỮA XƯỞNG DỊCH VỤ (SER_RO)",
                Subtitle = "Giám sát công đoạn tiếp nhận, sửa chữa, kiểm tra chất lượng & giao xe",
                SystemName = "MiniHCC · Điều phối Xưởng 3S",
                DocumentCode = $"RO-{DateTime.UtcNow.AddHours(7):yyyyMMdd}",
                Landscape = true,
                Columns =
                [
                    new("Số RO", 1.1),
                    new("Đại lý", 1.4),
                    new("Khách hàng", 1.3),
                    new("Biển số", 0.8),
                    new("Dòng xe", 1.2),
                    new("CVDV", 1.1),
                    new("Dự toán (đ)", 0.9, AlignRight: true),
                    new("Công đoạn", 1.0)
                ],
                Rows = ros.Select(r => (IReadOnlyList<string>)
                [
                    r.RONo, r.DealerName, r.CustomerName, r.PlateNo, r.ModelName, r.ServiceAdvisor, r.TotalAmount.ToString("N0"), r.StageStatus
                ]).ToList(),
                SignOff = new VinaPdfSignOff("Cố vấn Dịch vụ", "Lê Đức Thịnh", "Quản đốc Xưởng", "Phạm Quốc Hưng")
            });
            return (bytes, $"MiniHCC_TienDoXuongRO_{DateTime.UtcNow.AddHours(7):yyyyMMdd}.pdf");
        }

        if (key is "complaints")
        {
            var comps = (await db.HccComplaints.AsNoTracking().ToListAsync(ct)).OrderByDescending(x => x.ComplaintDTimeUtc).Take(40).ToList();
            var bytes = VinaPdfWriter.Generate(new VinaPdfDocumentRequest
            {
                Title = "BÁO CÁO QUẢN LÝ KHIẾU NẠI & LEO THANG SLA",
                Subtitle = "Giám sát xử lý khiếu nại khách hàng theo SLA 12h / 24h & eTicket đồng bộ",
                SystemName = "MiniHCC · Quản trị SLA & Khiếu nại",
                DocumentCode = $"CMP-{DateTime.UtcNow.AddHours(7):yyyyMMdd}",
                Landscape = true,
                Kpis =
                [
                    new("Tổng khiếu nại", comps.Count.ToString()),
                    new("Đang mở", summary.OpenComplaints.ToString()),
                    new("Quá hạn SLA", summary.SlaBreachedComplaints.ToString()),
                    new("Tuân thủ SLA", $"{summary.ComplaintSlaRate}%")
                ],
                Columns =
                [
                    new("Mã KN", 1.0),
                    new("eTicket", 1.0),
                    new("Đại lý", 0.9),
                    new("Khách hàng", 1.3),
                    new("SĐT", 0.9),
                    new("Biển số", 0.8),
                    new("Phân loại", 1.3),
                    new("Cấp độ", 0.9),
                    new("TT", 0.5)
                ],
                Rows = comps.Select(c => (IReadOnlyList<string>)
                [
                    c.ComplaintCode, c.TicketID ?? "—", c.DealerCode, c.CustomerName, c.CustomerPhone, c.PlateNo, c.ComplaintTagName, c.ComplaintLevelName, c.ComplaintStatus
                ]).ToList(),
                SignOff = new VinaPdfSignOff("Trưởng ca Xử lý KN", "Trần Thị Minh Anh", "Giám đốc CSKH", "Nguyễn Hoàng Nam")
            });
            return (bytes, $"MiniHCC_KhieuNaiSLA_{DateTime.UtcNow.AddHours(7):yyyyMMdd}.pdf");
        }

        if (key is "tickets")
        {
            var tks = (await db.EtTickets.AsNoTracking().ToListAsync(ct)).OrderByDescending(x => x.CreateDTimeUtc).Take(40).ToList();
            var bytes = VinaPdfWriter.Generate(new VinaPdfDocumentRequest
            {
                Title = "DANH SÁCH ETICKET HỖ TRỢ ĐA KÊNH",
                Subtitle = "Theo dõi phiếu hỗ trợ khách hàng đồng bộ từ Khiếu nại, CSKH 72h & Hotline",
                SystemName = "MiniHCC · eTicket Center",
                DocumentCode = $"ETK-{DateTime.UtcNow.AddHours(7):yyyyMMdd}",
                Landscape = true,
                Columns =
                [
                    new("Mã Ticket", 1.0),
                    new("Tiêu đề xử lý", 2.0),
                    new("Khách hàng", 1.2),
                    new("SĐT", 0.9),
                    new("Bộ phận", 1.2),
                    new("Mức SLA", 0.8),
                    new("Ưu tiên", 0.7),
                    new("Trạng thái", 0.8)
                ],
                Rows = tks.Select(t => (IReadOnlyList<string>)
                [
                    t.TicketID, t.TicketName, t.CustomerName, t.CustomerPhoneNo, t.DepartmentName, t.SlaLevel, t.TicketPriority, t.TicketStatus
                ]).ToList(),
                SignOff = new VinaPdfSignOff("Điều phối eTicket", "Trần Thị Minh Anh", "Giám đốc CSKH", "Nguyễn Hoàng Nam")
            });
            return (bytes, $"MiniHCC_eTicketHoTro_{DateTime.UtcNow.AddHours(7):yyyyMMdd}.pdf");
        }

        if (key is "callbacks")
        {
            var cbs = (await db.CallCallbacks.AsNoTracking().ToListAsync(ct)).OrderByDescending(x => x.StartDTime).Take(40).ToList();
            var bytes = VinaPdfWriter.Generate(new VinaPdfDocumentRequest
            {
                Title = "BÁO CÁO TỔNG ĐÀI CALLBACK & HÀNG ĐỢI GỌI NHỠ",
                Subtitle = "Thống kê cuộc gọi nhỡ, thời gian phản hồi & trạng thái gọi lại khách hàng",
                SystemName = "MiniHCC · Contact Center",
                DocumentCode = $"CALL-{DateTime.UtcNow.AddHours(7):yyyyMMdd}",
                Landscape = true,
                Columns =
                [
                    new("Mã Callback", 1.0),
                    new("Đại lý", 1.4),
                    new("SĐT Gọi nhỡ", 0.9),
                    new("Nhánh Queue", 1.4),
                    new("Agent", 1.1),
                    new("Độ trễ (s)", 0.7, AlignRight: true),
                    new("Trạng thái", 0.9)
                ],
                Rows = cbs.Select(c => (IReadOnlyList<string>)
                [
                    c.CallBackId, c.DealerName, c.RemoteNumber, c.CallBranchQueueName, c.AgentName, c.TimeDifferenceSec.ToString(), c.CallBackStatus
                ]).ToList(),
                SignOff = new VinaPdfSignOff("Trưởng ca Tổng đài", "Nguyễn Thu Hà", "Giám đốc CSKH", "Nguyễn Hoàng Nam")
            });
            return (bytes, $"MiniHCC_TongDaiCallback_{DateTime.UtcNow.AddHours(7):yyyyMMdd}.pdf");
        }

        if (key is "zalo-campaigns")
        {
            var cpns = (await db.CpnZaloCampaigns.AsNoTracking().ToListAsync(ct)).OrderByDescending(x => x.CreateDTimeUtc).Take(40).ToList();
            var bytes = VinaPdfWriter.Generate(new VinaPdfDocumentRequest
            {
                Title = "BÁO CÁO CHIẾN DỊCH ZALO ZNS & MINIAPP",
                Subtitle = "Theo dõi hiệu quả gửi tin ZNS khảo sát, nhắc bảo dưỡng & chăm sóc khách hàng",
                SystemName = "MiniHCC · Zalo Marketing",
                DocumentCode = $"ZCP-{DateTime.UtcNow.AddHours(7):yyyyMMdd}",
                Landscape = true,
                Kpis =
                [
                    new("Tổng tin đã gửi", summary.TotalZaloSent.ToString("N0")),
                    new("Nhận thành công", summary.TotalZaloDelivered.ToString("N0")),
                    new("Tỷ lệ tới tay", $"{summary.ZaloDeliveryRate}%"),
                    new("Số chiến dịch", cpns.Count.ToString())
                ],
                Columns =
                [
                    new("Mã CD", 1.0),
                    new("Tên Chiến dịch", 1.8),
                    new("Nghiệp vụ", 1.0),
                    new("Phân khúc", 1.4),
                    new("Đã gửi", 0.7, AlignRight: true),
                    new("Thành công", 0.7, AlignRight: true),
                    new("Phản hồi", 0.7, AlignRight: true),
                    new("TT", 0.4)
                ],
                Rows = cpns.Select(c => (IReadOnlyList<string>)
                [
                    c.ZaloCpnCode, c.ZaloCpnName, c.CampaignTypeCode, c.TargetSegment, c.SentCount.ToString("N0"), c.DeliveredCount.ToString("N0"), c.SurveyCompletedCount.ToString("N0"), c.ZaloCpnStatus
                ]).ToList(),
                SignOff = new VinaPdfSignOff("Chuyên viên Zalo OA", "Vũ Ngọc Thảo", "Giám đốc Marketing", "Nguyễn Hoàng Nam")
            });
            return (bytes, $"MiniHCC_ChienDichZaloZNS_{DateTime.UtcNow.AddHours(7):yyyyMMdd}.pdf");
        }

        if (key is "zalo-templates")
        {
            var tpls = await db.ZaloTemplates.AsNoTracking().OrderBy(x => x.TemplateId).Take(40).ToListAsync(ct);
            var bytes = VinaPdfWriter.Generate(new VinaPdfDocumentRequest
            {
                Title = "DANH MỤC MẪU TIN ZALO ZNS & MINIAPP",
                Subtitle = "Quản trị mẫu thông báo ZNS được duyệt bởi Zalo OA",
                SystemName = "MiniHCC · Zalo Marketing",
                DocumentCode = $"ZTPL-{DateTime.UtcNow.AddHours(7):yyyyMMdd}",
                Landscape = true,
                Columns =
                [
                    new("Template ID", 1.0),
                    new("Tên mẫu Zalo", 1.5),
                    new("Kênh", 0.7),
                    new("SubForm", 0.9),
                    new("Đơn giá", 0.6, AlignRight: true),
                    new("Trạng thái", 0.7),
                    new("Nội dung mẫu ZNS", 2.4)
                ],
                Rows = tpls.Select(t => (IReadOnlyList<string>)
                [
                    t.TemplateId, t.TemplateName, t.ChannelType, t.SubFormCode, $"{t.PriceVnd:N0} đ", t.Status, t.PreviewContent
                ]).ToList(),
                SignOff = new VinaPdfSignOff("Chuyên viên Zalo OA", "Vũ Ngọc Thảo", "Quản lý Nội dung", "Nguyễn Hoàng Nam")
            });
            return (bytes, $"MiniHCC_MauTinZaloZNS_{DateTime.UtcNow.AddHours(7):yyyyMMdd}.pdf");
        }

        if (key is "zalo" or "members")
        {
            var members = (await db.ReqMemberRegisters.AsNoTracking().ToListAsync(ct)).OrderByDescending(x => x.RegisterDate).Take(40).ToList();
            var bytes = VinaPdfWriter.Generate(new VinaPdfDocumentRequest
            {
                Title = "DANH SÁCH ĐĂNG KÝ HỘI VIÊN ZALO MINIAPP (NĐ 13/2023)",
                Subtitle = "Hồ sơ đăng ký thẻ hội viên kèm trạng thái đồng thuận Nghị định 13/2023/NĐ-CP",
                SystemName = "MiniHCC · Loyalty & NĐ 13/2023",
                DocumentCode = $"MEM-{DateTime.UtcNow.AddHours(7):yyyyMMdd}",
                Landscape = true,
                Columns =
                [
                    new("Mã ĐK", 1.0),
                    new("Đại lý", 0.9),
                    new("Họ và tên", 1.3),
                    new("SĐT", 0.9),
                    new("Biển số", 0.8),
                    new("Số VIN", 1.3),
                    new("NĐ 13/2023", 0.8),
                    new("TT", 0.5)
                ],
                Rows = members.Select(m => (IReadOnlyList<string>)
                [
                    m.ReqMemberRegisterCode, m.DLCodeRegis, m.CustomerName, m.CustomerPhoneNo, m.CarNo, m.VIN,
                    m.ConsentProfileAndLogin ? (m.ConsentPreferencesAndAiHistory ? "Mức 1+2" : "Mức 1") : "Chưa",
                    m.ReqMemberRegisterStatus
                ]).ToList(),
                SignOff = new VinaPdfSignOff("Kiểm duyệt Hội viên", "Vũ Ngọc Thảo", "Giám đốc CSKH", "Nguyễn Hoàng Nam")
            });
            return (bytes, $"MiniHCC_DangKyHoiVien_{DateTime.UtcNow.AddHours(7):yyyyMMdd}.pdf");
        }

        if (key is "garage")
        {
            var cars = await db.SerCustomerCars.AsNoTracking().OrderBy(x => x.CustomerCode).Take(40).ToListAsync(ct);
            var bytes = VinaPdfWriter.Generate(new VinaPdfDocumentRequest
            {
                Title = "GARAGE XE KHÁCH HÀNG & THẺ HỘI VIÊN VINACORE",
                Subtitle = "Danh sách đồng bộ xe VIN, số Km hiện tại, thẻ hội viên & điểm tích lũy",
                SystemName = "MiniHCC · Garage & Loyalty",
                DocumentCode = $"GAR-{DateTime.UtcNow.AddHours(7):yyyyMMdd}",
                Landscape = true,
                Columns =
                [
                    new("Mã KH", 0.9),
                    new("Chủ xe", 1.3),
                    new("SĐT", 0.9),
                    new("Biển số", 0.8),
                    new("Số VIN", 1.3),
                    new("Dòng xe", 1.3),
                    new("Km", 0.7, AlignRight: true),
                    new("Số Thẻ HV", 1.0),
                    new("Hạng", 0.6),
                    new("Điểm", 0.6, AlignRight: true)
                ],
                Rows = cars.Select(c => (IReadOnlyList<string>)
                [
                    c.CustomerCode, c.CustomerName, c.CustomerPhone, c.PlateNo, c.VIN, c.ModelName,
                    c.CurrentKm.ToString("N0"), c.MemberNo ?? "Chưa cấp", c.CardTypeUse ?? "—", c.PointAvail.ToString("N0")
                ]).ToList(),
                SignOff = new VinaPdfSignOff("Quản trị Dữ liệu", "Vũ Ngọc Thảo", "Giám đốc CSKH", "Nguyễn Hoàng Nam")
            });
            return (bytes, $"MiniHCC_GarageXeKhachHang_{DateTime.UtcNow.AddHours(7):yyyyMMdd}.pdf");
        }

        if (key.StartsWith("master", StringComparison.Ordinal))
        {
            var masterKey = key.StartsWith("master:", StringComparison.Ordinal) ? key["master:".Length..] : "dealers";
            var (_, mTitle, mCols, mRows) = await LoadMasterExportDataAsync(masterKey, ct);
            var bytes = VinaPdfWriter.Generate(new VinaPdfDocumentRequest
            {
                Title = mTitle,
                Subtitle = $"Danh mục Master chuẩn hệ thống MiniHCC · {mRows.Count} bản ghi",
                SystemName = "MiniHCC · Master Data Hub",
                DocumentCode = $"MST-{DateTime.UtcNow.AddHours(7):yyyyMMdd}",
                Landscape = mCols.Count > 5,
                Columns = mCols.Select(c => new VinaPdfColumn(c.Header, 1.0, c.Format == VinaExcelFormat.Integer)).ToList(),
                Rows = mRows.Select(r => (IReadOnlyList<string>)r.Select(cell => cell?.ToString() ?? "").ToList()).ToList(),
                SignOff = new VinaPdfSignOff("Quản trị Dữ liệu", "Vũ Ngọc Thảo", "Giám đốc Hệ thống", "Nguyễn Hoàng Nam")
            });
            return (bytes, $"MiniHCC_Master_{masterKey}_{DateTime.UtcNow.AddHours(7):yyyyMMdd}.pdf");
        }

        // Executive Overview PDF (Default)
        var overviewBytes = VinaPdfWriter.Generate(new VinaPdfDocumentRequest
        {
            Title = "BÁO CÁO ĐIỀU HÀNH CHĂM SÓC KHÁCH HÀNG MINIHCC",
            Subtitle = "Tổng hợp CSI 72h, Khảo sát Giao xe VIN, Giải cứu No-Show, Khiếu nại SLA & Zalo ZNS",
            SystemName = "MiniHCC · Hệ sinh thái VinaCore",
            DocumentCode = $"HCC-EXEC-{DateTime.UtcNow.AddHours(7):yyyyMMdd}",
            Landscape = true,
            MetaLines =
            [
                $"Ngày xuất: {DateTime.UtcNow.AddHours(7):dd/MM/yyyy HH:mm} (UTC+7)",
                $"Tỷ lệ Zalo ZNS thành công: {summary.ZaloDeliveryRate}% ({summary.TotalZaloDelivered}/{summary.TotalZaloSent} tin)",
                $"Hồ sơ Hội viên chờ duyệt: {summary.PendingMemberApprovals} | Callback chờ gọi: {summary.PendingCallbacks}"
            ],
            Kpis =
            [
                new("Hoàn thành CSKH 72h", $"{summary.Completion72hRate}% ({summary.Completed72hCalls}/{summary.Total72hQueue})"),
                new("NPS Khảo sát VIN", $"{summary.AvgNpsScore}/10 ({summary.VinSurveyResponseRate}% phản hồi)"),
                new("Giải cứu No-Show", $"{summary.NoShowRescueRate}% ({summary.RescuedNoShows}/{summary.TotalNoShows} xe)"),
                new("Tuân thủ SLA Khiếu nại", $"{summary.ComplaintSlaRate}% ({summary.OpenComplaints} đang mở)")
            ],
            Columns =
            [
                new("Mã ĐL", 0.9),
                new("Tên Đại lý", 1.8),
                new("Khu vực", 0.8),
                new("CSKH 72h", 0.7, AlignRight: true),
                new("Tỷ lệ 72h", 0.7, AlignRight: true),
                new("KS VIN", 0.7, AlignRight: true),
                new("CSAT TB", 0.7, AlignRight: true),
                new("NPS TB", 0.7, AlignRight: true),
                new("KN Mở", 0.6, AlignRight: true)
            ],
            Rows = summary.DealerLeaderboard.Select(d => (IReadOnlyList<string>)
            [
                d.DealerCode,
                d.DealerName,
                d.Region,
                d.Care72hTotal.ToString(),
                d.Care72hRate is null ? "Chưa có" : $"{d.Care72hRate}%",
                d.VinSurveysCompleted.ToString(),
                d.AvgCsat?.ToString("0.00") ?? "Chưa có",
                d.AvgNps?.ToString("0.0") ?? "Chưa có",
                d.OpenComplaints.ToString()
            ]).ToList(),
            SignOff = new VinaPdfSignOff("Người lập báo cáo", "Trần Thị Minh Anh", "Giám đốc Điều hành CSKH", "Nguyễn Hoàng Nam")
        });

        return (overviewBytes, $"MiniHCC_BaoCaoDieuHanh_{DateTime.UtcNow.AddHours(7):yyyyMMdd}.pdf");
    }

    private async Task<(string SheetName, string Title, List<VinaExcelColumn> Columns, List<IReadOnlyList<object?>> Rows)>
        LoadMasterExportDataAsync(string masterKey, CancellationToken ct)
    {
        switch (masterKey)
        {
            case "dealer-locations":
            {
                var list = await db.MstDealerLocations.AsNoTracking().OrderBy(x => x.DealerLocationCode).ToListAsync(ct);
                return (
                    "DiemBanHang",
                    "DANH MỤC ĐIỂM BÁN HÀNG 3S/2S (MstDealerLocation)",
                    [new("Mã Điểm BH"), new("Mã ĐL"), new("Tên Điểm bán hàng"), new("Chuẩn"), new("Địa chỉ"), new("Trạng thái")],
                    list.Select(x => (IReadOnlyList<object?>)[x.DealerLocationCode, x.DealerCode, x.DealerLocationName, x.DealerType, x.DealerAddress, x.FlagActive ? "Hoạt động" : "Ngưng"]).ToList());
            }
            case "car-models":
            {
                var list = await db.MstCarModels.AsNoTracking().OrderBy(x => x.ModelCode).ToListAsync(ct);
                return (
                    "DongXe",
                    "DANH MỤC DÒNG XE VINACORE (MstCarModel)",
                    [new("Mã Model"), new("Tên Dòng xe"), new("Hiệu xe"), new("Phân khúc"), new("Theo dõi KN"), new("Trạng thái")],
                    list.Select(x => (IReadOnlyList<object?>)[x.ModelCode, x.ModelName, x.TradeMarkName, x.Segment, x.FlagComplaint ? "Có" : "Không", x.FlagActive ? "Hoạt động" : "Ngưng"]).ToList());
            }
            case "appointment-types":
            {
                var list = await db.MstAppointmentTypes.AsNoTracking().OrderBy(x => x.AppointmentType).ToListAsync(ct);
                return (
                    "LoaiLichHen",
                    "DANH MỤC LOẠI LỊCH HẸN (MstAppointmentType)",
                    [new("Mã Loại hẹn"), new("Tên Loại lịch hẹn"), new("Thời lượng (phút)", VinaExcelFormat.Integer), new("Ghi chú"), new("Trạng thái")],
                    list.Select(x => (IReadOnlyList<object?>)[x.AppointmentType, x.AppointmentTypeName, x.DefaultDurationMin, x.Remark ?? "", x.FlagActive ? "Hoạt động" : "Ngưng"]).ToList());
            }
            case "complaint-groups":
            {
                var list = await db.MstComplaintGroupTypes.AsNoTracking().OrderBy(x => x.ComplaintGroupType).ToListAsync(ct);
                return (
                    "NhomKhieuNai",
                    "DANH MỤC NHÓM KHIẾU NẠI (MstComplaintGroupType)",
                    [new("Mã Nhóm KN"), new("Tên Nhóm Khiếu nại"), new("SLA Chuẩn (giờ)", VinaExcelFormat.Integer), new("Ghi chú"), new("Trạng thái")],
                    list.Select(x => (IReadOnlyList<object?>)[x.ComplaintGroupType, x.ComplaintGroupTypeName, x.DefaultSlaHours, x.Remark ?? "", x.FlagActive ? "Hoạt động" : "Ngưng"]).ToList());
            }
            case "complaint-tags":
            {
                var list = await db.MstComplaintTags.AsNoTracking().OrderBy(x => x.ComplaintTagCode).ToListAsync(ct);
                return (
                    "TagKhieuNai",
                    "DANH MỤC PHÂN LOẠI KHIẾU NẠI (MstComplaintTag)",
                    [new("Mã Tag KN"), new("Tên Tag Khiếu nại"), new("Trọng số", VinaExcelFormat.Integer), new("Ghi chú"), new("Trạng thái")],
                    list.Select(x => (IReadOnlyList<object?>)[x.ComplaintTagCode, x.ComplaintTagName, x.SeverityWeight, x.Remark ?? "", x.FlagActive ? "Hoạt động" : "Ngưng"]).ToList());
            }
            case "customer-sources":
            {
                var list = await db.MstCustomerSources.AsNoTracking().OrderBy(x => x.CustomerSourceCode).ToListAsync(ct);
                return (
                    "NguonKhachHang",
                    "DANH MỤC NGUỒN KHÁCH HÀNG (MstCustomerSource)",
                    [new("Mã Nguồn"), new("Tên Nguồn Khách hàng"), new("Kênh"), new("Ghi chú"), new("Trạng thái")],
                    list.Select(x => (IReadOnlyList<object?>)[x.CustomerSourceCode, x.CustomerSourceName, x.ChannelCategory, x.Remark ?? "", x.FlagActive ? "Hoạt động" : "Ngưng"]).ToList());
            }
            case "customer-tags":
            {
                var list = await db.MstCustomerTags.AsNoTracking().OrderBy(x => x.CustomerTagCode).ToListAsync(ct);
                return (
                    "TagKhachHang",
                    "DANH MỤC TAG KHÁCH HÀNG & HẠNG THẺ (MstCustomerTag)",
                    [new("Mã Tag"), new("Tên Nhãn / Hạng"), new("Màu hiển thị"), new("Ghi chú"), new("Trạng thái")],
                    list.Select(x => (IReadOnlyList<object?>)[x.CustomerTagCode, x.CustomerTagName, x.BadgeColor, x.Remark ?? "", x.FlagActive ? "Hoạt động" : "Ngưng"]).ToList());
            }
            case "trademarks":
            {
                var list = await db.MstTradeMarks.AsNoTracking().OrderBy(x => x.TradeMarkCode).ToListAsync(ct);
                return (
                    "HieuXe",
                    "DANH MỤC HIỆU XE (MstTradeMark)",
                    [new("Mã Hiệu xe"), new("Tên Thương hiệu"), new("Xuất xứ"), new("Trạng thái")],
                    list.Select(x => (IReadOnlyList<object?>)[x.TradeMarkCode, x.TradeMarkName, x.CountryOrigin, x.FlagActive ? "Hoạt động" : "Ngưng"]).ToList());
            }
            case "sys-configs":
            {
                var list = await db.MstSysConfigs.AsNoTracking().OrderBy(x => x.ConfigKey).ToListAsync(ct);
                return (
                    "CauHinhHeThong",
                    "DANH MỤC CẤU HÌNH HỆ THỐNG (MstSysConfig)",
                    [new("Khóa Cấu hình"), new("Nhóm"), new("Giá trị"), new("Mô tả quy tắc"), new("Trạng thái")],
                    list.Select(x => (IReadOnlyList<object?>)[x.ConfigKey, x.ConfigGroup, x.ConfigValue, x.Description, x.FlagActive ? "Bật" : "Tắt"]).ToList());
            }
            default:
            {
                var list = await db.MstDealers.AsNoTracking().OrderBy(d => d.DealerCode).ToListAsync(ct);
                return (
                    "Master_DaiLy",
                    "DANH MỤC ĐẠI LÝ VINACORE (MstDealer)",
                    [new("Mã ĐL"), new("Tên Đại lý"), new("Khu vực"), new("Tỉnh/TP"), new("Hotline"), new("Số khoang", VinaExcelFormat.Integer), new("Quản lý"), new("Email")],
                    list.Select(d => (IReadOnlyList<object?>)[d.DealerCode, d.DealerName, d.Region, d.ProvinceName, d.Hotline, d.ServiceBayCount, d.ManagerName, d.Email]).ToList());
            }
        }
    }

    private static string JsonCellToString(JsonElement el) => el.ValueKind switch
    {
        JsonValueKind.String => el.GetString() ?? string.Empty,
        JsonValueKind.Null or JsonValueKind.Undefined => string.Empty,
        JsonValueKind.True => "Có",
        JsonValueKind.False => "Không",
        _ => el.ToString()
    };

    private static string SheetNameSlug(string text)
    {
        var invalid = new[] { '\\', '/', '?', '*', '[', ']', ':' };
        var cleaned = new string(text.Where(ch => !invalid.Contains(ch)).ToArray()).Trim();
        if (string.IsNullOrEmpty(cleaned)) cleaned = "DuLieu";
        return cleaned.Length > 31 ? cleaned[..31] : cleaned;
    }

    private static string FileSlug(string text)
    {
        var normalized = text.ToLowerInvariant().Normalize(System.Text.NormalizationForm.FormD);
        var sb = new System.Text.StringBuilder(normalized.Length);
        foreach (var ch in normalized)
        {
            if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(ch) == System.Globalization.UnicodeCategory.NonSpacingMark)
                continue;
            if (ch == 'đ') sb.Append('d');
            else if (char.IsLetterOrDigit(ch)) sb.Append(ch);
            else if (sb.Length > 0 && sb[^1] != '_') sb.Append('_');
        }
        var res = sb.ToString().Trim('_');
        return string.IsNullOrEmpty(res) ? "minihcc_export" : res;
    }
}
