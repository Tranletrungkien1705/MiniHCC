using System.ComponentModel.DataAnnotations;

namespace MiniHCC.Models;

public sealed class AppUser
{
    [Key] public string Id { get; set; } = Guid.NewGuid().ToString("N");
    [MaxLength(64)] public string UserCode { get; set; } = string.Empty;
    [MaxLength(160)] public string Email { get; set; } = string.Empty;
    [MaxLength(160)] public string FullName { get; set; } = string.Empty;
    [MaxLength(32)] public string? Phone { get; set; }
    [MaxLength(64)] public string Role { get; set; } = "CareAgent";
    [MaxLength(32)] public string? DealerCode { get; set; }
    [System.Text.Json.Serialization.JsonIgnore] [MaxLength(256)] public string PasswordHash { get; set; } = string.Empty;
    public bool FlagActive { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class MstDealer
{
    [Key] public string Id { get; set; } = Guid.NewGuid().ToString("N");
    [MaxLength(32)] public string DealerCode { get; set; } = string.Empty;
    [MaxLength(180)] public string DealerName { get; set; } = string.Empty;
    [MaxLength(64)] public string Region { get; set; } = "Miền Bắc";
    [MaxLength(100)] public string ProvinceName { get; set; } = string.Empty;
    [MaxLength(32)] public string Hotline { get; set; } = string.Empty;
    public int ServiceBayCount { get; set; } = 12;
    [MaxLength(120)] public string ManagerName { get; set; } = string.Empty;
    [MaxLength(160)] public string Email { get; set; } = string.Empty;
    public bool FlagActive { get; set; } = true;
}

public sealed class MstDealerLocation
{
    [Key] public string Id { get; set; } = Guid.NewGuid().ToString("N");
    [MaxLength(32)] public string DealerLocationCode { get; set; } = string.Empty;
    [MaxLength(32)] public string DealerCode { get; set; } = string.Empty;
    [MaxLength(180)] public string DealerLocationName { get; set; } = string.Empty;
    [MaxLength(280)] public string DealerAddress { get; set; } = string.Empty;
    [MaxLength(32)] public string DealerType { get; set; } = "3S";
    public bool FlagActive { get; set; } = true;
}

public sealed class MstCarModel
{
    [Key] public string Id { get; set; } = Guid.NewGuid().ToString("N");
    [MaxLength(32)] public string TradeMarkCode { get; set; } = "VINACORE";
    [MaxLength(64)] public string TradeMarkName { get; set; } = "VinaCore";
    [MaxLength(32)] public string ModelCode { get; set; } = string.Empty;
    [MaxLength(120)] public string ModelName { get; set; } = string.Empty;
    [MaxLength(64)] public string Segment { get; set; } = "SUV";
    public bool FlagComplaint { get; set; } = true;
    public bool FlagActive { get; set; } = true;
}

public sealed class MstAppointmentType
{
    [Key] public string Id { get; set; } = Guid.NewGuid().ToString("N");
    [MaxLength(32)] public string AppointmentType { get; set; } = string.Empty;
    [MaxLength(120)] public string AppointmentTypeName { get; set; } = string.Empty;
    public int DefaultDurationMin { get; set; } = 60;
    [MaxLength(250)] public string? Remark { get; set; }
    public bool FlagActive { get; set; } = true;
}

public sealed class MstComplaintGroupType
{
    [Key] public string Id { get; set; } = Guid.NewGuid().ToString("N");
    [MaxLength(32)] public string ComplaintGroupType { get; set; } = string.Empty;
    [MaxLength(140)] public string ComplaintGroupTypeName { get; set; } = string.Empty;
    public int DefaultSlaHours { get; set; } = 24;
    [MaxLength(250)] public string? Remark { get; set; }
    public bool FlagActive { get; set; } = true;
}

public sealed class MstComplaintTag
{
    [Key] public string Id { get; set; } = Guid.NewGuid().ToString("N");
    [MaxLength(32)] public string ComplaintTagCode { get; set; } = string.Empty;
    [MaxLength(120)] public string ComplaintTagName { get; set; } = string.Empty;
    public int SeverityWeight { get; set; } = 2;
    [MaxLength(250)] public string? Remark { get; set; }
    public bool FlagActive { get; set; } = true;
}

public sealed class MstCustomerSource
{
    [Key] public string Id { get; set; } = Guid.NewGuid().ToString("N");
    [MaxLength(32)] public string CustomerSourceCode { get; set; } = string.Empty;
    [MaxLength(120)] public string CustomerSourceName { get; set; } = string.Empty;
    [MaxLength(64)] public string ChannelCategory { get; set; } = "Digital";
    [MaxLength(250)] public string? Remark { get; set; }
    public bool FlagActive { get; set; } = true;
}

public sealed class MstCustomerTag
{
    [Key] public string Id { get; set; } = Guid.NewGuid().ToString("N");
    [MaxLength(32)] public string CustomerTagCode { get; set; } = string.Empty;
    [MaxLength(120)] public string CustomerTagName { get; set; } = string.Empty;
    [MaxLength(32)] public string BadgeColor { get; set; } = "#2563eb";
    [MaxLength(250)] public string? Remark { get; set; }
    public bool FlagActive { get; set; } = true;
}

public sealed class MstTradeMark
{
    [Key] public string Id { get; set; } = Guid.NewGuid().ToString("N");
    [MaxLength(32)] public string TradeMarkCode { get; set; } = string.Empty;
    [MaxLength(120)] public string TradeMarkName { get; set; } = string.Empty;
    [MaxLength(80)] public string CountryOrigin { get; set; } = "Hàn Quốc / Việt Nam";
    public bool FlagActive { get; set; } = true;
}

public sealed class MstSysConfig
{
    [Key] public string Id { get; set; } = Guid.NewGuid().ToString("N");
    [MaxLength(64)] public string ConfigKey { get; set; } = string.Empty;
    [MaxLength(64)] public string ConfigGroup { get; set; } = "HCC";
    [MaxLength(240)] public string ConfigValue { get; set; } = string.Empty;
    [MaxLength(300)] public string Description { get; set; } = string.Empty;
    public bool FlagActive { get; set; } = true;
}

public sealed class SerCustomerCar
{
    [Key] public string Id { get; set; } = Guid.NewGuid().ToString("N");
    [MaxLength(48)] public string CustomerCode { get; set; } = string.Empty;
    [MaxLength(160)] public string CustomerName { get; set; } = string.Empty;
    [MaxLength(32)] public string CustomerPhone { get; set; } = string.Empty;
    [MaxLength(160)] public string? CustomerEmail { get; set; }
    [MaxLength(250)] public string? CustomerAddress { get; set; }
    [MaxLength(32)] public string CustomerTagCode { get; set; } = "VIP";
    [MaxLength(32)] public string CustomerSourceCode { get; set; } = "ZALO_MINIAPP";
    [MaxLength(32)] public string PlateNo { get; set; } = string.Empty;
    [MaxLength(32)] public string VIN { get; set; } = string.Empty;
    [MaxLength(32)] public string TradeMarkCode { get; set; } = "VINACORE";
    [MaxLength(32)] public string ModelCode { get; set; } = string.Empty;
    [MaxLength(120)] public string ModelName { get; set; } = string.Empty;
    [MaxLength(64)] public string ColorName { get; set; } = string.Empty;
    public int CurrentKm { get; set; }
    [MaxLength(32)] public string WarrantyExpiresDate { get; set; } = string.Empty;
    [MaxLength(32)] public string DealerCode { get; set; } = string.Empty;
    [MaxLength(48)] public string? MemberNo { get; set; }
    [MaxLength(32)] public string? CardTypeUse { get; set; }
    public int PointAvail { get; set; }
    public bool FlagActive { get; set; } = true;
}

public sealed class ReqMemberRegister
{
    [Key] public string Id { get; set; } = Guid.NewGuid().ToString("N");
    [MaxLength(48)] public string ReqMemberRegisterCode { get; set; } = string.Empty;
    [MaxLength(16)] public string ReqMemberRegisterStatus { get; set; } = "P"; // P, A1, A2, F, C
    [MaxLength(32)] public string DLCodeRegis { get; set; } = string.Empty;
    [MaxLength(160)] public string CustomerName { get; set; } = string.Empty;
    [MaxLength(32)] public string CustomerPhoneNo { get; set; } = string.Empty;
    [MaxLength(160)] public string CustomerEmail { get; set; } = string.Empty;
    [MaxLength(32)] public string? CustomerIDNo { get; set; }
    [MaxLength(32)] public string? CustomerDateOfBirth { get; set; }
    [MaxLength(16)] public string GenderName { get; set; } = "Nam";
    [MaxLength(80)] public string ProvinceName { get; set; } = "Hà Nội";
    [MaxLength(240)] public string? CustomerAddress { get; set; }
    [MaxLength(32)] public string CarNo { get; set; } = string.Empty;
    [MaxLength(32)] public string VIN { get; set; } = string.Empty;
    [MaxLength(120)] public string ModelName { get; set; } = string.Empty;
    [MaxLength(64)] public string TradeMarkName { get; set; } = "VinaCore";
    public bool ConsentProfileAndLogin { get; set; }
    public bool ConsentPreferencesAndAiHistory { get; set; }
    [MaxLength(32)] public string ConsentPolicyVersion { get; set; } = "2026.1";
    public DateTimeOffset RegisterDate { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ApproveDTimeUtc { get; set; }
    [MaxLength(300)] public string? Remark { get; set; }
}

public sealed class HccCusCare72h
{
    [Key] public string Id { get; set; } = Guid.NewGuid().ToString("N");
    [MaxLength(48)] public string CusCareCodeSys { get; set; } = string.Empty;
    [MaxLength(32)] public string DealerCode { get; set; } = string.Empty;
    [MaxLength(160)] public string DealerName { get; set; } = string.Empty;
    [MaxLength(48)] public string RONo { get; set; } = string.Empty;
    [MaxLength(120)] public string AppointmentTypeName { get; set; } = "Bảo dưỡng định kỳ";
    [MaxLength(160)] public string CustomerName { get; set; } = string.Empty;
    [MaxLength(32)] public string CustomerPhone { get; set; } = string.Empty;
    [MaxLength(160)] public string? CustomerEmail { get; set; }
    [MaxLength(32)] public string PlateNo { get; set; } = string.Empty;
    [MaxLength(32)] public string VIN { get; set; } = string.Empty;
    [MaxLength(32)] public string ModelCode { get; set; } = string.Empty;
    [MaxLength(120)] public string ModelName { get; set; } = string.Empty;
    [MaxLength(120)] public string UserCodeOwnerName { get; set; } = string.Empty;
    public DateTimeOffset ActualDeliveryDTimeUtc { get; set; } = DateTimeOffset.UtcNow.AddHours(-28);
    public DateTimeOffset CheckInDTimeUtc { get; set; } = DateTimeOffset.UtcNow.AddHours(-34);
    [MaxLength(16)] public string CusCareStatus { get; set; } = "P"; // P=Chờ gọi, C=Đã liên hệ, F=Hoàn tất, E=Khiếu nại
    public int? SatisfactionScore { get; set; }
    public bool FlagROIsRepair { get; set; }
    public bool FlagSendZalo { get; set; }
    public bool FlagZaloSurvey { get; set; }
    public int QtyCall { get; set; }
    [MaxLength(48)] public string? TicketID { get; set; }
    [MaxLength(48)] public string? ComplaintCodeSys { get; set; }
    public DateTimeOffset? ContactDTimeUtc { get; set; }
    [MaxLength(400)] public string? Remark { get; set; }
}

public sealed class HccCusCare72hCall
{
    [Key] public string Id { get; set; } = Guid.NewGuid().ToString("N");
    [MaxLength(48)] public string CusCareCodeSys { get; set; } = string.Empty;
    [MaxLength(48)] public string CallId { get; set; } = string.Empty;
    public DateTimeOffset StartDTime { get; set; } = DateTimeOffset.UtcNow;
    [MaxLength(32)] public string RemoteNumber { get; set; } = string.Empty;
    [MaxLength(32)] public string ToNumber { get; set; } = "1900-636-001";
    public int TalkTimeSec { get; set; }
    [MaxLength(64)] public string Outcome { get; set; } = "Hài lòng";
    public int SatisfactionScore { get; set; } = 5;
    public bool EscalatedToComplaint { get; set; }
    [MaxLength(400)] public string? Remark { get; set; }
    [MaxLength(200)] public string? RecFilePath { get; set; }
    [MaxLength(120)] public string LogLUBy { get; set; } = "care72h@vinahcc.vn";
}

public sealed class HccDlsVinSurvey
{
    [Key] public string Id { get; set; } = Guid.NewGuid().ToString("N");
    [MaxLength(48)] public string DealNo { get; set; } = string.Empty;
    [MaxLength(32)] public string DealerCode { get; set; } = string.Empty;
    [MaxLength(160)] public string DealerName { get; set; } = string.Empty;
    [MaxLength(48)] public string DLRContractNo { get; set; } = string.Empty;
    [MaxLength(16)] public string Status { get; set; } = "A"; // P=Mới tạo, A=Đã duyệt
    [MaxLength(120)] public string SalesManName { get; set; } = string.Empty;
    [MaxLength(64)] public string SalesTypeName { get; set; } = "Cá nhân";
    [MaxLength(160)] public string CustomerNameBuyer { get; set; } = string.Empty;
    [MaxLength(32)] public string CustomerPhoneBuyer { get; set; } = string.Empty;
    [MaxLength(160)] public string? CustomerEmailBuyer { get; set; }
    [MaxLength(32)] public string VIN { get; set; } = string.Empty;
    [MaxLength(32)] public string PlateNo { get; set; } = string.Empty;
    [MaxLength(32)] public string ModelCode { get; set; } = string.Empty;
    [MaxLength(120)] public string ModelName { get; set; } = string.Empty;
    [MaxLength(64)] public string ColorName { get; set; } = "Trắng";
    public DateTimeOffset DeliveryDate { get; set; } = DateTimeOffset.UtcNow.AddDays(-3);
    [MaxLength(32)] public string WarrantyExpiresDate { get; set; } = "2031-05-01";
    [MaxLength(32)] public string CSKHStatus { get; set; } = "Chờ khảo sát";
    public bool FlagInstalledHM { get; set; } = true;
    public bool FlagSendZalo { get; set; }
    public bool FlagZaloSurvey { get; set; }
    [MaxLength(32)] public string SurveyChannel { get; set; } = "Zalo ZNS";
    public int? RatingSale { get; set; }
    public int? RatingVehicle { get; set; }
    public int? NpsScore { get; set; }
    public DateTimeOffset? ZaloSurveyDTimeUtc { get; set; }
    [MaxLength(300)] public string? Remark { get; set; }
}

public sealed class HccZaloSurvey
{
    [Key] public string Id { get; set; } = Guid.NewGuid().ToString("N");
    [MaxLength(64)] public string ZaloUserID { get; set; } = string.Empty;
    [MaxLength(120)] public string ZaloName { get; set; } = string.Empty;
    [MaxLength(160)] public string CustomerName { get; set; } = string.Empty;
    [MaxLength(32)] public string CustomerPhoneNo { get; set; } = string.Empty;
    [MaxLength(120)] public string? DriverName { get; set; }
    [MaxLength(32)] public string ModelCode { get; set; } = string.Empty;
    [MaxLength(32)] public string VIN { get; set; } = string.Empty;
    [MaxLength(32)] public string CarNo { get; set; } = string.Empty;
    public int Rating { get; set; } = 5;
    public int RatingSale { get; set; } = 5;
    [MaxLength(400)] public string? CustomerMessage { get; set; }
    public DateTimeOffset CreateDTimeUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class HccAppointment
{
    [Key] public string Id { get; set; } = Guid.NewGuid().ToString("N");
    [MaxLength(48)] public string AppointmentCodeSys { get; set; } = string.Empty;
    [MaxLength(32)] public string DealerCode { get; set; } = string.Empty;
    [MaxLength(160)] public string DealerName { get; set; } = string.Empty;
    [MaxLength(32)] public string AppointmentType { get; set; } = "BDĐK";
    [MaxLength(120)] public string AppointmentTypeName { get; set; } = "Bảo dưỡng định kỳ";
    public DateTimeOffset AppointmentDTimeUtc { get; set; } = DateTimeOffset.UtcNow.AddDays(1);
    [MaxLength(16)] public string AppointmentStatus { get; set; } = "P"; // P=Mới tạo, C=Đã xác nhận, W=Chờ tiếp nhận, F=Hoàn tất, R=Hủy, N=No-Show
    [MaxLength(120)] public string UserCodeOwner { get; set; } = string.Empty;
    [MaxLength(64)] public string AppointmentSourceName { get; set; } = "Zalo MiniApp";
    [MaxLength(160)] public string CustomerName { get; set; } = string.Empty;
    [MaxLength(32)] public string CustomerPhone { get; set; } = string.Empty;
    [MaxLength(32)] public string PlateNo { get; set; } = string.Empty;
    [MaxLength(32)] public string VIN { get; set; } = string.Empty;
    [MaxLength(120)] public string ModelName { get; set; } = string.Empty;
    [MaxLength(300)] public string? AppointmentRequest { get; set; }
    public bool FlagSendZalo { get; set; }
    [MaxLength(48)] public string? TicketID { get; set; }
    [MaxLength(300)] public string? Remark { get; set; }
}

public sealed class HccCareCar
{
    [Key] public string Id { get; set; } = Guid.NewGuid().ToString("N");
    [MaxLength(48)] public string CareCarCodeSys { get; set; } = string.Empty;
    [MaxLength(32)] public string DealerCode { get; set; } = string.Empty;
    [MaxLength(48)] public string NewsletterCode { get; set; } = string.Empty;
    [MaxLength(80)] public string NewsletterType { get; set; } = "Chiến dịch Tri ân";
    [MaxLength(280)] public string Description { get; set; } = string.Empty;
    [MaxLength(160)] public string CustomerNameHolder { get; set; } = string.Empty;
    [MaxLength(32)] public string CustomerPhoneHolder { get; set; } = string.Empty;
    [MaxLength(32)] public string VIN { get; set; } = string.Empty;
    [MaxLength(32)] public string PlateNo { get; set; } = string.Empty;
    [MaxLength(120)] public string ModelName { get; set; } = string.Empty;
    [MaxLength(32)] public string ContactStatus { get; set; } = "Đã liên hệ";
    [MaxLength(32)] public string CareCarStatus { get; set; } = "Đang triển khai";
    public bool FlagSendZalo { get; set; }
    public DateTimeOffset CreateDTimeUtc { get; set; } = DateTimeOffset.UtcNow;
    [MaxLength(300)] public string? Remark { get; set; }
}

public sealed class HccCustomerReminder
{
    [Key] public string Id { get; set; } = Guid.NewGuid().ToString("N");
    [MaxLength(48)] public string CusReminderCodeSys { get; set; } = string.Empty;
    [MaxLength(32)] public string DealerCode { get; set; } = string.Empty;
    [MaxLength(64)] public string CusReminderType { get; set; } = "Nhắc BD 10.000 Km";
    public DateTimeOffset CusReminderDTimeUtc { get; set; } = DateTimeOffset.UtcNow.AddDays(3);
    public int CusReminderKm { get; set; } = 10000;
    [MaxLength(160)] public string CustomerName { get; set; } = string.Empty;
    [MaxLength(32)] public string CustomerPhone { get; set; } = string.Empty;
    [MaxLength(32)] public string VIN { get; set; } = string.Empty;
    [MaxLength(32)] public string PlateNo { get; set; } = string.Empty;
    [MaxLength(120)] public string ModelName { get; set; } = string.Empty;
    public int Km { get; set; } = 9600;
    [MaxLength(32)] public string ReminderStatus { get; set; } = "Chờ nhắc";
    public bool FlagService { get; set; }
    public bool FlagSendZalo { get; set; }
    [MaxLength(300)] public string? Remark { get; set; }
}

public sealed class HccNoShow
{
    [Key] public string Id { get; set; } = Guid.NewGuid().ToString("N");
    [MaxLength(48)] public string NoShowCodeSys { get; set; } = string.Empty;
    [MaxLength(32)] public string DealerCode { get; set; } = string.Empty;
    [MaxLength(160)] public string DealerName { get; set; } = string.Empty;
    [MaxLength(32)] public string NoShowType { get; set; } = "HEN_KHONG_DEN";
    [MaxLength(120)] public string NoShowTypeName { get; set; } = "Lịch hẹn quá giờ không tới";
    public DateTimeOffset NoShowDTimeUtc { get; set; } = DateTimeOffset.UtcNow.AddDays(-1);
    [MaxLength(160)] public string CustomerName { get; set; } = string.Empty;
    [MaxLength(32)] public string CustomerPhone { get; set; } = string.Empty;
    [MaxLength(32)] public string VIN { get; set; } = string.Empty;
    [MaxLength(32)] public string PlateNo { get; set; } = string.Empty;
    [MaxLength(120)] public string ModelName { get; set; } = string.Empty;
    public int Km { get; set; }
    public int QtyNoShow { get; set; } = 1;
    [MaxLength(16)] public string NoShowStatus { get; set; } = "P"; // P=Chờ giải cứu, C=Đã liên hệ, B=Đã đặt lại lịch, F=Quay lại xưởng
    [MaxLength(48)] public string? ROServiceNo { get; set; }
    public bool FlagService { get; set; }
    [MaxLength(48)] public string? RebookedAppointmentCode { get; set; }
    [MaxLength(300)] public string? Remark { get; set; }
}

public sealed class SerRoStatusHistory
{
    [Key] public string Id { get; set; } = Guid.NewGuid().ToString("N");
    [MaxLength(48)] public string RONo { get; set; } = string.Empty;
    [MaxLength(32)] public string DealerCode { get; set; } = string.Empty;
    [MaxLength(160)] public string DealerName { get; set; } = string.Empty;
    [MaxLength(32)] public string PlateNo { get; set; } = string.Empty;
    [MaxLength(32)] public string VIN { get; set; } = string.Empty;
    [MaxLength(120)] public string ModelName { get; set; } = string.Empty;
    [MaxLength(160)] public string CustomerName { get; set; } = string.Empty;
    [MaxLength(32)] public string CustomerPhone { get; set; } = string.Empty;
    public DateTimeOffset CheckInDate { get; set; } = DateTimeOffset.UtcNow.AddHours(-5);
    public DateTimeOffset EstimatedDeliveryDate { get; set; } = DateTimeOffset.UtcNow.AddHours(2);
    public DateTimeOffset? ActualDeliveryDate { get; set; }
    [MaxLength(32)] public string StageStatus { get; set; } = "DangSuaChua"; // TiepNhan, DangSuaChua, ChoPhuTung, KiemTraCL, SanSangGiao, DaGiaoXe
    [MaxLength(120)] public string ServiceAdvisor { get; set; } = string.Empty;
    public int Km { get; set; }
    public decimal TotalAmount { get; set; }
    [MaxLength(300)] public string? Remark { get; set; }
}

public sealed class HccComplaint
{
    [Key] public string Id { get; set; } = Guid.NewGuid().ToString("N");
    [MaxLength(48)] public string ComplaintCodeSys { get; set; } = string.Empty;
    [MaxLength(48)] public string ComplaintCode { get; set; } = string.Empty;
    [MaxLength(32)] public string DealerCode { get; set; } = string.Empty;
    [MaxLength(32)] public string DealerCodeAssign { get; set; } = string.Empty;
    [MaxLength(32)] public string ComplaintTagCode { get; set; } = "DV_SAU_SC";
    [MaxLength(120)] public string ComplaintTagName { get; set; } = "Chất lượng sửa chữa";
    [MaxLength(32)] public string ComplaintLevelCode { get; set; } = "L2";
    [MaxLength(64)] public string ComplaintLevelName { get; set; } = "Mức 2 - Khẩn";
    [MaxLength(64)] public string ComplaintSourceName { get; set; } = "Chăm sóc 72h";
    [MaxLength(100)] public string ComplaintTypeName { get; set; } = "Dịch vụ xưởng";
    [MaxLength(120)] public string ComplaintGroupTypeName { get; set; } = "Chất lượng & Tiến độ";
    [MaxLength(160)] public string CustomerName { get; set; } = string.Empty;
    [MaxLength(32)] public string CustomerPhone { get; set; } = string.Empty;
    [MaxLength(160)] public string? CustomerEmail { get; set; }
    [MaxLength(32)] public string PlateNo { get; set; } = string.Empty;
    [MaxLength(32)] public string VIN { get; set; } = string.Empty;
    [MaxLength(120)] public string ModelName { get; set; } = string.Empty;
    [MaxLength(120)] public string UserCodeOwner { get; set; } = string.Empty;
    [MaxLength(16)] public string ComplaintStatus { get; set; } = "P"; // P=Mới, A1=Đang xử lý, A2=NPP hỗ trợ, F=Đã xử lý, C=Đóng
    public DateTimeOffset ComplaintDTimeUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset ComplaintMaxDTimeUtc { get; set; } = DateTimeOffset.UtcNow.AddHours(24);
    public DateTimeOffset? FinishDTimeUtc { get; set; }
    [MaxLength(48)] public string? TicketID { get; set; }
    [MaxLength(48)] public string? RefNoSys { get; set; }
    [MaxLength(600)] public string ComplaintDescriptions { get; set; } = string.Empty;
    [MaxLength(600)] public string? ComplaintProcessDescriptions { get; set; }
    public bool FlagSendZalo { get; set; }
}

public sealed class EtTicket
{
    [Key] public string Id { get; set; } = Guid.NewGuid().ToString("N");
    [MaxLength(48)] public string TicketID { get; set; } = string.Empty;
    [MaxLength(200)] public string TicketName { get; set; } = string.Empty;
    [MaxLength(600)] public string TicketDetail { get; set; } = string.Empty;
    [MaxLength(24)] public string TicketStatus { get; set; } = "OPEN"; // OPEN, IN_PROGRESS, ESCALATED, RESOLVED, CLOSED
    [MaxLength(24)] public string TicketPriority { get; set; } = "HIGH"; // LOW, MEDIUM, HIGH, URGENT
    [MaxLength(80)] public string DepartmentName { get; set; } = "Chăm sóc Khách hàng";
    [MaxLength(120)] public string AgentName { get; set; } = string.Empty;
    [MaxLength(160)] public string CustomerName { get; set; } = string.Empty;
    [MaxLength(32)] public string CustomerPhoneNo { get; set; } = string.Empty;
    [MaxLength(64)] public string ReceptionChannel { get; set; } = "Hotline 1900";
    [MaxLength(32)] public string SlaLevel { get; set; } = "SLA 24h";
    public DateTimeOffset TicketDeadline { get; set; } = DateTimeOffset.UtcNow.AddHours(24);
    public int FirstResTimeSec { get; set; } = 180;
    public int ResolutionTimeSec { get; set; }
    public DateTimeOffset CreateDTimeUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class CallCallback
{
    [Key] public string Id { get; set; } = Guid.NewGuid().ToString("N");
    [MaxLength(48)] public string CallBackId { get; set; } = string.Empty;
    [MaxLength(32)] public string DealerCode { get; set; } = string.Empty;
    [MaxLength(160)] public string DealerName { get; set; } = string.Empty;
    public DateTimeOffset StartDTime { get; set; } = DateTimeOffset.UtcNow.AddMinutes(-35);
    public DateTimeOffset? CallDTime { get; set; }
    [MaxLength(32)] public string RemoteNumber { get; set; } = string.Empty;
    [MaxLength(32)] public string ToNumber { get; set; } = "1900-636-001";
    [MaxLength(32)] public string CallTypeName { get; set; } = "Incoming";
    [MaxLength(48)] public string StateName { get; set; } = "Gọi nhỡ";
    [MaxLength(48)] public string WorkTimeTypeName { get; set; } = "Trong giờ hành chính";
    [MaxLength(32)] public string QueueNumber { get; set; } = "8001";
    [MaxLength(80)] public string CallBranchQueueName { get; set; } = "Nhánh Bảo dưỡng & Đặt hẹn";
    [MaxLength(80)] public string CallBranchAgentName { get; set; } = "Tổng đài CSKH Miền Bắc";
    [MaxLength(32)] public string AgentCode { get; set; } = "AG-01";
    [MaxLength(120)] public string AgentName { get; set; } = "Nguyễn Thu Hà";
    [MaxLength(24)] public string CallBackStatus { get; set; } = "PENDING"; // PENDING, ASSIGNED, COMPLETED, REJECTED
    public int TimeDifferenceSec { get; set; } = 195;
    public int TalkTimeSec { get; set; }
    [MaxLength(300)] public string? Remark { get; set; }
}

public sealed class ZaloTemplate
{
    [Key] public string Id { get; set; } = Guid.NewGuid().ToString("N");
    [MaxLength(48)] public string TemplateId { get; set; } = string.Empty;
    [MaxLength(180)] public string TemplateName { get; set; } = string.Empty;
    [MaxLength(32)] public string ChannelType { get; set; } = "ZNS"; // ZNS, Follower, MiniApp
    [MaxLength(48)] public string SubFormCode { get; set; } = string.Empty;
    [MaxLength(600)] public string PreviewContent { get; set; } = string.Empty;
    [MaxLength(32)] public string Status { get; set; } = "ENABLE";
    public int PriceVnd { get; set; } = 220;
    public DateTimeOffset CreatedTime { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class CpnZaloCampaign
{
    [Key] public string Id { get; set; } = Guid.NewGuid().ToString("N");
    [MaxLength(48)] public string ZaloCpnCode { get; set; } = string.Empty;
    [MaxLength(180)] public string ZaloCpnName { get; set; } = string.Empty;
    [MaxLength(48)] public string CampaignTypeCode { get; set; } = "SURVEY_VIN";
    [MaxLength(32)] public string ZaloSendType { get; set; } = "ZNS_AUTO";
    [MaxLength(48)] public string SubFormCode { get; set; } = string.Empty;
    [MaxLength(48)] public string TemplateId { get; set; } = string.Empty;
    [MaxLength(120)] public string TargetSegment { get; set; } = "Khách giao xe mới 7 ngày";
    [MaxLength(16)] public string ZaloCpnStatus { get; set; } = "A"; // P=Nháp, A=Đang chạy, F=Hoàn tất
    public int TotalRecipients { get; set; }
    public int SentCount { get; set; }
    public int DeliveredCount { get; set; }
    public int SurveyCompletedCount { get; set; }
    public DateTimeOffset CreateDTimeUtc { get; set; } = DateTimeOffset.UtcNow;
}
