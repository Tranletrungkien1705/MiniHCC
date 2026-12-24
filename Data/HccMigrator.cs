using Microsoft.EntityFrameworkCore;
using VinaCore.Core.Data;

namespace MiniHCC.Data;

/// <summary>
/// Idempotent ADO.NET DbCommand DDL migrator supporting PostgreSQL (schema minihcc) and SQLite.
/// </summary>
public static class HccMigrator
{
    public static async Task EnsureDatabaseAsync(AppDbContext db, CancellationToken ct = default)
    {
        var isPg = db.Database.IsNpgsql();
        var conn = db.Database.GetDbConnection();
        if (conn.State != System.Data.ConnectionState.Open)
        {
            await conn.OpenAsync(ct);
        }
        if (!isPg)
        {
            // Default rollback journal: concurrent reads and writes fail with "database is locked" (HTTP 500).
            await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;", ct);
        }

        string T(string table) => isPg ? $"\"minihcc\".\"{table}\"" : $"\"{table}\"";
        var txt = "TEXT";
        var num = "INTEGER";
        var bl = isPg ? "BOOLEAN" : "INTEGER";
        var dt = isPg ? "TIMESTAMPTZ" : "TEXT";
        var dec = isPg ? "NUMERIC(18,2)" : "TEXT";

        var statements = new List<string>();
        if (isPg)
        {
            statements.Add("CREATE SCHEMA IF NOT EXISTS \"minihcc\";");
        }

        statements.Add($"""
            CREATE TABLE IF NOT EXISTS {T("AppUsers")} (
                "Id" {txt} PRIMARY KEY,
                "UserCode" {txt} NOT NULL,
                "Email" {txt} NOT NULL,
                "FullName" {txt} NOT NULL,
                "Phone" {txt} NULL,
                "Role" {txt} NOT NULL,
                "DealerCode" {txt} NULL,
                "PasswordHash" {txt} NOT NULL,
                "FlagActive" {bl} NOT NULL,
                "CreatedAtUtc" {dt} NOT NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_AppUsers_Email" ON {T("AppUsers")} ("Email");
            """);

        statements.Add($"""
            CREATE TABLE IF NOT EXISTS {T("MstDealers")} (
                "Id" {txt} PRIMARY KEY,
                "DealerCode" {txt} NOT NULL,
                "DealerName" {txt} NOT NULL,
                "Region" {txt} NOT NULL,
                "ProvinceName" {txt} NOT NULL,
                "Hotline" {txt} NOT NULL,
                "ServiceBayCount" {num} NOT NULL,
                "ManagerName" {txt} NOT NULL,
                "Email" {txt} NOT NULL,
                "FlagActive" {bl} NOT NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_MstDealers_DealerCode" ON {T("MstDealers")} ("DealerCode");
            """);

        statements.Add($"""
            CREATE TABLE IF NOT EXISTS {T("MstDealerLocations")} (
                "Id" {txt} PRIMARY KEY,
                "DealerLocationCode" {txt} NOT NULL,
                "DealerCode" {txt} NOT NULL,
                "DealerLocationName" {txt} NOT NULL,
                "DealerAddress" {txt} NOT NULL,
                "DealerType" {txt} NOT NULL,
                "FlagActive" {bl} NOT NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_MstDealerLocations_Code" ON {T("MstDealerLocations")} ("DealerLocationCode");
            """);

        statements.Add($"""
            CREATE TABLE IF NOT EXISTS {T("MstCarModels")} (
                "Id" {txt} PRIMARY KEY,
                "TradeMarkCode" {txt} NOT NULL,
                "TradeMarkName" {txt} NOT NULL,
                "ModelCode" {txt} NOT NULL,
                "ModelName" {txt} NOT NULL,
                "Segment" {txt} NOT NULL,
                "FlagComplaint" {bl} NOT NULL,
                "FlagActive" {bl} NOT NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_MstCarModels_ModelCode" ON {T("MstCarModels")} ("ModelCode");
            """);

        statements.Add($"""
            CREATE TABLE IF NOT EXISTS {T("RecordMedia")} (
                "Id" {txt} PRIMARY KEY,
                "Kind" {txt} NOT NULL,
                "RecordKey" {txt} NOT NULL,
                "ImageUrl" {txt} NOT NULL,
                "MediaUrls" {txt} NOT NULL,
                "UpdatedAt" {dt} NOT NULL,
                "UpdatedBy" {txt} NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_RecordMedia_Kind_RecordKey" ON {T("RecordMedia")} ("Kind", "RecordKey");
            """);

        statements.Add($"""
            CREATE TABLE IF NOT EXISTS {T("MstAppointmentTypes")} (
                "Id" {txt} PRIMARY KEY,
                "AppointmentType" {txt} NOT NULL,
                "AppointmentTypeName" {txt} NOT NULL,
                "DefaultDurationMin" {num} NOT NULL,
                "Remark" {txt} NULL,
                "FlagActive" {bl} NOT NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_MstAppointmentTypes_Code" ON {T("MstAppointmentTypes")} ("AppointmentType");
            """);

        statements.Add($"""
            CREATE TABLE IF NOT EXISTS {T("MstComplaintGroupTypes")} (
                "Id" {txt} PRIMARY KEY,
                "ComplaintGroupType" {txt} NOT NULL,
                "ComplaintGroupTypeName" {txt} NOT NULL,
                "DefaultSlaHours" {num} NOT NULL,
                "Remark" {txt} NULL,
                "FlagActive" {bl} NOT NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_MstComplaintGroupTypes_Code" ON {T("MstComplaintGroupTypes")} ("ComplaintGroupType");
            """);

        statements.Add($"""
            CREATE TABLE IF NOT EXISTS {T("MstComplaintTags")} (
                "Id" {txt} PRIMARY KEY,
                "ComplaintTagCode" {txt} NOT NULL,
                "ComplaintTagName" {txt} NOT NULL,
                "SeverityWeight" {num} NOT NULL,
                "Remark" {txt} NULL,
                "FlagActive" {bl} NOT NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_MstComplaintTags_Code" ON {T("MstComplaintTags")} ("ComplaintTagCode");
            """);

        statements.Add($"""
            CREATE TABLE IF NOT EXISTS {T("MstCustomerSources")} (
                "Id" {txt} PRIMARY KEY,
                "CustomerSourceCode" {txt} NOT NULL,
                "CustomerSourceName" {txt} NOT NULL,
                "ChannelCategory" {txt} NOT NULL,
                "Remark" {txt} NULL,
                "FlagActive" {bl} NOT NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_MstCustomerSources_Code" ON {T("MstCustomerSources")} ("CustomerSourceCode");
            """);

        statements.Add($"""
            CREATE TABLE IF NOT EXISTS {T("MstCustomerTags")} (
                "Id" {txt} PRIMARY KEY,
                "CustomerTagCode" {txt} NOT NULL,
                "CustomerTagName" {txt} NOT NULL,
                "BadgeColor" {txt} NOT NULL,
                "Remark" {txt} NULL,
                "FlagActive" {bl} NOT NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_MstCustomerTags_Code" ON {T("MstCustomerTags")} ("CustomerTagCode");
            """);

        statements.Add($"""
            CREATE TABLE IF NOT EXISTS {T("MstTradeMarks")} (
                "Id" {txt} PRIMARY KEY,
                "TradeMarkCode" {txt} NOT NULL,
                "TradeMarkName" {txt} NOT NULL,
                "CountryOrigin" {txt} NOT NULL,
                "FlagActive" {bl} NOT NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_MstTradeMarks_Code" ON {T("MstTradeMarks")} ("TradeMarkCode");
            """);

        statements.Add($"""
            CREATE TABLE IF NOT EXISTS {T("MstSysConfigs")} (
                "Id" {txt} PRIMARY KEY,
                "ConfigKey" {txt} NOT NULL,
                "ConfigGroup" {txt} NOT NULL,
                "ConfigValue" {txt} NOT NULL,
                "Description" {txt} NOT NULL,
                "FlagActive" {bl} NOT NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_MstSysConfigs_Key" ON {T("MstSysConfigs")} ("ConfigKey");
            """);

        statements.Add($"""
            CREATE TABLE IF NOT EXISTS {T("SerCustomerCars")} (
                "Id" {txt} PRIMARY KEY,
                "CustomerCode" {txt} NOT NULL,
                "CustomerName" {txt} NOT NULL,
                "CustomerPhone" {txt} NOT NULL,
                "CustomerEmail" {txt} NULL,
                "CustomerAddress" {txt} NULL,
                "CustomerTagCode" {txt} NOT NULL,
                "CustomerSourceCode" {txt} NOT NULL,
                "PlateNo" {txt} NOT NULL,
                "VIN" {txt} NOT NULL,
                "TradeMarkCode" {txt} NOT NULL,
                "ModelCode" {txt} NOT NULL,
                "ModelName" {txt} NOT NULL,
                "ColorName" {txt} NOT NULL,
                "CurrentKm" {num} NOT NULL,
                "WarrantyExpiresDate" {txt} NOT NULL,
                "DealerCode" {txt} NOT NULL,
                "MemberNo" {txt} NULL,
                "CardTypeUse" {txt} NULL,
                "PointAvail" {num} NOT NULL,
                "FlagActive" {bl} NOT NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_SerCustomerCars_VIN" ON {T("SerCustomerCars")} ("VIN");
            """);

        statements.Add($"""
            CREATE TABLE IF NOT EXISTS {T("ReqMemberRegisters")} (
                "Id" {txt} PRIMARY KEY,
                "ReqMemberRegisterCode" {txt} NOT NULL,
                "ReqMemberRegisterStatus" {txt} NOT NULL,
                "DLCodeRegis" {txt} NOT NULL,
                "CustomerName" {txt} NOT NULL,
                "CustomerPhoneNo" {txt} NOT NULL,
                "CustomerEmail" {txt} NOT NULL,
                "CustomerIDNo" {txt} NULL,
                "CustomerDateOfBirth" {txt} NULL,
                "GenderName" {txt} NOT NULL,
                "ProvinceName" {txt} NOT NULL,
                "CustomerAddress" {txt} NULL,
                "CarNo" {txt} NOT NULL,
                "VIN" {txt} NOT NULL,
                "ModelName" {txt} NOT NULL,
                "TradeMarkName" {txt} NOT NULL,
                "ConsentProfileAndLogin" {bl} NOT NULL,
                "ConsentPreferencesAndAiHistory" {bl} NOT NULL,
                "ConsentPolicyVersion" {txt} NOT NULL,
                "RegisterDate" {dt} NOT NULL,
                "ApproveDTimeUtc" {dt} NULL,
                "Remark" {txt} NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_ReqMemberRegisters_Code" ON {T("ReqMemberRegisters")} ("ReqMemberRegisterCode");
            """);

        statements.Add($"""
            CREATE TABLE IF NOT EXISTS {T("HccCusCare72hs")} (
                "Id" {txt} PRIMARY KEY,
                "CusCareCodeSys" {txt} NOT NULL,
                "DealerCode" {txt} NOT NULL,
                "DealerName" {txt} NOT NULL,
                "RONo" {txt} NOT NULL,
                "AppointmentTypeName" {txt} NOT NULL,
                "CustomerName" {txt} NOT NULL,
                "CustomerPhone" {txt} NOT NULL,
                "CustomerEmail" {txt} NULL,
                "PlateNo" {txt} NOT NULL,
                "VIN" {txt} NOT NULL,
                "ModelCode" {txt} NOT NULL,
                "ModelName" {txt} NOT NULL,
                "UserCodeOwnerName" {txt} NOT NULL,
                "ActualDeliveryDTimeUtc" {dt} NOT NULL,
                "CheckInDTimeUtc" {dt} NOT NULL,
                "CusCareStatus" {txt} NOT NULL,
                "SatisfactionScore" {num} NULL,
                "FlagROIsRepair" {bl} NOT NULL,
                "FlagSendZalo" {bl} NOT NULL,
                "FlagZaloSurvey" {bl} NOT NULL,
                "QtyCall" {num} NOT NULL,
                "TicketID" {txt} NULL,
                "ComplaintCodeSys" {txt} NULL,
                "ContactDTimeUtc" {dt} NULL,
                "Remark" {txt} NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_HccCusCare72hs_Code" ON {T("HccCusCare72hs")} ("CusCareCodeSys");
            """);

        statements.Add($"""
            CREATE TABLE IF NOT EXISTS {T("HccCusCare72hCalls")} (
                "Id" {txt} PRIMARY KEY,
                "CusCareCodeSys" {txt} NOT NULL,
                "CallId" {txt} NOT NULL,
                "StartDTime" {dt} NOT NULL,
                "RemoteNumber" {txt} NOT NULL,
                "ToNumber" {txt} NOT NULL,
                "TalkTimeSec" {num} NOT NULL,
                "Outcome" {txt} NOT NULL,
                "SatisfactionScore" {num} NOT NULL,
                "EscalatedToComplaint" {bl} NOT NULL,
                "Remark" {txt} NULL,
                "RecFilePath" {txt} NULL,
                "LogLUBy" {txt} NOT NULL
            );
            """);

        statements.Add($"""
            CREATE TABLE IF NOT EXISTS {T("HccDlsVinSurveys")} (
                "Id" {txt} PRIMARY KEY,
                "DealNo" {txt} NOT NULL,
                "DealerCode" {txt} NOT NULL,
                "DealerName" {txt} NOT NULL,
                "DLRContractNo" {txt} NOT NULL,
                "Status" {txt} NOT NULL,
                "SalesManName" {txt} NOT NULL,
                "SalesTypeName" {txt} NOT NULL,
                "CustomerNameBuyer" {txt} NOT NULL,
                "CustomerPhoneBuyer" {txt} NOT NULL,
                "CustomerEmailBuyer" {txt} NULL,
                "VIN" {txt} NOT NULL,
                "PlateNo" {txt} NOT NULL,
                "ModelCode" {txt} NOT NULL,
                "ModelName" {txt} NOT NULL,
                "ColorName" {txt} NOT NULL,
                "DeliveryDate" {dt} NOT NULL,
                "WarrantyExpiresDate" {txt} NOT NULL,
                "CSKHStatus" {txt} NOT NULL,
                "FlagInstalledHM" {bl} NOT NULL,
                "FlagSendZalo" {bl} NOT NULL,
                "FlagZaloSurvey" {bl} NOT NULL,
                "SurveyChannel" {txt} NOT NULL,
                "RatingSale" {num} NULL,
                "RatingVehicle" {num} NULL,
                "NpsScore" {num} NULL,
                "ZaloSurveyDTimeUtc" {dt} NULL,
                "Remark" {txt} NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_HccDlsVinSurveys_DealNo" ON {T("HccDlsVinSurveys")} ("DealNo");
            """);

        statements.Add($"""
            CREATE TABLE IF NOT EXISTS {T("HccZaloSurveys")} (
                "Id" {txt} PRIMARY KEY,
                "ZaloUserID" {txt} NOT NULL,
                "ZaloName" {txt} NOT NULL,
                "CustomerName" {txt} NOT NULL,
                "CustomerPhoneNo" {txt} NOT NULL,
                "DriverName" {txt} NULL,
                "ModelCode" {txt} NOT NULL,
                "VIN" {txt} NOT NULL,
                "CarNo" {txt} NOT NULL,
                "Rating" {num} NOT NULL,
                "RatingSale" {num} NOT NULL,
                "CustomerMessage" {txt} NULL,
                "CreateDTimeUtc" {dt} NOT NULL
            );
            """);

        statements.Add($"""
            CREATE TABLE IF NOT EXISTS {T("HccAppointments")} (
                "Id" {txt} PRIMARY KEY,
                "AppointmentCodeSys" {txt} NOT NULL,
                "DealerCode" {txt} NOT NULL,
                "DealerName" {txt} NOT NULL,
                "AppointmentType" {txt} NOT NULL,
                "AppointmentTypeName" {txt} NOT NULL,
                "AppointmentDTimeUtc" {dt} NOT NULL,
                "AppointmentStatus" {txt} NOT NULL,
                "UserCodeOwner" {txt} NOT NULL,
                "AppointmentSourceName" {txt} NOT NULL,
                "CustomerName" {txt} NOT NULL,
                "CustomerPhone" {txt} NOT NULL,
                "PlateNo" {txt} NOT NULL,
                "VIN" {txt} NOT NULL,
                "ModelName" {txt} NOT NULL,
                "AppointmentRequest" {txt} NULL,
                "FlagSendZalo" {bl} NOT NULL,
                "TicketID" {txt} NULL,
                "Remark" {txt} NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_HccAppointments_Code" ON {T("HccAppointments")} ("AppointmentCodeSys");
            """);

        statements.Add($"""
            CREATE TABLE IF NOT EXISTS {T("HccCareCars")} (
                "Id" {txt} PRIMARY KEY,
                "CareCarCodeSys" {txt} NOT NULL,
                "DealerCode" {txt} NOT NULL,
                "NewsletterCode" {txt} NOT NULL,
                "NewsletterType" {txt} NOT NULL,
                "Description" {txt} NOT NULL,
                "CustomerNameHolder" {txt} NOT NULL,
                "CustomerPhoneHolder" {txt} NOT NULL,
                "VIN" {txt} NOT NULL,
                "PlateNo" {txt} NOT NULL,
                "ModelName" {txt} NOT NULL,
                "ContactStatus" {txt} NOT NULL,
                "CareCarStatus" {txt} NOT NULL,
                "FlagSendZalo" {bl} NOT NULL,
                "CreateDTimeUtc" {dt} NOT NULL,
                "Remark" {txt} NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_HccCareCars_Code" ON {T("HccCareCars")} ("CareCarCodeSys");
            """);

        statements.Add($"""
            CREATE TABLE IF NOT EXISTS {T("HccCustomerReminders")} (
                "Id" {txt} PRIMARY KEY,
                "CusReminderCodeSys" {txt} NOT NULL,
                "DealerCode" {txt} NOT NULL,
                "CusReminderType" {txt} NOT NULL,
                "CusReminderDTimeUtc" {dt} NOT NULL,
                "CusReminderKm" {num} NOT NULL,
                "CustomerName" {txt} NOT NULL,
                "CustomerPhone" {txt} NOT NULL,
                "VIN" {txt} NOT NULL,
                "PlateNo" {txt} NOT NULL,
                "ModelName" {txt} NOT NULL,
                "Km" {num} NOT NULL,
                "ReminderStatus" {txt} NOT NULL,
                "FlagService" {bl} NOT NULL,
                "FlagSendZalo" {bl} NOT NULL,
                "Remark" {txt} NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_HccCustomerReminders_Code" ON {T("HccCustomerReminders")} ("CusReminderCodeSys");
            """);

        statements.Add($"""
            CREATE TABLE IF NOT EXISTS {T("HccNoShows")} (
                "Id" {txt} PRIMARY KEY,
                "NoShowCodeSys" {txt} NOT NULL,
                "DealerCode" {txt} NOT NULL,
                "DealerName" {txt} NOT NULL,
                "NoShowType" {txt} NOT NULL,
                "NoShowTypeName" {txt} NOT NULL,
                "NoShowDTimeUtc" {dt} NOT NULL,
                "CustomerName" {txt} NOT NULL,
                "CustomerPhone" {txt} NOT NULL,
                "VIN" {txt} NOT NULL,
                "PlateNo" {txt} NOT NULL,
                "ModelName" {txt} NOT NULL,
                "Km" {num} NOT NULL,
                "QtyNoShow" {num} NOT NULL,
                "NoShowStatus" {txt} NOT NULL,
                "ROServiceNo" {txt} NULL,
                "FlagService" {bl} NOT NULL,
                "RebookedAppointmentCode" {txt} NULL,
                "Remark" {txt} NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_HccNoShows_Code" ON {T("HccNoShows")} ("NoShowCodeSys");
            """);

        statements.Add($"""
            CREATE TABLE IF NOT EXISTS {T("SerRoStatusHistories")} (
                "Id" {txt} PRIMARY KEY,
                "RONo" {txt} NOT NULL,
                "DealerCode" {txt} NOT NULL,
                "DealerName" {txt} NOT NULL,
                "PlateNo" {txt} NOT NULL,
                "VIN" {txt} NOT NULL,
                "ModelName" {txt} NOT NULL,
                "CustomerName" {txt} NOT NULL,
                "CustomerPhone" {txt} NOT NULL,
                "CheckInDate" {dt} NOT NULL,
                "EstimatedDeliveryDate" {dt} NOT NULL,
                "ActualDeliveryDate" {dt} NULL,
                "StageStatus" {txt} NOT NULL,
                "ServiceAdvisor" {txt} NOT NULL,
                "Km" {num} NOT NULL,
                "TotalAmount" {dec} NOT NULL,
                "Remark" {txt} NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_SerRoStatusHistories_RONo" ON {T("SerRoStatusHistories")} ("RONo");
            """);

        statements.Add($"""
            CREATE TABLE IF NOT EXISTS {T("HccComplaints")} (
                "Id" {txt} PRIMARY KEY,
                "ComplaintCodeSys" {txt} NOT NULL,
                "ComplaintCode" {txt} NOT NULL,
                "DealerCode" {txt} NOT NULL,
                "DealerCodeAssign" {txt} NOT NULL,
                "ComplaintTagCode" {txt} NOT NULL,
                "ComplaintTagName" {txt} NOT NULL,
                "ComplaintLevelCode" {txt} NOT NULL,
                "ComplaintLevelName" {txt} NOT NULL,
                "ComplaintSourceName" {txt} NOT NULL,
                "ComplaintTypeName" {txt} NOT NULL,
                "ComplaintGroupTypeName" {txt} NOT NULL,
                "CustomerName" {txt} NOT NULL,
                "CustomerPhone" {txt} NOT NULL,
                "CustomerEmail" {txt} NULL,
                "PlateNo" {txt} NOT NULL,
                "VIN" {txt} NOT NULL,
                "ModelName" {txt} NOT NULL,
                "UserCodeOwner" {txt} NOT NULL,
                "ComplaintStatus" {txt} NOT NULL,
                "ComplaintDTimeUtc" {dt} NOT NULL,
                "ComplaintMaxDTimeUtc" {dt} NOT NULL,
                "FinishDTimeUtc" {dt} NULL,
                "TicketID" {txt} NULL,
                "RefNoSys" {txt} NULL,
                "ComplaintDescriptions" {txt} NOT NULL,
                "ComplaintProcessDescriptions" {txt} NULL,
                "FlagSendZalo" {bl} NOT NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_HccComplaints_Code" ON {T("HccComplaints")} ("ComplaintCodeSys");
            """);

        statements.Add($"""
            CREATE TABLE IF NOT EXISTS {T("EtTickets")} (
                "Id" {txt} PRIMARY KEY,
                "TicketID" {txt} NOT NULL,
                "TicketName" {txt} NOT NULL,
                "TicketDetail" {txt} NOT NULL,
                "TicketStatus" {txt} NOT NULL,
                "TicketPriority" {txt} NOT NULL,
                "DepartmentName" {txt} NOT NULL,
                "AgentName" {txt} NOT NULL,
                "CustomerName" {txt} NOT NULL,
                "CustomerPhoneNo" {txt} NOT NULL,
                "ReceptionChannel" {txt} NOT NULL,
                "SlaLevel" {txt} NOT NULL,
                "TicketDeadline" {dt} NOT NULL,
                "FirstResTimeSec" {num} NOT NULL,
                "ResolutionTimeSec" {num} NOT NULL,
                "CreateDTimeUtc" {dt} NOT NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_EtTickets_TicketID" ON {T("EtTickets")} ("TicketID");
            """);

        statements.Add($"""
            CREATE TABLE IF NOT EXISTS {T("CallCallbacks")} (
                "Id" {txt} PRIMARY KEY,
                "CallBackId" {txt} NOT NULL,
                "DealerCode" {txt} NOT NULL,
                "DealerName" {txt} NOT NULL,
                "StartDTime" {dt} NOT NULL,
                "CallDTime" {dt} NULL,
                "RemoteNumber" {txt} NOT NULL,
                "ToNumber" {txt} NOT NULL,
                "CallTypeName" {txt} NOT NULL,
                "StateName" {txt} NOT NULL,
                "WorkTimeTypeName" {txt} NOT NULL,
                "QueueNumber" {txt} NOT NULL,
                "CallBranchQueueName" {txt} NOT NULL,
                "CallBranchAgentName" {txt} NOT NULL,
                "AgentCode" {txt} NOT NULL,
                "AgentName" {txt} NOT NULL,
                "CallBackStatus" {txt} NOT NULL,
                "TimeDifferenceSec" {num} NOT NULL,
                "TalkTimeSec" {num} NOT NULL,
                "Remark" {txt} NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_CallCallbacks_CallBackId" ON {T("CallCallbacks")} ("CallBackId");
            """);

        statements.Add($"""
            CREATE TABLE IF NOT EXISTS {T("ZaloTemplates")} (
                "Id" {txt} PRIMARY KEY,
                "TemplateId" {txt} NOT NULL,
                "TemplateName" {txt} NOT NULL,
                "ChannelType" {txt} NOT NULL,
                "SubFormCode" {txt} NOT NULL,
                "PreviewContent" {txt} NOT NULL,
                "Status" {txt} NOT NULL,
                "PriceVnd" {num} NOT NULL,
                "CreatedTime" {dt} NOT NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_ZaloTemplates_TemplateId" ON {T("ZaloTemplates")} ("TemplateId");
            """);

        statements.Add($"""
            CREATE TABLE IF NOT EXISTS {T("CpnZaloCampaigns")} (
                "Id" {txt} PRIMARY KEY,
                "ZaloCpnCode" {txt} NOT NULL,
                "ZaloCpnName" {txt} NOT NULL,
                "CampaignTypeCode" {txt} NOT NULL,
                "ZaloSendType" {txt} NOT NULL,
                "SubFormCode" {txt} NOT NULL,
                "TemplateId" {txt} NOT NULL,
                "TargetSegment" {txt} NOT NULL,
                "ZaloCpnStatus" {txt} NOT NULL,
                "TotalRecipients" {num} NOT NULL,
                "SentCount" {num} NOT NULL,
                "DeliveredCount" {num} NOT NULL,
                "SurveyCompletedCount" {num} NOT NULL,
                "CreateDTimeUtc" {dt} NOT NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_CpnZaloCampaigns_Code" ON {T("CpnZaloCampaigns")} ("ZaloCpnCode");
            """);

        await VinaSafeMigrator.ExecuteDdlBatchAsync(conn, statements, ct);
    }
}
