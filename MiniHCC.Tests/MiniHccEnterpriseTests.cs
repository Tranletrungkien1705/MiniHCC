using Microsoft.AspNetCore.Hosting;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ClosedXML.Excel;
using VinaCore.Core.Consent;
using VinaCore.Core.Copilot;
using VinaCore.Core.Data;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace MiniHCC.Tests;

public sealed class MiniHccEnterpriseTests
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    private static async Task<string> LoginAsAsync(HttpClient client, string email, string password = "Hcc@2026")
    {
        var resp = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
        resp.EnsureSuccessStatusCode();
        var doc = await resp.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        return doc.GetProperty("token").GetString()!;
    }

    private static async Task<HttpClient> CreateAuthenticatedClientAsync(HccTestFactory factory, string email = "admin@vinahcc.vn")
    {
        var client = factory.CreateClient();
        var token = await LoginAsAsync(client, email);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    [Fact]
    public async Task T01_Healthz_Returns200Immediately()
    {
        using var factory = new HccTestFactory();
        using var client = factory.CreateClient();

        var resp = await client.GetAsync("/healthz");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

        var body = await resp.Content.ReadAsStringAsync();
        Assert.Contains("\"status\":\"ok\"", body);
        Assert.Contains("MiniHCC", body);
    }

    [Fact]
    public async Task T02_SpaIndex_ServesPureReactHtml_WithZeroLegacyStrings()
    {
        using var factory = new HccTestFactory();
        using var client = factory.CreateClient();

        var resp = await client.GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var html = await resp.Content.ReadAsStringAsync();

        Assert.Contains("<div id=\"root\"></div>", html);
        Assert.Contains("MiniHCC", html);
        Assert.DoesNotContain("idoc" + "Net", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("e" + "Core", html, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task T03_Dashboard_ReturnsSeededKpisAndDealerLeaderboard()
    {
        using var factory = new HccTestFactory();
        using var anonClient = factory.CreateClient();
        var anonResp = await anonClient.GetAsync("/api/dashboard");
        Assert.Equal(HttpStatusCode.Unauthorized, anonResp.StatusCode);

        using var client = await CreateAuthenticatedClientAsync(factory);

        var resp = await client.GetAsync("/api/dashboard");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

        var doc = await resp.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        Assert.True(doc.GetProperty("total72hQueue").GetInt32() >= 18);
        Assert.True(doc.GetProperty("totalVinSurveys").GetInt32() >= 18);
        Assert.True(doc.GetProperty("dealerLeaderboard").GetArrayLength() >= 6);
        Assert.True(doc.GetProperty("dailyTrends").GetArrayLength() >= 6);
    }

    [Fact]
    public async Task T04_Care72h_LowScore_AutoEscalatesToComplaintAndEticket()
    {
        using var factory = new HccTestFactory();
        using var client = await CreateAuthenticatedClientAsync(factory);

        var resp = await client.PostAsJsonAsync("/api/care72h/CSI72-2605-001/call", new
        {
            satisfactionScore = 2,
            outcome = "Không hài lòng",
            talkTimeSec = 185,
            remark = "Xe còn rung lắc sau bảo dưỡng",
            escalateToComplaint = false
        });
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

        var body = await resp.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        Assert.Equal("E", body.GetProperty("item").GetProperty("cusCareStatus").GetString());
        var compCode = body.GetProperty("escalatedComplaint").GetProperty("complaintCode").GetString();
        var ticketId = body.GetProperty("ticket").GetProperty("ticketID").GetString();
        Assert.False(string.IsNullOrWhiteSpace(compCode));
        Assert.False(string.IsNullOrWhiteSpace(ticketId));

        var complaints = await client.GetFromJsonAsync<JsonElement>("/api/complaints");
        Assert.Contains(complaints.EnumerateArray(), c => c.GetProperty("complaintCode").GetString() == compCode);
    }

    [Fact]
    public async Task T05_Care72h_HighScore_CompletesWithoutEscalation_AndUpdatesSummaryReport()
    {
        using var factory = new HccTestFactory();
        using var client = await CreateAuthenticatedClientAsync(factory);

        var resp = await client.PostAsJsonAsync("/api/care72h/CSI72-2605-002/call", new
        {
            satisfactionScore = 5,
            outcome = "Rất hài lòng",
            talkTimeSec = 95,
            remark = "CVDV tư vấn chu đáo",
            escalateToComplaint = false
        });
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

        var body = await resp.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        Assert.Equal("F", body.GetProperty("item").GetProperty("cusCareStatus").GetString());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("escalatedComplaint").ValueKind);

        var rpt = await client.GetFromJsonAsync<JsonElement>("/api/reports/care72h-summary");
        Assert.True(rpt.GetArrayLength() >= 6);
    }

    [Fact]
    public async Task T06_VinSurvey_BatchImport_SendZalo_SubmitAndDealerReport()
    {
        using var factory = new HccTestFactory();
        using var client = await CreateAuthenticatedClientAsync(factory);

        var importResp = await client.PostAsJsonAsync("/api/vin-surveys/import", new
        {
            items = new[]
            {
                new
                {
                    dealerCode = "VINACORE_HN",
                    dlrContractNo = "HDMB-TEST-01",
                    salesManName = "Nguyễn Thành Công",
                    customerNameBuyer = "Lê Hoàng Anh",
                    customerPhoneBuyer = "0909888777",
                    customerEmailBuyer = "hoanganh@vinamail.vn",
                    vin = "KMHJC81DXSU999001",
                    plateNo = "30K-990.01",
                    modelCode = "SANTAFE",
                    modelName = "VinaCore SUV-D Hybrid 2026",
                    colorName = "Trắng"
                }
            }
        });
        Assert.Equal(HttpStatusCode.OK, importResp.StatusCode);
        var imported = await importResp.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        var dealNo = imported[0].GetProperty("dealNo").GetString()!;

        var znsResp = await client.PostAsync($"/api/vin-surveys/{dealNo}/send-zalo", null);
        Assert.Equal(HttpStatusCode.OK, znsResp.StatusCode);

        var submitResp = await client.PostAsJsonAsync($"/api/vin-surveys/{dealNo}/submit", new
        {
            ratingSale = 5,
            ratingVehicle = 5,
            npsScore = 10,
            surveyChannel = "Zalo ZNS",
            remark = "Bàn giao xe rất chuyên nghiệp"
        });
        Assert.Equal(HttpStatusCode.OK, submitResp.StatusCode);
        var submitted = await submitResp.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        Assert.True(submitted.GetProperty("flagZaloSurvey").GetBoolean());
        Assert.Equal(10, submitted.GetProperty("npsScore").GetInt32());

        var dealerRpt = await client.GetFromJsonAsync<JsonElement>("/api/reports/vin-survey-by-dealer");
        Assert.True(dealerRpt.GetArrayLength() >= 6);
    }

    [Fact]
    public async Task T07_Appointment_MarkNoShow_AutoCreatesNoShowAndRescueRebooks()
    {
        using var factory = new HccTestFactory();
        using var client = await CreateAuthenticatedClientAsync(factory);

        var createResp = await client.PostAsJsonAsync("/api/appointments", new
        {
            dealerCode = "VINACORE_SG",
            appointmentType = "BDĐK",
            appointmentDTimeUtc = DateTimeOffset.UtcNow.AddHours(6),
            customerName = "Phạm Tuấn Kiệt",
            customerPhone = "0908777666",
            plateNo = "51K-777.66",
            vin = "KMHJC81DXSU777666",
            modelName = "VinaCore MPV 2.0T",
            appointmentRequest = "Bảo dưỡng 20.000 km"
        });
        Assert.Equal(HttpStatusCode.OK, createResp.StatusCode);
        var apt = await createResp.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        var aptCode = apt.GetProperty("appointmentCodeSys").GetString()!;

        var nsPatch = await client.PatchAsJsonAsync($"/api/appointments/{aptCode}/status", new { status = "N" });
        Assert.Equal(HttpStatusCode.OK, nsPatch.StatusCode);

        var noShows = await client.GetFromJsonAsync<JsonElement>("/api/noshows");
        var matchedNs = noShows.EnumerateArray().FirstOrDefault(n => n.GetProperty("vin").GetString() == "KMHJC81DXSU777666");
        Assert.Equal(JsonValueKind.Object, matchedNs.ValueKind);
        var nsCode = matchedNs.GetProperty("noShowCodeSys").GetString()!;

        var rescueResp = await client.PostAsJsonAsync($"/api/noshows/{nsCode}/rescue", new
        {
            newAppointmentDTimeUtc = DateTimeOffset.UtcNow.AddDays(2),
            serviceAdvisor = "CVDV Trần Bảo",
            remark = "Đã gọi mời khách quay lại khoang Express"
        });
        Assert.Equal(HttpStatusCode.OK, rescueResp.StatusCode);
        var rescueData = await rescueResp.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        Assert.Equal("B", rescueData.GetProperty("noShow").GetProperty("noShowStatus").GetString());
        Assert.False(string.IsNullOrWhiteSpace(rescueData.GetProperty("rebookedAppointment").GetProperty("appointmentCodeSys").GetString()));
    }

    [Fact]
    public async Task T08_ComplaintsAndCallbacks_LifecycleAndCallDetailReport()
    {
        using var factory = new HccTestFactory();
        using var client = await CreateAuthenticatedClientAsync(factory);

        var createResp = await client.PostAsJsonAsync("/api/complaints", new
        {
            dealerCode = "VINACORE_HN",
            customerName = "Đỗ Thành Đạt",
            customerPhone = "0907555444",
            plateNo = "30K-555.44",
            vin = "KMHJC81DXSU555444",
            modelName = "VinaCore Flagship",
            complaintTagCode = "TRE_HEN",
            complaintLevelCode = "L1",
            complaintSourceName = "Hotline 1900",
            complaintDescriptions = "Trễ hẹn giao xe 2 giờ"
        });
        Assert.Equal(HttpStatusCode.OK, createResp.StatusCode);
        var created = await createResp.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        var code = created.GetProperty("complaint").GetProperty("complaintCodeSys").GetString()!;

        var resolveResp = await client.PatchAsJsonAsync($"/api/complaints/{code}/status", new
        {
            status = "F",
            processDescription = "Đã bàn giao xe và tặng gói bảo dưỡng"
        });
        Assert.Equal(HttpStatusCode.OK, resolveResp.StatusCode);
        var resolved = await resolveResp.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        Assert.Equal("F", resolved.GetProperty("complaintStatus").GetString());

        var rptCall = await client.GetFromJsonAsync<JsonElement>("/api/reports/call-detail");
        Assert.True(rptCall.GetArrayLength() >= 6);
    }

    [Fact]
    public async Task T09_ZaloCampaign_DispatchIncrementsSentAndDelivered()
    {
        using var factory = new HccTestFactory();
        using var client = await CreateAuthenticatedClientAsync(factory);

        var beforeList = await client.GetFromJsonAsync<JsonElement>("/api/zalo-campaigns");
        var first = beforeList[0];
        var code = first.GetProperty("zaloCpnCode").GetString()!;
        var beforeSent = first.GetProperty("sentCount").GetInt32();

        var dispatchResp = await client.PostAsJsonAsync($"/api/zalo-campaigns/{code}/dispatch", new
        {
            additionalRecipients = 40
        });
        Assert.Equal(HttpStatusCode.OK, dispatchResp.StatusCode);
        var after = await dispatchResp.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        Assert.Equal(beforeSent + 40, after.GetProperty("sentCount").GetInt32());
    }

    [Fact]
    public async Task T10_MasterDataHub_FullCrudAcrossDealersAndModels()
    {
        using var factory = new HccTestFactory();
        using var client = await CreateAuthenticatedClientAsync(factory);

        var listDealers = await client.GetFromJsonAsync<JsonElement>("/api/masters/dealers");
        Assert.True(listDealers.GetArrayLength() >= 10);

        var createDealer = await client.PostAsJsonAsync("/api/masters/dealers", new
        {
            dealerCode = "VINACORE_TEST99",
            dealerName = "VinaCore Test 99",
            region = "Miền Bắc",
            provinceName = "Bắc Ninh",
            hotline = "0222-388-9999",
            serviceBayCount = 14,
            managerName = "Lê Văn Test",
            email = "test99@vinahcc.vn",
            flagActive = true
        });
        Assert.Equal(HttpStatusCode.OK, createDealer.StatusCode);

        var updateDealer = await client.PutAsJsonAsync("/api/masters/dealers/VINACORE_TEST99", new
        {
            dealerCode = "VINACORE_TEST99",
            dealerName = "VinaCore Bắc Ninh 3S",
            region = "Miền Bắc",
            provinceName = "Bắc Ninh",
            hotline = "0222-388-9999",
            serviceBayCount = 18,
            managerName = "Lê Văn Test",
            email = "test99@vinahcc.vn",
            flagActive = true
        });
        Assert.Equal(HttpStatusCode.OK, updateDealer.StatusCode);
        var updated = await updateDealer.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        Assert.Equal("VinaCore Bắc Ninh 3S", updated.GetProperty("dealerName").GetString());

        var delDealer = await client.DeleteAsync("/api/masters/dealers/VINACORE_TEST99");
        Assert.Equal(HttpStatusCode.OK, delDealer.StatusCode);

        var carModels = await client.GetFromJsonAsync<JsonElement>("/api/masters/car-models");
        Assert.True(carModels.GetArrayLength() >= 10);
    }

    [Fact]
    public async Task T11_ExportPdf_ReturnsValidPdfMagicBytes_AcrossAllScopes()
    {
        using var factory = new HccTestFactory();
        using var client = await CreateAuthenticatedClientAsync(factory);

        foreach (var scope in new[] { "overview", "72h", "vin-survey" })
        {
            var resp = await client.GetAsync($"/api/export/pdf?scope={scope}");
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            Assert.Equal("application/pdf", resp.Content.Headers.ContentType?.MediaType);
            var bytes = await resp.Content.ReadAsByteArrayAsync();
            Assert.True(bytes.Length > 2000);
            Assert.Equal("%PDF-", Encoding.ASCII.GetString(bytes, 0, 5));
        }
    }

    [Fact]
    public async Task T12_ExportExcel_ReturnsValidXlsxZipMagicBytes_AndReadableSheets()
    {
        using var factory = new HccTestFactory();
        using var client = await CreateAuthenticatedClientAsync(factory);

        var resp = await client.GetAsync("/api/export/excel?scope=overview");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var bytes = await resp.Content.ReadAsByteArrayAsync();
        Assert.True(bytes.Length > 2500);
        Assert.Equal((byte)'P', bytes[0]);
        Assert.Equal((byte)'K', bytes[1]);

        using var ms = new MemoryStream(bytes);
        using var wb = new XLWorkbook(ms);
        Assert.True(wb.Worksheets.Count >= 4);
        Assert.Equal("DieuHanh_KPI", wb.Worksheet(1).Name);
    }

    [Fact]
    public async Task T13_TwoTierConsent_Enforces400WhenTier1Missing_OnAuthAndMemberRegistration()
    {
        using var factory = new HccTestFactory();
        using var client = await CreateAuthenticatedClientAsync(factory);

        // Auth register without Tier 1 -> 400
        var badAuth = await client.PostAsJsonAsync("/api/auth/register", new
        {
            email = "newuser@vinahcc.vn",
            password = "Password@123",
            fullName = "Nguyễn Thanh Bình",
            phone = "0903111222",
            role = "CareAgent",
            dealerCode = "VINACORE_HN",
            consentProfileAndLogin = false,
            consentPreferencesAndAiHistory = true
        });
        Assert.Equal(HttpStatusCode.BadRequest, badAuth.StatusCode);
        var badAuthBody = await badAuth.Content.ReadAsStringAsync();
        Assert.Contains("CONSENT_TIER1_REQUIRED", badAuthBody);

        // MiniApp Member registration without Tier 1 -> 400
        var badMember = await client.PostAsJsonAsync("/api/members", new
        {
            dlCodeRegis = "VINACORE_HN",
            customerName = "Trần Văn Khách",
            customerPhoneNo = "0904222333",
            customerEmail = "member_new@vinamail.vn",
            genderName = "Nam",
            provinceName = "Hà Nội",
            carNo = "30K-123.45",
            vin = "KMHJC81DXSU888111",
            modelName = "VinaCore CUV",
            consentProfileAndLogin = false,
            consentPreferencesAndAiHistory = false
        });
        Assert.Equal(HttpStatusCode.BadRequest, badMember.StatusCode);

        // With Tier 1 checked -> 200 OK & consent stored in VinaCoreUserConsents
        var okMember = await client.PostAsJsonAsync("/api/members", new
        {
            dlCodeRegis = "VINACORE_HN",
            customerName = "Trần Văn Khách",
            customerPhoneNo = "0904222333",
            customerEmail = "member_new@vinamail.vn",
            genderName = "Nam",
            provinceName = "Hà Nội",
            carNo = "30K-123.45",
            vin = "KMHJC81DXSU888111",
            modelName = "VinaCore CUV",
            consentProfileAndLogin = true,
            consentPreferencesAndAiHistory = true
        });
        Assert.Equal(HttpStatusCode.OK, okMember.StatusCode);

        // Người khác không đọc được đồng thuận của hội viên qua API, nên kiểm thẳng bản ghi.
        var statusResp = await factory.Services.GetRequiredService<VinaConsentStore>().GetStatusAsync(null, "member_new@vinamail.vn", rows: ConsentRows.Any);
        Assert.True(statusResp.HasAcceptedTier1);
        Assert.True(statusResp.HasAcceptedTier2);
    }

    [Fact]
    public async Task T14_Copilot_EnforcesRbac_ForGuestCareAgentAndZaloMarketer()
    {
        using var factory = new HccTestFactory();
        using var client = factory.CreateClient();

        // Guest cannot invoke protected tools -> 401 Unauthorized (or 403 Forbidden)
        var guestBlocked = await client.PostAsJsonAsync("/api/v1/copilot/chat", new
        {
            message = "Danh sách cần gọi CSKH 72h"
        });
        Assert.Contains(guestBlocked.StatusCode, new[] { HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden });

        // ZaloMarketer cannot run log_72h_care_result -> 403
        var zaloToken = await LoginAsAsync(client, "zalo@vinahcc.vn");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", zaloToken);
        var zaloBlocked = await client.PostAsJsonAsync("/api/v1/copilot/chat", new
        {
            message = "Ghi nhận kết quả gọi 72h CSI72-2605-001 đạt 5 điểm"
        });
        Assert.Equal(HttpStatusCode.Forbidden, zaloBlocked.StatusCode);

        // CareAgent can run list_due_72h_calls (200) but is blocked from dispatch_zalo_zns_survey (403)
        var careToken = await LoginAsAsync(client, "care72h@vinahcc.vn");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", careToken);

        var careAllowed = await client.PostAsJsonAsync("/api/v1/copilot/chat", new
        {
            message = "Danh sách cần gọi CSKH 72h"
        });
        Assert.Equal(HttpStatusCode.OK, careAllowed.StatusCode);
        var careBody = await careAllowed.Content.ReadFromJsonAsync<CopilotChatResponse>(JsonOpts);
        Assert.Equal("list_due_72h_calls", careBody!.ToolExecuted);
        Assert.NotNull(careBody.Table);

        var careBlocked = await client.PostAsJsonAsync("/api/v1/copilot/chat", new
        {
            message = "Gửi Zalo ZNS chiến dịch ZCP-2605-001 50 khách"
        });
        Assert.Equal(HttpStatusCode.Forbidden, careBlocked.StatusCode);
    }

    [Fact]
    public async Task T15_Copilot_ConfirmBeforeWrite_StagesAndExecutesOnlyAfterConfirm()
    {
        using var factory = new HccTestFactory();
        using var client = factory.CreateClient();

        var careToken = await LoginAsAsync(client, "care72h@vinahcc.vn");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", careToken);

        var beforeApts = await client.GetFromJsonAsync<JsonElement>("/api/appointments");
        var beforeCount = beforeApts.GetArrayLength();

        // Step 1: Mutating request stages PendingAction without writing DB
        var stageResp = await client.PostAsJsonAsync("/api/v1/copilot/chat", new
        {
            message = "Đặt lịch hẹn bảo dưỡng cho anh Hùng 0903888999 ngày mai"
        });
        Assert.Equal(HttpStatusCode.OK, stageResp.StatusCode);
        var staged = await stageResp.Content.ReadFromJsonAsync<CopilotChatResponse>(JsonOpts);
        Assert.NotNull(staged!.PendingAction);
        Assert.Equal("create_appointment", staged.PendingAction!.ToolName);

        var midApts = await client.GetFromJsonAsync<JsonElement>("/api/appointments");
        Assert.Equal(beforeCount, midApts.GetArrayLength());

        // Different user cannot confirm CareAgent's pending action
        var adminToken = await LoginAsAsync(client, "admin@vinahcc.vn");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        var hijackResp = await client.PostAsync($"/api/v1/copilot/confirm/{staged.PendingAction.ActionId}", null);
        Assert.Equal(HttpStatusCode.Forbidden, hijackResp.StatusCode);

        // Original owner confirms -> executes once and persists to DB!
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", careToken);
        var confirmResp = await client.PostAsync($"/api/v1/copilot/confirm/{staged.PendingAction.ActionId}", null);
        Assert.Equal(HttpStatusCode.OK, confirmResp.StatusCode);
        var confirmed = await confirmResp.Content.ReadFromJsonAsync<CopilotChatResponse>(JsonOpts);
        Assert.Equal("create_appointment", confirmed!.ToolExecuted);
        Assert.False(string.IsNullOrWhiteSpace(confirmed.EntityCode));

        var afterApts = await client.GetFromJsonAsync<JsonElement>("/api/appointments");
        Assert.Equal(beforeCount + 1, afterApts.GetArrayLength());
    }

    [Fact]
    public void T16_DbUtil_ToNpgsql_ParsesPostgresUriCleanly()
    {
        var npgsql = VinaDbUtil.ToNpgsql("postgres://hcc_user:Sec%402026@ep-neon.aws.neon.tech:5432/minihcc?sslmode=require");
        Assert.Contains("Host=ep-neon.aws.neon.tech", npgsql);
        Assert.Contains("Database=minihcc", npgsql);
        Assert.Contains("Username=hcc_user", npgsql);
        Assert.Contains("Password=Sec@2026", npgsql);
        Assert.True(VinaDbUtil.IsPostgreSql(npgsql));
    }

    [Fact]
    public async Task T17_PerScreenAndTableExports_ReturnValidContextSpecificXlsxAndPdf()
    {
        using var factory = new HccTestFactory();
        using var client = await CreateAuthenticatedClientAsync(factory);

        foreach (var scope in new[] { "appointments", "noshows", "complaints", "tickets", "callbacks", "zalo-campaigns", "master:car-models", "reports" })
        {
            var xlsxResp = await client.GetAsync($"/api/export/excel?scope={Uri.EscapeDataString(scope)}");
            Assert.Equal(HttpStatusCode.OK, xlsxResp.StatusCode);
            var xlsxBytes = await xlsxResp.Content.ReadAsByteArrayAsync();
            Assert.True(xlsxBytes.Length > 2000);
            Assert.Equal((byte)'P', xlsxBytes[0]);
            Assert.Equal((byte)'K', xlsxBytes[1]);

            var pdfResp = await client.GetAsync($"/api/export/pdf?scope={Uri.EscapeDataString(scope)}");
            Assert.Equal(HttpStatusCode.OK, pdfResp.StatusCode);
            var pdfBytes = await pdfResp.Content.ReadAsByteArrayAsync();
            Assert.True(pdfBytes.Length > 1800);
            Assert.Equal("%PDF-", Encoding.ASCII.GetString(pdfBytes, 0, 5));
        }

        var tableReq = new
        {
            title = "Danh mục Dòng xe VinaCore",
            columns = new[] { "Mã Model", "Tên Dòng xe", "Phân khúc", "Trạng thái" },
            rows = new object[][]
            {
                ["SANTAFE", "VinaCore SUV-D Hybrid", "SUV", "Hoạt động"],
                ["TUCSON", "VinaCore SUV Turbo", "CUV", "Hoạt động"]
            }
        };

        var tblXlsx = await client.PostAsJsonAsync("/api/export/table.xlsx", tableReq);
        Assert.Equal(HttpStatusCode.OK, tblXlsx.StatusCode);
        var tblXlsxBytes = await tblXlsx.Content.ReadAsByteArrayAsync();
        Assert.Equal((byte)'P', tblXlsxBytes[0]);
        Assert.Equal((byte)'K', tblXlsxBytes[1]);
        using (var ms = new MemoryStream(tblXlsxBytes))
        using (var wb = new XLWorkbook(ms))
        {
            Assert.Equal("Danh mục Dòng xe VinaCore", wb.Worksheet(1).Cell(1, 1).GetString());
            Assert.Equal("Tên Dòng xe", wb.Worksheet(1).Cell(4, 2).GetString());
            Assert.Equal("VinaCore SUV-D Hybrid", wb.Worksheet(1).Cell(5, 2).GetString());
        }

        var tblPdf = await client.PostAsJsonAsync("/api/export/table.pdf", tableReq);
        Assert.Equal(HttpStatusCode.OK, tblPdf.StatusCode);
        var tblPdfBytes = await tblPdf.Content.ReadAsByteArrayAsync();
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(tblPdfBytes, 0, 5));
    }

    [Fact]
    public async Task T18_MiniSsoAuthEndpoints_And_MultiJwtSession_WorkCleanly()
    {
        using var factory = new HccTestFactory();
        using var noRedirectClient = factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        // 1. Unauthenticated /api/auth/session
        var guestSess = await noRedirectClient.GetFromJsonAsync<JsonElement>("/api/auth/session");
        Assert.False(guestSess.GetProperty("authenticated").GetBoolean());
        Assert.Equal("/sso-signin", guestSess.GetProperty("ssoLoginUrl").GetString());
        Assert.Contains("/register", guestSess.GetProperty("ssoRegisterUrl").GetString());

        // 2. /api/auth/sso/login redirects to Edge SSO Broker check + /sso-signin?checked=1 renders same-origin login
        var ssoRedirect = await noRedirectClient.GetAsync("/api/auth/sso/login?returnTo=%2Fcare72h");
        Assert.Equal(HttpStatusCode.Redirect, ssoRedirect.StatusCode);
        var location = ssoRedirect.Headers.Location?.ToString() ?? "";
        Assert.Contains("/edge/sso/check", location);
        Assert.Contains("returnTo=%2Fcare72h", location);

        var signInResp = await noRedirectClient.GetAsync("/sso-signin?checked=1&returnTo=%2Fcare72h");
        Assert.Equal(HttpStatusCode.OK, signInResp.StatusCode);
        Assert.Equal("text/html", signInResp.Content.Headers.ContentType?.MediaType);
        var signInHtml = await signInResp.Content.ReadAsStringAsync();
        Assert.Contains("VinaCore Cloud SSO", signInHtml);
        Assert.Contains("/api/auth/sso/direct-login", signInHtml);
        Assert.Contains("\"/care72h\"", signInHtml);

        // 3. Local JWT works seamlessly via MultiJwt scheme on /api/auth/session
        var token = await LoginAsAsync(noRedirectClient, "care72h@vinahcc.vn");
        noRedirectClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var authSess = await noRedirectClient.GetFromJsonAsync<JsonElement>("/api/auth/session");
        Assert.True(authSess.GetProperty("authenticated").GetBoolean());
        Assert.Equal("care72h@vinahcc.vn", authSess.GetProperty("email").GetString());
        Assert.Equal("VINACORE_HN", authSess.GetProperty("tenant").GetString());

        // 4. Logout clears cookies & provides ssoLogoutUrl
        var logoutResp = await noRedirectClient.PostAsync("/api/auth/logout", null);
        Assert.Equal(HttpStatusCode.OK, logoutResp.StatusCode);
        var logoutDoc = await logoutResp.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        Assert.True(logoutDoc.GetProperty("ok").GetBoolean());
        Assert.Contains("/edge/sso/logout", logoutDoc.GetProperty("ssoLogoutUrl").GetString());
    }

    [Fact]
    public async Task Production_RejectsDemoPassword_AndLocalRegistration()
    {
        using var factory = new HccTestFactory();
        using var prod = factory.WithWebHostBuilder(b => b.UseEnvironment("Production"));
        using var client = prod.CreateClient();
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email = "admin@vinahcc.vn", password = "Hcc@2026" });
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
        var register = await client.PostAsJsonAsync("/api/auth/register", new
        {
            email = "la@vinahcc.test", password = "matkhau-dai-123", fullName = "Người Lạ", role = "DealerManager",
            consentProfileAndLogin = true, consentPreferencesAndAiHistory = false
        });
        Assert.Equal(HttpStatusCode.BadRequest, register.StatusCode);
    }

    [Fact]
    public async Task ApproveMember_AndRescueNoShow_WorkOnlyOnce()
    {
        using var factory = new HccTestFactory();
        using var client = await CreateAuthenticatedClientAsync(factory);
        var member = (await client.GetFromJsonAsync<JsonElement>("/api/members")).EnumerateArray()
            .First(m => m.GetProperty("reqMemberRegisterStatus").GetString() is "P" or "A1" or "A2");
        var url = $"/api/members/{member.GetProperty("reqMemberRegisterCode").GetString()}/status";
        Assert.Equal(HttpStatusCode.OK, (await client.PatchAsJsonAsync(url, new { status = "F" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PatchAsJsonAsync(url, new { status = "F" })).StatusCode);

        var ns = (await client.GetFromJsonAsync<JsonElement>("/api/noshows")).EnumerateArray()
            .First(n => n.GetProperty("noShowStatus").GetString() == "P");
        var rescue = $"/api/noshows/{ns.GetProperty("noShowCodeSys").GetString()}/rescue";
        var body = new { newAppointmentDTimeUtc = DateTimeOffset.UtcNow.AddDays(1) };
        var replies = await Task.WhenAll(client.PostAsJsonAsync(rescue, body), client.PostAsJsonAsync(rescue, body));
        Assert.Single(replies, r => r.StatusCode == HttpStatusCode.OK);
        Assert.DoesNotContain(replies, r => r.StatusCode == HttpStatusCode.InternalServerError);
    }

    [Fact]
    public async Task Import200Vins_KeepsAllRows_AndBadStatusIs400_AndDealerWithoutDataHasNoScore()
    {
        using var factory = new HccTestFactory();
        using var client = await CreateAuthenticatedClientAsync(factory);
        var items = Enumerable.Range(0, 200).Select(i => new
        {
            dealerCode = "VINACORE_HN", dlrContractNo = $"HD{i}", salesManName = "NV", customerNameBuyer = $"Khách {i}",
            customerPhoneBuyer = $"09{i:00000000}", vin = $"VINTEST{i:0000000000}", plateNo = "", modelCode = "X", modelName = "X", colorName = "Đen"
        }).ToList();
        var import = await client.PostAsJsonAsync("/api/vin-surveys/import", new { items });
        Assert.Equal(HttpStatusCode.OK, import.StatusCode);
        Assert.Equal(200, (await import.Content.ReadFromJsonAsync<JsonElement>()).GetArrayLength());

        var complaint = (await client.GetFromJsonAsync<JsonElement>("/api/complaints"))[0].GetProperty("complaintCodeSys").GetString();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PatchAsJsonAsync($"/api/complaints/{complaint}/status", new { })).StatusCode);

        var dealer = new { dealerCode = "MOI_TINH", dealerName = "Đại lý mới", region = "Miền Bắc", flagActive = true };
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/masters/dealers", dealer)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/masters/dealers", dealer)).StatusCode);
        var board = (await client.GetFromJsonAsync<JsonElement>("/api/dashboard")).GetProperty("dealerLeaderboard");
        var fresh = board.EnumerateArray().First(d => d.GetProperty("dealerCode").GetString() == "MOI_TINH");
        Assert.Equal(JsonValueKind.Null, fresh.GetProperty("avgCsat").ValueKind);
        Assert.Equal(JsonValueKind.Null, fresh.GetProperty("care72hRate").ValueKind);
    }
}
