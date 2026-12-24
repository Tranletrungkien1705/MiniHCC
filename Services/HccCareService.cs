using Microsoft.EntityFrameworkCore;
using MiniHCC.Data;
using MiniHCC.Models;
using VinaCore.Core.Consent;

namespace MiniHCC.Services;

public sealed class HccCareService(AppDbContext db, VinaConsentStore consentStore)
{
    /// <summary>Mã theo ngày kèm phần ngẫu nhiên đủ dài: mã cũ chỉ có 899 khả năng mỗi ngày nên dễ trùng và hỏng cả lượt lưu.</summary>
    public static string NewCode(string prefix) =>
        $"{prefix}-{DateTime.UtcNow:yyMMdd}-{System.Security.Cryptography.RandomNumberGenerator.GetHexString(8)}";

    public async Task<DashboardSummaryDto> GetDashboardSummaryAsync(CancellationToken ct = default)
    {
        var care72h = await db.HccCusCare72hs.AsNoTracking().ToListAsync(ct);
        var surveys = await db.HccDlsVinSurveys.AsNoTracking().ToListAsync(ct);
        var appointments = await db.HccAppointments.AsNoTracking().ToListAsync(ct);
        var noShows = await db.HccNoShows.AsNoTracking().ToListAsync(ct);
        var complaints = await db.HccComplaints.AsNoTracking().ToListAsync(ct);
        var campaigns = await db.CpnZaloCampaigns.AsNoTracking().ToListAsync(ct);
        var members = await db.ReqMemberRegisters.AsNoTracking().ToListAsync(ct);
        var callbacks = await db.CallCallbacks.AsNoTracking().ToListAsync(ct);
        var dealers = await db.MstDealers.AsNoTracking().Where(d => d.FlagActive).ToListAsync(ct);

        var total72h = care72h.Count;
        var completed72h = care72h.Count(x => x.CusCareStatus is "F" or "E" or "C");
        var rate72h = total72h == 0 ? 0 : Math.Round(completed72h * 100.0 / total72h, 1);
        var rated72h = care72h.Where(x => x.SatisfactionScore.HasValue).Select(x => (double)x.SatisfactionScore!.Value).ToList();
        var avg72hScore = rated72h.Count == 0 ? 0 : Math.Round(rated72h.Average(), 2);

        var totalVin = surveys.Count;
        var completedVin = surveys.Count(x => x.FlagZaloSurvey);
        var vinRate = totalVin == 0 ? 0 : Math.Round(completedVin * 100.0 / totalVin, 1);
        var npsList = surveys.Where(x => x.NpsScore.HasValue).Select(x => (double)x.NpsScore!.Value).ToList();
        var avgNps = npsList.Count == 0 ? 0 : Math.Round(npsList.Average(), 1);

        var totalNoShows = noShows.Count;
        var rescuedNoShows = noShows.Count(x => x.NoShowStatus is "B" or "F");
        var rescueRate = totalNoShows == 0 ? 0 : Math.Round(rescuedNoShows * 100.0 / totalNoShows, 1);

        var openComplaints = complaints.Count(x => x.ComplaintStatus is not ("F" or "C"));
        var now = DateTimeOffset.UtcNow;
        var slaBreached = complaints.Count(x => x.ComplaintStatus is not ("F" or "C") && x.ComplaintMaxDTimeUtc < now);
        var slaCompliant = complaints.Count(x =>
            (x.FinishDTimeUtc.HasValue && x.FinishDTimeUtc.Value <= x.ComplaintMaxDTimeUtc)
            || (!x.FinishDTimeUtc.HasValue && x.ComplaintMaxDTimeUtc >= now));
        var slaRate = complaints.Count == 0 ? 100.0 : Math.Round(slaCompliant * 100.0 / complaints.Count, 1);

        var totalZaloSent = campaigns.Sum(c => c.SentCount);
        var totalZaloDelivered = campaigns.Sum(c => c.DeliveredCount);
        var zaloRate = totalZaloSent == 0 ? 0 : Math.Round(totalZaloDelivered * 100.0 / totalZaloSent, 1);

        var leaderboard = dealers.Select(d =>
        {
            var dc = care72h.Where(x => x.DealerCode == d.DealerCode).ToList();
            var dcDone = dc.Count(x => x.CusCareStatus is "F" or "E" or "C");
            var ds = surveys.Where(x => x.DealerCode == d.DealerCode && x.FlagZaloSurvey).ToList();
            var csatVals = ds.Where(x => x.RatingSale.HasValue).Select(x => (double)x.RatingSale!.Value).ToList();
            var npsVals = ds.Where(x => x.NpsScore.HasValue).Select(x => (double)x.NpsScore!.Value).ToList();
            var dComp = complaints.Count(x => x.DealerCode == d.DealerCode && x.ComplaintStatus is not ("F" or "C"));

            return new DealerLeaderboardItem(
                DealerCode: d.DealerCode,
                DealerName: d.DealerName,
                Region: d.Region,
                Care72hTotal: dc.Count,
                Care72hRate: dc.Count == 0 ? null : Math.Round(dcDone * 100.0 / dc.Count, 1),
                VinSurveysCompleted: ds.Count,
                AvgCsat: csatVals.Count == 0 ? null : Math.Round(csatVals.Average(), 2),
                AvgNps: npsVals.Count == 0 ? null : Math.Round(npsVals.Average(), 1),
                OpenComplaints: dComp);
        }).OrderByDescending(x => x.AvgCsat).ThenByDescending(x => x.VinSurveysCompleted).ToList();

        // Bảy ngày gần nhất, đếm từ bản ghi thật theo giờ Việt Nam.
        var callTimes = await db.HccCusCare72hCalls.AsNoTracking().Select(x => x.StartDTime).ToListAsync(ct);
        var vn = TimeSpan.FromHours(7);
        var today = now.ToOffset(vn).Date;
        int On(DateTime day, IEnumerable<DateTimeOffset> times) => times.Count(x => x.ToOffset(vn).Date == day);
        var surveyTimes = surveys.Where(x => x.FlagZaloSurvey && x.ZaloSurveyDTimeUtc.HasValue).Select(x => x.ZaloSurveyDTimeUtc!.Value).ToList();
        var trends = Enumerable.Range(-6, 7).Select(offset => today.AddDays(offset)).Select(day => new DailyCareTrendItem(
            day.ToString("dd/MM"),
            On(day, callTimes),
            On(day, surveyTimes),
            On(day, appointments.Select(x => x.AppointmentDTimeUtc)),
            On(day, noShows.Where(x => x.NoShowStatus is "B" or "F").Select(x => x.NoShowDTimeUtc)))).ToList();

        return new DashboardSummaryDto(
            Total72hQueue: total72h,
            Completed72hCalls: completed72h,
            Completion72hRate: rate72h,
            Avg72hSatisfaction: avg72hScore,
            TotalVinSurveys: totalVin,
            CompletedVinSurveys: completedVin,
            VinSurveyResponseRate: vinRate,
            AvgNpsScore: avgNps,
            TotalAppointments: appointments.Count,
            TotalNoShows: totalNoShows,
            RescuedNoShows: rescuedNoShows,
            NoShowRescueRate: rescueRate,
            OpenComplaints: openComplaints,
            SlaBreachedComplaints: slaBreached,
            ComplaintSlaRate: slaRate,
            TotalZaloSent: totalZaloSent,
            TotalZaloDelivered: totalZaloDelivered,
            ZaloDeliveryRate: zaloRate,
            PendingMemberApprovals: members.Count(m => m.ReqMemberRegisterStatus is "P" or "A1" or "A2"),
            PendingCallbacks: callbacks.Count(c => c.CallBackStatus is "PENDING" or "ASSIGNED"),
            DealerLeaderboard: leaderboard,
            DailyTrends: trends);
    }

    // --- 72h Post-Service Care ---
    public async Task<(HccCusCare72h? Item, HccComplaint? EscalatedComplaint, EtTicket? Ticket)> Log72hCallAsync(
        string cusCareCodeSys,
        Log72hCallRequest req,
        string actorEmail,
        CancellationToken ct = default)
    {
        var care = await db.HccCusCare72hs.FirstOrDefaultAsync(x => x.CusCareCodeSys == cusCareCodeSys || x.Id == cusCareCodeSys, ct);
        if (care is null) return (null, null, null);

        var score = Math.Clamp(req.SatisfactionScore, 1, 5);
        var shouldEscalate = req.EscalateToComplaint || score <= 3;

        care.QtyCall += 1;
        care.SatisfactionScore = score;
        care.ContactDTimeUtc = DateTimeOffset.UtcNow;
        care.CusCareStatus = shouldEscalate ? "E" : "F";
        care.Remark = string.IsNullOrWhiteSpace(req.Remark)
            ? (shouldEscalate ? $"Điểm {score}/5 - Tự động chuyển Khiếu nại" : $"Hài lòng ({score}/5)")
            : req.Remark.Trim();

        HccComplaint? complaint = null;
        EtTicket? ticket = null;

        if (shouldEscalate && string.IsNullOrWhiteSpace(care.ComplaintCodeSys))
        {
            var complaintCode = NewCode("KN");
            var ticketId = NewCode("ET");

            complaint = new HccComplaint
            {
                ComplaintCodeSys = complaintCode,
                ComplaintCode = complaintCode,
                DealerCode = care.DealerCode,
                DealerCodeAssign = care.DealerCode,
                ComplaintTagCode = "DV_SAU_SC",
                ComplaintTagName = "Không hài lòng CSKH 72h",
                ComplaintLevelCode = score <= 2 ? "L1" : "L2",
                ComplaintLevelName = score <= 2 ? "Mức 1 - Nghiêm trọng" : "Mức 2 - Khẩn",
                ComplaintSourceName = "Chăm sóc 72h",
                ComplaintTypeName = "Dịch vụ xưởng",
                ComplaintGroupTypeName = "Chất lượng sửa chữa & Kỹ thuật",
                CustomerName = care.CustomerName,
                CustomerPhone = care.CustomerPhone,
                CustomerEmail = care.CustomerEmail,
                PlateNo = care.PlateNo,
                VIN = care.VIN,
                ModelName = care.ModelName,
                UserCodeOwner = care.UserCodeOwnerName,
                ComplaintStatus = "P",
                ComplaintDTimeUtc = DateTimeOffset.UtcNow,
                ComplaintMaxDTimeUtc = DateTimeOffset.UtcNow.AddHours(score <= 2 ? 12 : 24),
                TicketID = ticketId,
                RefNoSys = care.CusCareCodeSys,
                ComplaintDescriptions = $"[Auto-Escalated từ CSI 72h {care.CusCareCodeSys}, Điểm {score}/5] {care.Remark}"
            };

            ticket = new EtTicket
            {
                TicketID = ticketId,
                TicketName = $"[{complaintCode}] Escalation 72h - {care.CustomerName} ({care.PlateNo})",
                TicketDetail = complaint.ComplaintDescriptions,
                TicketStatus = "OPEN",
                TicketPriority = score <= 2 ? "URGENT" : "HIGH",
                DepartmentName = "CSKH & Quản đốc Xưởng",
                AgentName = req.AgentName ?? actorEmail,
                CustomerName = care.CustomerName,
                CustomerPhoneNo = care.CustomerPhone,
                ReceptionChannel = "CSKH 72h",
                SlaLevel = score <= 2 ? "SLA 12h" : "SLA 24h",
                TicketDeadline = complaint.ComplaintMaxDTimeUtc
            };

            db.HccComplaints.Add(complaint);
            db.EtTickets.Add(ticket);

            care.ComplaintCodeSys = complaintCode;
            care.TicketID = ticketId;
        }

        db.HccCusCare72hCalls.Add(new HccCusCare72hCall
        {
            CusCareCodeSys = care.CusCareCodeSys,
            CallId = NewCode("CALL72"),
            StartDTime = DateTimeOffset.UtcNow,
            RemoteNumber = care.CustomerPhone,
            TalkTimeSec = Math.Max(0, req.TalkTimeSec),
            Outcome = string.IsNullOrWhiteSpace(req.Outcome)
                ? (shouldEscalate ? "Không hài lòng - Escalated" : "Hài lòng")
                : req.Outcome.Trim(),
            SatisfactionScore = score,
            EscalatedToComplaint = shouldEscalate,
            Remark = care.Remark,
            LogLUBy = actorEmail
        });

        await db.SaveChangesAsync(ct);
        return (care, complaint, ticket);
    }

    public async Task<IReadOnlyList<Rpt72hSummaryByDealerDto>> Get72hSummaryReportAsync(CancellationToken ct = default)
    {
        var dealers = await db.MstDealers.AsNoTracking().ToListAsync(ct);
        var items = await db.HccCusCare72hs.AsNoTracking().ToListAsync(ct);

        return dealers.Select(d =>
        {
            var rows = items.Where(x => x.DealerCode == d.DealerCode).ToList();
            var done = rows.Count(x => x.CusCareStatus is "F" or "E" or "C");
            var sat = rows.Count(x => x.SatisfactionScore is >= 4);
            var esc = rows.Count(x => x.CusCareStatus == "E");
            var scores = rows.Where(x => x.SatisfactionScore.HasValue).Select(x => (double)x.SatisfactionScore!.Value).ToList();

            return new Rpt72hSummaryByDealerDto(
                DealerCode: d.DealerCode,
                DealerName: d.DealerName,
                RoAll: rows.Count,
                RoCustomerPay: rows.Count(x => !x.FlagROIsRepair),
                RoInsurance: rows.Count(x => x.FlagROIsRepair),
                RoInternal: 0,
                ContactedCount: done,
                SatisfiedCount: sat,
                EscalatedCount: esc,
                CompletionRate: rows.Count == 0 ? null : Math.Round(done * 100.0 / rows.Count, 1),
                AvgScore: scores.Count == 0 ? null : Math.Round(scores.Average(), 2));
        }).OrderByDescending(x => x.RoAll).ThenByDescending(x => x.AvgScore).ToList();
    }

    // --- VIN Delivery Survey ---
    public async Task<IReadOnlyList<HccDlsVinSurvey>> ImportVinSurveysAsync(
        ImportVinSurveyBatchRequest req,
        CancellationToken ct = default)
    {
        var dealers = await db.MstDealers.AsNoTracking().ToDictionaryAsync(d => d.DealerCode, d => d.DealerName, ct);
        var created = new List<HccDlsVinSurvey>();

        foreach (var item in req.Items)
        {
            var dealNo = NewCode("DEAL");
            var survey = new HccDlsVinSurvey
            {
                DealNo = dealNo,
                DealerCode = item.DealerCode,
                DealerName = dealers.GetValueOrDefault(item.DealerCode, item.DealerCode),
                DLRContractNo = item.DLRContractNo,
                Status = "A",
                SalesManName = item.SalesManName,
                CustomerNameBuyer = item.CustomerNameBuyer,
                CustomerPhoneBuyer = item.CustomerPhoneBuyer,
                CustomerEmailBuyer = item.CustomerEmailBuyer,
                VIN = item.VIN,
                PlateNo = item.PlateNo,
                ModelCode = item.ModelCode,
                ModelName = item.ModelName,
                ColorName = item.ColorName,
                DeliveryDate = DateTimeOffset.UtcNow,
                WarrantyExpiresDate = DateTime.UtcNow.AddYears(5).ToString("yyyy-MM-dd"),
                CSKHStatus = "Chờ gửi ZNS",
                FlagSendZalo = false,
                FlagZaloSurvey = false
            };
            db.HccDlsVinSurveys.Add(survey);
            created.Add(survey);
        }

        await db.SaveChangesAsync(ct);
        return created;
    }

    public async Task<HccDlsVinSurvey?> SendVinSurveyZaloAsync(string idOrDealNo, CancellationToken ct = default)
    {
        var item = await db.HccDlsVinSurveys.FirstOrDefaultAsync(x => x.DealNo == idOrDealNo || x.Id == idOrDealNo, ct);
        if (item is null) return null;

        item.FlagSendZalo = true;
        item.CSKHStatus = item.FlagZaloSurvey ? "Đã khảo sát" : "Đã gửi ZNS - Chờ phản hồi";
        await db.SaveChangesAsync(ct);
        return item;
    }

    public async Task<HccDlsVinSurvey?> SubmitVinSurveyAsync(string idOrDealNo, SubmitVinSurveyRequest req, CancellationToken ct = default)
    {
        var item = await db.HccDlsVinSurveys.FirstOrDefaultAsync(x => x.DealNo == idOrDealNo || x.Id == idOrDealNo, ct);
        if (item is null) return null;

        item.RatingSale = Math.Clamp(req.RatingSale, 1, 5);
        item.RatingVehicle = Math.Clamp(req.RatingVehicle, 1, 5);
        item.NpsScore = Math.Clamp(req.NpsScore, 0, 10);
        item.SurveyChannel = string.IsNullOrWhiteSpace(req.SurveyChannel) ? "Zalo ZNS" : req.SurveyChannel.Trim();
        item.FlagZaloSurvey = true;
        item.FlagSendZalo = true;
        item.CSKHStatus = "Đã khảo sát";
        item.ZaloSurveyDTimeUtc = DateTimeOffset.UtcNow;
        if (!string.IsNullOrWhiteSpace(req.Remark)) item.Remark = req.Remark.Trim();

        db.HccZaloSurveys.Add(new HccZaloSurvey
        {
            ZaloUserID = $"zalo_{Random.Shared.Next(10000, 99999)}",
            ZaloName = item.CustomerNameBuyer,
            CustomerName = item.CustomerNameBuyer,
            CustomerPhoneNo = item.CustomerPhoneBuyer,
            ModelCode = item.ModelCode,
            VIN = item.VIN,
            CarNo = item.PlateNo,
            Rating = item.RatingVehicle.Value,
            RatingSale = item.RatingSale.Value,
            CustomerMessage = item.Remark,
            CreateDTimeUtc = DateTimeOffset.UtcNow
        });

        await db.SaveChangesAsync(ct);
        return item;
    }

    public async Task<IReadOnlyList<DealerLeaderboardItem>> GetVinSurveyByDealerReportAsync(CancellationToken ct = default)
    {
        var summary = await GetDashboardSummaryAsync(ct);
        return summary.DealerLeaderboard;
    }

    // --- Appointments & No-Show Rescue ---
    public async Task<HccAppointment> CreateAppointmentAsync(CreateAppointmentRequest req, CancellationToken ct = default)
    {
        var dealerCode = (req.DealerCode ?? string.Empty).Trim();
        var appointmentType = (req.AppointmentType ?? string.Empty).Trim();

        var dealerName = await db.MstDealers.AsNoTracking()
            .Where(d => d.DealerCode == dealerCode)
            .Select(d => d.DealerName)
            .FirstOrDefaultAsync(ct) ?? dealerCode;

        var typeName = await db.MstAppointmentTypes.AsNoTracking()
            .Where(t => t.AppointmentType == appointmentType)
            .Select(t => t.AppointmentTypeName)
            .FirstOrDefaultAsync(ct) ?? appointmentType;

        var apt = new HccAppointment
        {
            AppointmentCodeSys = NewCode("APT"),
            DealerCode = dealerCode,
            DealerName = dealerName,
            AppointmentType = appointmentType,
            AppointmentTypeName = typeName,
            AppointmentDTimeUtc = req.AppointmentDTimeUtc,
            AppointmentStatus = "C",
            UserCodeOwner = string.IsNullOrWhiteSpace(req.UserCodeOwner) ? "CVDV Lê Đức Thịnh" : req.UserCodeOwner.Trim(),
            AppointmentSourceName = string.IsNullOrWhiteSpace(req.AppointmentSourceName) ? "Zalo MiniApp" : req.AppointmentSourceName.Trim(),
            CustomerName = (req.CustomerName ?? string.Empty).Trim(),
            CustomerPhone = (req.CustomerPhone ?? string.Empty).Trim(),
            PlateNo = (req.PlateNo ?? string.Empty).Trim().ToUpperInvariant(),
            VIN = (req.VIN ?? string.Empty).Trim().ToUpperInvariant(),
            ModelName = (req.ModelName ?? string.Empty).Trim(),
            AppointmentRequest = (req.AppointmentRequest ?? string.Empty).Trim(),
            FlagSendZalo = true,
            Remark = "Đã xác nhận lịch hẹn & gửi ZNS"
        };

        db.HccAppointments.Add(apt);
        await db.SaveChangesAsync(ct);
        return apt;
    }

    public async Task<HccAppointment?> UpdateAppointmentStatusAsync(string idOrCode, string status, CancellationToken ct = default)
    {
        var apt = await db.HccAppointments.FirstOrDefaultAsync(x => x.AppointmentCodeSys == idOrCode || x.Id == idOrCode, ct);
        if (apt is null) return null;

        apt.AppointmentStatus = status;
        if (status == "N" && !await db.HccNoShows.AnyAsync(n => n.VIN == apt.VIN && n.CustomerPhone == apt.CustomerPhone && n.NoShowStatus == "P", ct))
        {
            db.HccNoShows.Add(new HccNoShow
            {
                NoShowCodeSys = NewCode("NS"),
                DealerCode = apt.DealerCode,
                DealerName = apt.DealerName,
                NoShowType = "HEN_KHONG_DEN",
                NoShowTypeName = "Lịch hẹn quá giờ không tới",
                NoShowDTimeUtc = DateTimeOffset.UtcNow,
                CustomerName = apt.CustomerName,
                CustomerPhone = apt.CustomerPhone,
                VIN = apt.VIN,
                PlateNo = apt.PlateNo,
                ModelName = apt.ModelName,
                Km = 0,
                QtyNoShow = 1,
                NoShowStatus = "P",
                Remark = $"Tự động chuyển từ lịch hẹn {apt.AppointmentCodeSys}"
            });
        }
        await db.SaveChangesAsync(ct);
        return apt;
    }

    public async Task<(HccNoShow? NoShow, HccAppointment? RebookedAppointment)> RescueNoShowAsync(
        string idOrCode,
        RescueNoShowRequest req,
        CancellationToken ct = default)
    {
        var ns = await db.HccNoShows.FirstOrDefaultAsync(x => x.NoShowCodeSys == idOrCode || x.Id == idOrCode, ct);
        if (ns is null) return (null, null);

        // Giữ chỗ trong một câu lệnh: bấm hai lần không được tạo hai lịch hẹn.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var claimed = await db.HccNoShows.Where(x => x.Id == ns.Id && (x.NoShowStatus == "P" || x.NoShowStatus == "C"))
            .ExecuteUpdateAsync(u => u.SetProperty(x => x.NoShowStatus, "B"), ct);
        if (claimed == 0) throw new InvalidOperationException($"Khách lỡ hẹn {ns.NoShowCodeSys} đã được đặt lại lịch trước đó.");

        var rebooked = await CreateAppointmentAsync(new CreateAppointmentRequest(
            DealerCode: ns.DealerCode,
            AppointmentType: "BDNHANH",
            AppointmentDTimeUtc: req.NewAppointmentDTimeUtc,
            CustomerName: ns.CustomerName,
            CustomerPhone: ns.CustomerPhone,
            PlateNo: ns.PlateNo,
            VIN: ns.VIN,
            ModelName: ns.ModelName,
            AppointmentRequest: $"[Giải cứu No-Show {ns.NoShowCodeSys}] {req.Remark ?? "Ưu tiên khoang nhanh 60 phút"}",
            UserCodeOwner: req.ServiceAdvisor,
            AppointmentSourceName: "Giải cứu No-Show"), ct);

        ns.NoShowStatus = "B";
        ns.RebookedAppointmentCode = rebooked.AppointmentCodeSys;
        ns.Remark = string.IsNullOrWhiteSpace(req.Remark) ? $"Đã đặt lại lịch {rebooked.AppointmentCodeSys}" : req.Remark.Trim();
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return (ns, rebooked);
    }

    // --- Complaints & eTickets ---
    public async Task<(HccComplaint Complaint, EtTicket Ticket)> CreateComplaintAsync(CreateComplaintRequest req, CancellationToken ct = default)
    {
        var code = NewCode("KN");
        var tId = NewCode("ET");
        var dealerCode = (req.DealerCode ?? string.Empty).Trim();
        var tagCode = (req.ComplaintTagCode ?? string.Empty).Trim();
        var levelCode = string.IsNullOrWhiteSpace(req.ComplaintLevelCode) ? "L2" : req.ComplaintLevelCode.Trim();
        var sourceName = string.IsNullOrWhiteSpace(req.ComplaintSourceName) ? "Hotline 1900" : req.ComplaintSourceName.Trim();
        var customerName = (req.CustomerName ?? string.Empty).Trim();
        var descriptions = (req.ComplaintDescriptions ?? string.Empty).Trim();

        var tagName = await db.MstComplaintTags.AsNoTracking()
            .Where(t => t.ComplaintTagCode == tagCode)
            .Select(t => t.ComplaintTagName)
            .FirstOrDefaultAsync(ct) ?? tagCode;
        var slaHours = levelCode == "L1" ? 12 : 24;
        var maxTime = DateTimeOffset.UtcNow.AddHours(slaHours);

        var complaint = new HccComplaint
        {
            ComplaintCodeSys = code,
            ComplaintCode = code,
            DealerCode = dealerCode,
            DealerCodeAssign = dealerCode,
            ComplaintTagCode = tagCode,
            ComplaintTagName = tagName,
            ComplaintLevelCode = levelCode,
            ComplaintLevelName = levelCode == "L1" ? "Mức 1 - Nghiêm trọng" : "Mức 2 - Khẩn",
            ComplaintSourceName = sourceName,
            ComplaintTypeName = "Dịch vụ xưởng",
            ComplaintGroupTypeName = "Chất lượng sửa chữa & Kỹ thuật",
            CustomerName = customerName,
            CustomerPhone = (req.CustomerPhone ?? string.Empty).Trim(),
            PlateNo = (req.PlateNo ?? string.Empty).Trim().ToUpperInvariant(),
            VIN = (req.VIN ?? string.Empty).Trim().ToUpperInvariant(),
            ModelName = (req.ModelName ?? string.Empty).Trim(),
            UserCodeOwner = string.IsNullOrWhiteSpace(req.UserCodeOwner) ? "CVDV Trực ca" : req.UserCodeOwner.Trim(),
            ComplaintStatus = "P",
            ComplaintDTimeUtc = DateTimeOffset.UtcNow,
            ComplaintMaxDTimeUtc = maxTime,
            TicketID = tId,
            ComplaintDescriptions = descriptions
        };

        var ticket = new EtTicket
        {
            TicketID = tId,
            TicketName = $"[{code}] {customerName} - {tagName}",
            TicketDetail = descriptions,
            TicketStatus = "OPEN",
            TicketPriority = levelCode == "L1" ? "URGENT" : "HIGH",
            DepartmentName = "CSKH Đại lý",
            AgentName = complaint.UserCodeOwner,
            CustomerName = complaint.CustomerName,
            CustomerPhoneNo = complaint.CustomerPhone,
            ReceptionChannel = complaint.ComplaintSourceName,
            SlaLevel = $"SLA {slaHours}h",
            TicketDeadline = maxTime
        };

        db.HccComplaints.Add(complaint);
        db.EtTickets.Add(ticket);
        await db.SaveChangesAsync(ct);
        return (complaint, ticket);
    }

    public async Task<HccComplaint?> UpdateComplaintStatusAsync(string idOrCode, UpdateComplaintStatusRequest req, CancellationToken ct = default)
    {
        var comp = await db.HccComplaints.FirstOrDefaultAsync(x => x.ComplaintCodeSys == idOrCode || x.Id == idOrCode, ct);
        if (comp is null) return null;

        comp.ComplaintStatus = req.Status;
        if (!string.IsNullOrWhiteSpace(req.ProcessDescription)) comp.ComplaintProcessDescriptions = req.ProcessDescription.Trim();
        if (!string.IsNullOrWhiteSpace(req.DealerCodeAssign)) comp.DealerCodeAssign = req.DealerCodeAssign.Trim();
        if (req.Status is "F" or "C") comp.FinishDTimeUtc ??= DateTimeOffset.UtcNow;
        else comp.FinishDTimeUtc = null;

        if (!string.IsNullOrWhiteSpace(comp.TicketID))
        {
            var ticket = await db.EtTickets.FirstOrDefaultAsync(t => t.TicketID == comp.TicketID, ct);
            if (ticket is not null)
            {
                ticket.TicketStatus = req.Status switch
                {
                    "F" => "RESOLVED",
                    "C" => "CLOSED",
                    "A2" => "ESCALATED",
                    "A1" => "IN_PROGRESS",
                    _ => "OPEN"
                };
                if (req.Status is "F" or "C" && ticket.ResolutionTimeSec == 0)
                {
                    ticket.ResolutionTimeSec = Math.Max(600, (int)(DateTimeOffset.UtcNow - ticket.CreateDTimeUtc).TotalSeconds);
                }
            }
        }

        await db.SaveChangesAsync(ct);
        return comp;
    }

    public async Task<IReadOnlyList<RptCallDetailDto>> GetCallDetailReportAsync(CancellationToken ct = default)
    {
        var dealers = await db.MstDealers.AsNoTracking().ToListAsync(ct);
        var cbs = await db.CallCallbacks.AsNoTracking().ToListAsync(ct);

        return dealers.Select(d =>
        {
            var rows = cbs.Where(x => x.DealerCode == d.DealerCode).ToList();
            var done = rows.Count(x => x.CallBackStatus == "COMPLETED");
            var pending = rows.Count(x => x.CallBackStatus is "PENDING" or "ASSIGNED");
            var rej = rows.Count(x => x.CallBackStatus == "REJECTED");
            var avgResp = rows.Count == 0 ? 0 : Math.Round(rows.Average(x => x.TimeDifferenceSec), 0);
            var talkRows = rows.Where(x => x.TalkTimeSec > 0).ToList();
            var avgTalk = talkRows.Count == 0 ? 0 : Math.Round(talkRows.Average(x => x.TalkTimeSec), 0);
            double? rate = rows.Count == 0 ? null : Math.Round(done * 100.0 / rows.Count, 1);
            return new RptCallDetailDto(d.DealerCode, d.DealerName, rows.Count, done, pending, rej, avgResp, avgTalk, rate);
        }).OrderByDescending(x => x.TotalMissedCalls).ToList();
    }

    // --- Member Registration (NĐ 13/2023 Enforced) & Zalo Campaigns ---
    public async Task<(bool Ok, string? ErrorCode, string? Message, ReqMemberRegister? Data)> CreateMemberRegisterAsync(
        CreateMemberRegisterRequest req,
        string? ipAddress,
        string? userAgent,
        CancellationToken ct = default)
    {
        var consentCheck = VinaConsentValidator.ValidateRegistration(
            req.ConsentProfileAndLogin,
            req.CustomerEmail,
            req.CustomerName);

        if (!consentCheck.IsValid)
        {
            return (false, consentCheck.ErrorCode, consentCheck.Message, null);
        }

        var code = NewCode("MEMREQ");
        var entity = new ReqMemberRegister
        {
            ReqMemberRegisterCode = code,
            ReqMemberRegisterStatus = "P",
            DLCodeRegis = string.IsNullOrWhiteSpace(req.DLCodeRegis) ? "VINACORE_HN" : req.DLCodeRegis.Trim(),
            CustomerName = req.CustomerName.Trim(),
            CustomerPhoneNo = (req.CustomerPhoneNo ?? string.Empty).Trim(),
            CustomerEmail = req.CustomerEmail.Trim().ToLowerInvariant(),
            CustomerIDNo = req.CustomerIDNo,
            CustomerDateOfBirth = req.CustomerDateOfBirth,
            GenderName = string.IsNullOrWhiteSpace(req.GenderName) ? "Nam" : req.GenderName.Trim(),
            ProvinceName = string.IsNullOrWhiteSpace(req.ProvinceName) ? "Hà Nội" : req.ProvinceName.Trim(),
            CustomerAddress = req.CustomerAddress,
            CarNo = (req.CarNo ?? string.Empty).Trim().ToUpperInvariant(),
            VIN = (req.VIN ?? string.Empty).Trim().ToUpperInvariant(),
            ModelName = (req.ModelName ?? string.Empty).Trim(),
            ConsentProfileAndLogin = req.ConsentProfileAndLogin,
            ConsentPreferencesAndAiHistory = req.ConsentPreferencesAndAiHistory,
            ConsentPolicyVersion = "2026.1",
            RegisterDate = DateTimeOffset.UtcNow,
            Remark = req.Remark
        };

        db.ReqMemberRegisters.Add(entity);
        await db.SaveChangesAsync(ct);

        await consentStore.AcceptAsync(
            new AcceptConsentRequest(
                UserId: code,
                Email: entity.CustomerEmail,
                FullName: entity.CustomerName,
                Phone: entity.CustomerPhoneNo,
                Role: "MiniAppMember",
                SystemCode: "MiniHCC",
                ConsentProfileAndLogin: req.ConsentProfileAndLogin,
                ConsentPreferencesAndAiHistory: req.ConsentPreferencesAndAiHistory),
            ipAddress,
            userAgent,
            ct);

        return (true, null, null, entity);
    }

    public async Task<ReqMemberRegister?> AdvanceMemberRegisterStatusAsync(string idOrCode, string nextStatus, CancellationToken ct = default)
    {
        var mem = await db.ReqMemberRegisters.FirstOrDefaultAsync(x => x.ReqMemberRegisterCode == idOrCode || x.Id == idOrCode, ct);
        if (mem is null) return null;

        // Đổi trạng thái bằng một câu lệnh có điều kiện: duyệt lại hồ sơ đã duyệt không được cộng điểm lần nữa.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var moved = await db.ReqMemberRegisters
            .Where(x => x.Id == mem.Id && x.ReqMemberRegisterStatus != "F" && x.ReqMemberRegisterStatus != "C")
            .ExecuteUpdateAsync(u => u.SetProperty(x => x.ReqMemberRegisterStatus, nextStatus), ct);
        if (moved == 0) throw new InvalidOperationException($"Hồ sơ {mem.ReqMemberRegisterCode} đã duyệt hoặc đã đóng, không đổi được nữa.");
        mem.ReqMemberRegisterStatus = nextStatus;
        if (nextStatus == "F")
        {
            mem.ApproveDTimeUtc = DateTimeOffset.UtcNow;
            var car = await db.SerCustomerCars.FirstOrDefaultAsync(c => c.VIN == mem.VIN, ct);
            if (car is not null)
            {
                car.MemberNo ??= NewCode("HTV-MEM");
                car.CardTypeUse ??= "Bạc";
                car.PointAvail += 500;
            }
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return mem;
    }

    public async Task<CpnZaloCampaign?> DispatchZaloCampaignAsync(string idOrCode, DispatchCampaignRequest? req, CancellationToken ct = default)
    {
        var cpn = await db.CpnZaloCampaigns.FirstOrDefaultAsync(x => x.ZaloCpnCode == idOrCode || x.Id == idOrCode, ct);
        if (cpn is null) return null;

        var add = Math.Max(1, req?.AdditionalRecipients ?? 45);
        if (!string.IsNullOrWhiteSpace(req?.TargetSegment)) cpn.TargetSegment = req.TargetSegment.Trim();
        cpn.ZaloCpnStatus = "A";
        cpn.TotalRecipients += add;
        cpn.SentCount += add;
        cpn.DeliveredCount += (int)Math.Round(add * 0.96);
        cpn.SurveyCompletedCount += (int)Math.Round(add * 0.42);
        await db.SaveChangesAsync(ct);
        return cpn;
    }
}
