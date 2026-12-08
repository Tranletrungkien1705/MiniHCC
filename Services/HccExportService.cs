using Microsoft.EntityFrameworkCore;
using MiniHCC.Data;
using VinaCore.Core.Excel;
using VinaCore.Core.Pdf;

namespace MiniHCC.Services;

public sealed class HccExportService(AppDbContext db, HccCareService careService)
{
    public async Task<(byte[] Bytes, string FileName)> ExportExcelAsync(string scope = "overview", CancellationToken ct = default)
    {
        var key = (scope ?? "overview").Trim().ToLowerInvariant();
        if (key == "overview" || key == "dashboard")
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
                        d.DealerName, d.Region, d.Care72hTotal, d.Care72hRate, d.VinSurveysCompleted, d.AvgCsat, d.AvgNps, d.OpenComplaints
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
            return (bytes, $"MiniHCC_ChamSoc72h_{DateTime.UtcNow:yyyyMMdd}.xlsx");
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
            return (bytes, $"MiniHCC_KhaoSatVIN_{DateTime.UtcNow:yyyyMMdd}.xlsx");
        }

        if (key is "appointments" or "noshow")
        {
            var apts = (await db.HccAppointments.AsNoTracking().ToListAsync(ct)).OrderByDescending(x => x.AppointmentDTimeUtc).ToList();
            var ns = (await db.HccNoShows.AsNoTracking().ToListAsync(ct)).OrderByDescending(x => x.NoShowDTimeUtc).ToList();
            var bytes = VinaExcelWriter.GenerateMultiSheet(
            [
                new VinaExcelSheet("LichHen",
                    [new("Mã hẹn"), new("Đại lý"), new("Loại hẹn"), new("Khách hàng"), new("SĐT"), new("Biển số"), new("Dòng xe"), new("Trạng thái")],
                    apts.Select(a => (IReadOnlyList<object?>)[a.AppointmentCodeSys, a.DealerName, a.AppointmentTypeName, a.CustomerName, a.CustomerPhone, a.PlateNo, a.ModelName, a.AppointmentStatus]).ToList(),
                    "DANH SÁCH LỊCH HẸN DỊCH VỤ"),
                new VinaExcelSheet("GiaiCuuNoShow",
                    [new("Mã No-Show"), new("Đại lý"), new("Khách hàng"), new("SĐT"), new("Biển số"), new("Số lần trễ", VinaExcelFormat.Integer), new("Trạng thái"), new("Mã lịch mới")],
                    ns.Select(n => (IReadOnlyList<object?>)[n.NoShowCodeSys, n.DealerName, n.CustomerName, n.CustomerPhone, n.PlateNo, n.QtyNoShow, n.NoShowStatus, n.RebookedAppointmentCode]).ToList(),
                    "DANH SÁCH GIẢI CỨU NO-SHOW")
            ]);
            return (bytes, $"MiniHCC_LichHen_NoShow_{DateTime.UtcNow:yyyyMMdd}.xlsx");
        }

        if (key is "complaints" or "tickets" or "callbacks")
        {
            var comps = (await db.HccComplaints.AsNoTracking().ToListAsync(ct)).OrderByDescending(x => x.ComplaintDTimeUtc).ToList();
            var bytes = VinaExcelWriter.GenerateSingleSheet(
                "KhieuNai",
                [new("Mã KN"), new("eTicket"), new("Đại lý"), new("Khách hàng"), new("SĐT"), new("Biển số"), new("Phân loại"), new("Cấp độ"), new("Trạng thái")],
                comps.Select(c => (IReadOnlyList<object?>)[c.ComplaintCode, c.TicketID, c.DealerCode, c.CustomerName, c.CustomerPhone, c.PlateNo, c.ComplaintTagName, c.ComplaintLevelName, c.ComplaintStatus]).ToList(),
                "QUẢN LÝ KHIẾU NẠI & SLA");
            return (bytes, $"MiniHCC_KhieuNai_{DateTime.UtcNow:yyyyMMdd}.xlsx");
        }

        if (key is "zalo" or "members" or "garage")
        {
            var members = (await db.ReqMemberRegisters.AsNoTracking().ToListAsync(ct)).OrderByDescending(x => x.RegisterDate).ToList();
            var bytes = VinaExcelWriter.GenerateSingleSheet(
                "HoiVien_Zalo",
                [new("Mã ĐK"), new("Đại lý"), new("Khách hàng"), new("SĐT"), new("Biển số"), new("VIN"), new("Dòng xe"), new("Trạng thái"), new("NĐ 13 Mức 1"), new("NĐ 13 Mức 2")],
                members.Select(m => (IReadOnlyList<object?>)[m.ReqMemberRegisterCode, m.DLCodeRegis, m.CustomerName, m.CustomerPhoneNo, m.CarNo, m.VIN, m.ModelName, m.ReqMemberRegisterStatus, m.ConsentProfileAndLogin ? "Đã đồng ý" : "Chưa", m.ConsentPreferencesAndAiHistory ? "Có" : "Không"]).ToList(),
                "DANH SÁCH ĐĂNG KÝ HỘI VIÊN ZALO MINIAPP");
            return (bytes, $"MiniHCC_HoiVienZalo_{DateTime.UtcNow:yyyyMMdd}.xlsx");
        }

        // Master Data fallback
        var dealers = await db.MstDealers.AsNoTracking().OrderBy(d => d.DealerCode).ToListAsync(ct);
        var masterBytes = VinaExcelWriter.GenerateSingleSheet(
            "Master_DaiLy",
            [new("Mã ĐL"), new("Tên Đại lý"), new("Khu vực"), new("Tỉnh/TP"), new("Hotline"), new("Số khoang", VinaExcelFormat.Integer), new("Quản lý"), new("Email")],
            dealers.Select(d => (IReadOnlyList<object?>)[d.DealerCode, d.DealerName, d.Region, d.ProvinceName, d.Hotline, d.ServiceBayCount, d.ManagerName, d.Email]).ToList(),
            "DANH MỤC MASTER HỆ THỐNG ĐẠI LÝ MINIHCC");
        return (masterBytes, $"MiniHCC_Master_{DateTime.UtcNow:yyyyMMdd}.xlsx");
    }

    public async Task<(byte[] Bytes, string FileName)> ExportPdfAsync(string scope = "overview", CancellationToken ct = default)
    {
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
            return (bytes, $"MiniHCC_ChamSoc72h_{DateTime.UtcNow:yyyyMMdd}.pdf");
        }

        if (key is "vin-survey" or "vinsurvey")
        {
            var rows = (await db.HccDlsVinSurveys.AsNoTracking().ToListAsync(ct)).OrderByDescending(x => x.DeliveryDate).Take(35).ToList();
            var bytes = VinaPdfWriter.Generate(new VinaPdfDocumentRequest
            {
                Title = "BÁO CÁO KHẢO SÁT GIAO XE MỚI THEO VIN & CSAT ĐẠI LÝ",
                Subtitle = "Tổng hợp đánh giá TVBH, Chất lượng xe & NPS qua Zalo ZNS / Outbound",
                SystemName = "MiniHCC · Hyundai Customer Care",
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
            return (bytes, $"MiniHCC_KhaoSatVIN_{DateTime.UtcNow:yyyyMMdd}.pdf");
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
                $"{d.Care72hRate}%",
                d.VinSurveysCompleted.ToString(),
                d.AvgCsat.ToString("0.00"),
                d.AvgNps.ToString("0.0"),
                d.OpenComplaints.ToString()
            ]).ToList(),
            SignOff = new VinaPdfSignOff("Người lập báo cáo", "Trần Thị Minh Anh", "Giám đốc Điều hành CSKH", "Nguyễn Hoàng Nam")
        });

        return (overviewBytes, $"MiniHCC_BaoCaoDieuHanh_{DateTime.UtcNow.AddHours(7):yyyyMMdd}.pdf");
    }
}
