using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ClosedXML.Excel;
using Xunit;

namespace MiniHCC.Tests;

public sealed class DomainWorkflowE2ETests
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    private static async Task<HttpClient> CreateRoleClientAsync(HccTestFactory factory, string email, string password = "Hcc@2026")
    {
        var client = factory.CreateClient();
        var resp = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
        resp.EnsureSuccessStatusCode();
        var doc = await resp.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        var token = doc.GetProperty("token").GetString()!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    [Fact]
    public async Task E2E_DossierIntake_Triage_ApprovalCompletion_SlaAndExports_WithRbacBoundaries()
    {
        using var factory = new HccTestFactory();

        // 0. RBAC Boundary: Unauthenticated requests must be rejected with 401
        using var anonClient = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonClient.GetAsync("/api/complaints")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonClient.GetAsync("/api/masters/dealers")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonClient.PostAsJsonAsync("/api/masters/dealers", new { dealerCode = "UNAUTH" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonClient.GetAsync("/api/export/excel?scope=complaints")).StatusCode);

        // RBAC Boundary: CareAgent cannot delete masters or mutate sys-configs (403 Forbidden)
        using var careClient = await CreateRoleClientAsync(factory, "care72h@vinahcc.vn");
        var forbiddenDelete = await careClient.DeleteAsync("/api/masters/dealers/VINACORE_HN");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenDelete.StatusCode);

        var forbiddenSysCfg = await careClient.PostAsJsonAsync("/api/masters/sys-configs", new
        {
            configKey = "UNAUTH_KEY",
            configGroup = "SEC",
            configValue = "1",
            description = "Attempt by CareAgent",
            flagActive = true
        });
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenSysCfg.StatusCode);

        // 1. Dossier Intake: CareAgent intakes a public/customer service complaint dossier + linked eTicket
        var dashBefore = await careClient.GetFromJsonAsync<JsonElement>("/api/dashboard", JsonOpts);
        var openBefore = dashBefore.GetProperty("openComplaints").GetInt32();

        var intakeResp = await careClient.PostAsJsonAsync("/api/complaints", new
        {
            dealerCode = "VINACORE_HN",
            customerName = "Trần Quốc Bảo",
            customerPhone = "0912345678",
            plateNo = "30K-888.99",
            vin = "KMHJC81DXSU888999",
            modelName = "VinaCore SUV-D Hybrid",
            complaintTagCode = "DV_SAU_SC",
            complaintLevelCode = "L1",
            complaintSourceName = "Cổng Dịch vụ Công / Hotline",
            complaintDescriptions = "Yêu cầu kiểm tra lại hệ thống phanh ABS sau bảo dưỡng định kỳ"
        });
        Assert.Equal(HttpStatusCode.OK, intakeResp.StatusCode);
        var intakeDoc = await intakeResp.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        var complaint = intakeDoc.GetProperty("complaint");
        var ticket = intakeDoc.GetProperty("ticket");
        var complaintCode = complaint.GetProperty("complaintCodeSys").GetString()!;
        var ticketId = ticket.GetProperty("ticketID").GetString()!;

        Assert.Equal("P", complaint.GetProperty("complaintStatus").GetString());
        Assert.Equal("OPEN", ticket.GetProperty("ticketStatus").GetString());
        Assert.Equal("SLA 12h", ticket.GetProperty("slaLevel").GetString());

        // 2. Triage: Assign dealer & transition dossier to A1 (IN_PROGRESS)
        var triageResp = await careClient.PatchAsJsonAsync($"/api/complaints/{complaintCode}/status", new
        {
            status = "A1",
            dealerCodeAssign = "VINACORE_SG",
            processDescription = "Đã tiếp nhận hồ sơ, phân tuyến kỹ thuật trưởng kiểm tra phanh ABS"
        });
        Assert.Equal(HttpStatusCode.OK, triageResp.StatusCode);
        var triaged = await triageResp.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        Assert.Equal("A1", triaged.GetProperty("complaintStatus").GetString());
        Assert.Equal("VINACORE_SG", triaged.GetProperty("dealerCodeAssign").GetString());

        var ticketsAfterTriage = await careClient.GetFromJsonAsync<JsonElement>("/api/tickets", JsonOpts);
        var linkedTicket = ticketsAfterTriage.EnumerateArray().First(t => t.GetProperty("ticketID").GetString() == ticketId);
        Assert.Equal("IN_PROGRESS", linkedTicket.GetProperty("ticketStatus").GetString());

        // 3. Approval & Completion: Escalate A2 then complete F (RESOLVED within SLA)
        using var adminClient = await CreateRoleClientAsync(factory, "admin@vinahcc.vn");
        var escalateResp = await adminClient.PatchAsJsonAsync($"/api/complaints/{complaintCode}/status", new
        {
            status = "A2",
            processDescription = "Phê duyệt phương án thay cảm biến tốc độ bánh xe miễn phí"
        });
        Assert.Equal(HttpStatusCode.OK, escalateResp.StatusCode);

        var completeResp = await adminClient.PatchAsJsonAsync($"/api/complaints/{complaintCode}/status", new
        {
            status = "F",
            processDescription = "Đã hoàn tất thay thế, chạy thử đạt chuẩn an toàn và bàn giao xe"
        });
        Assert.Equal(HttpStatusCode.OK, completeResp.StatusCode);
        var completed = await completeResp.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        Assert.Equal("F", completed.GetProperty("complaintStatus").GetString());
        Assert.NotEqual(JsonValueKind.Null, completed.GetProperty("finishDTimeUtc").ValueKind);

        var ticketsAfterComplete = await adminClient.GetFromJsonAsync<JsonElement>("/api/tickets", JsonOpts);
        var resolvedTicket = ticketsAfterComplete.EnumerateArray().First(t => t.GetProperty("ticketID").GetString() == ticketId);
        Assert.Equal("RESOLVED", resolvedTicket.GetProperty("ticketStatus").GetString());
        Assert.True(resolvedTicket.GetProperty("resolutionTimeSec").GetInt32() >= 600);

        // 4. SLA Verification & Binary Exports (.xlsx / .pdf)
        var dashAfter = await adminClient.GetFromJsonAsync<JsonElement>("/api/dashboard", JsonOpts);
        Assert.Equal(openBefore, dashAfter.GetProperty("openComplaints").GetInt32());
        Assert.True(dashAfter.GetProperty("complaintSlaRate").GetDouble() > 0);

        var xlsxResp = await adminClient.GetAsync("/api/export/excel?scope=complaints");
        Assert.Equal(HttpStatusCode.OK, xlsxResp.StatusCode);
        var xlsxBytes = await xlsxResp.Content.ReadAsByteArrayAsync();
        Assert.True(xlsxBytes.Length > 2000);
        Assert.Equal((byte)'P', xlsxBytes[0]);
        Assert.Equal((byte)'K', xlsxBytes[1]);
        using (var ms = new MemoryStream(xlsxBytes))
        using (var wb = new XLWorkbook(ms))
        {
            var foundCode = wb.Worksheets.Any(ws => ws.CellsUsed().Any(c => c.GetString().Contains(complaintCode, StringComparison.OrdinalIgnoreCase)));
            Assert.True(foundCode, $"Expected exported workbook to contain dossier code {complaintCode}");
        }

        var pdfResp = await adminClient.GetAsync("/api/export/pdf?scope=complaints");
        Assert.Equal(HttpStatusCode.OK, pdfResp.StatusCode);
        var pdfBytes = await pdfResp.Content.ReadAsByteArrayAsync();
        Assert.True(pdfBytes.Length > 1500);
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(pdfBytes, 0, 5));

        // Admin RBAC positive check: Admin can create and delete master dealer
        var createMaster = await adminClient.PostAsJsonAsync("/api/masters/dealers", new
        {
            dealerCode = "VINACORE_E2E_01",
            dealerName = "VinaCore E2E Hub",
            region = "Miền Nam",
            provinceName = "TP.HCM",
            hotline = "028-3999-8888",
            serviceBayCount = 12,
            managerName = "Nguyễn E2E",
            email = "e2e@vinahcc.vn",
            flagActive = true
        });
        Assert.Equal(HttpStatusCode.OK, createMaster.StatusCode);
        var deleteMaster = await adminClient.DeleteAsync("/api/masters/dealers/VINACORE_E2E_01");
        Assert.Equal(HttpStatusCode.OK, deleteMaster.StatusCode);
    }
}
