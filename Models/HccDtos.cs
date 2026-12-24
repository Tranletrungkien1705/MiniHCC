using System.Text.Json;

namespace MiniHCC.Models;

public sealed record ExportTableRequest(
    string? Title,
    List<string>? Columns,
    List<List<JsonElement>>? Rows);

public sealed record LoginRequest(string Email, string Password);

public sealed record RegisterRequest(
    string Email,
    string Password,
    string FullName,
    string? Phone,
    string? Role,
    string? DealerCode,
    bool ConsentProfileAndLogin,
    bool ConsentPreferencesAndAiHistory);

public sealed record AuthUserDto(
    string UserId,
    string UserCode,
    string Email,
    string FullName,
    string? Phone,
    string Role,
    string? DealerCode);

public sealed record AuthResponse(
    string Token,
    AuthUserDto User,
    bool ConsentTier1,
    bool ConsentTier2);

public sealed record Log72hCallRequest(
    int SatisfactionScore,
    string? Outcome,
    int TalkTimeSec,
    string? Remark,
    bool EscalateToComplaint = false,
    string? AgentName = null);

public sealed record SubmitVinSurveyRequest(
    int RatingSale,
    int RatingVehicle,
    int NpsScore,
    string? SurveyChannel = "Zalo ZNS",
    string? Remark = null);

public sealed record ImportVinSurveyBatchRequest(
    IReadOnlyList<ImportVinSurveyItem> Items);

public sealed record ImportVinSurveyItem(
    string DealerCode,
    string DLRContractNo,
    string SalesManName,
    string CustomerNameBuyer,
    string CustomerPhoneBuyer,
    string? CustomerEmailBuyer,
    string VIN,
    string PlateNo,
    string ModelCode,
    string ModelName,
    string ColorName);

public sealed record CreateAppointmentRequest(
    string DealerCode,
    string AppointmentType,
    DateTimeOffset AppointmentDTimeUtc,
    string CustomerName,
    string CustomerPhone,
    string PlateNo,
    string VIN,
    string ModelName,
    string? AppointmentRequest,
    string? UserCodeOwner,
    string? AppointmentSourceName);

public sealed record RescueNoShowRequest(
    DateTimeOffset NewAppointmentDTimeUtc,
    string? ServiceAdvisor,
    string? Remark);

public sealed record CreateComplaintRequest(
    string DealerCode,
    string CustomerName,
    string CustomerPhone,
    string PlateNo,
    string VIN,
    string ModelName,
    string ComplaintTagCode,
    string ComplaintLevelCode,
    string ComplaintSourceName,
    string ComplaintDescriptions,
    string? UserCodeOwner);

public sealed record UpdateComplaintStatusRequest(
    string Status,
    string? ProcessDescription,
    string? DealerCodeAssign);

public sealed record CreateMemberRegisterRequest(
    string DLCodeRegis,
    string CustomerName,
    string CustomerPhoneNo,
    string CustomerEmail,
    string? CustomerIDNo,
    string? CustomerDateOfBirth,
    string GenderName,
    string ProvinceName,
    string? CustomerAddress,
    string CarNo,
    string VIN,
    string ModelName,
    bool ConsentProfileAndLogin,
    bool ConsentPreferencesAndAiHistory,
    string? Remark);

public sealed record DispatchCampaignRequest(
    string? TargetSegment,
    int? AdditionalRecipients);

public sealed record DashboardSummaryDto(
    int Total72hQueue,
    int Completed72hCalls,
    double Completion72hRate,
    double Avg72hSatisfaction,
    int TotalVinSurveys,
    int CompletedVinSurveys,
    double VinSurveyResponseRate,
    double AvgNpsScore,
    int TotalAppointments,
    int TotalNoShows,
    int RescuedNoShows,
    double NoShowRescueRate,
    int OpenComplaints,
    int SlaBreachedComplaints,
    double ComplaintSlaRate,
    int TotalZaloSent,
    int TotalZaloDelivered,
    double ZaloDeliveryRate,
    int PendingMemberApprovals,
    int PendingCallbacks,
    IReadOnlyList<DealerLeaderboardItem> DealerLeaderboard,
    IReadOnlyList<DailyCareTrendItem> DailyTrends);

public sealed record DealerLeaderboardItem(
    string DealerCode,
    string DealerName,
    string Region,
    int Care72hTotal,
    double? Care72hRate,
    int VinSurveysCompleted,
    double? AvgCsat,
    double? AvgNps,
    int OpenComplaints);

public sealed record DailyCareTrendItem(
    string DayLabel,
    int Calls72h,
    int SurveysCompleted,
    int AppointmentsBooked,
    int NoShowsRescued);

public sealed record Rpt72hSummaryByDealerDto(
    string DealerCode,
    string DealerName,
    int RoAll,
    int RoCustomerPay,
    int RoInsurance,
    int RoInternal,
    int ContactedCount,
    int SatisfiedCount,
    int EscalatedCount,
    double? CompletionRate,
    double? AvgScore);

public sealed record RptCallDetailDto(
    string DealerCode,
    string DealerName,
    int TotalMissedCalls,
    int CompletedCallbacks,
    int PendingCallbacks,
    int RejectedCallbacks,
    double AvgResponseSec,
    double AvgTalkTimeSec,
    double? CallbackRate);
