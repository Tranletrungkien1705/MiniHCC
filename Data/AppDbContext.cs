using Microsoft.EntityFrameworkCore;
using MiniHCC.Models;

namespace MiniHCC.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public bool UsePostgresSchema { get; set; }

    public DbSet<AppUser> AppUsers => Set<AppUser>();
    public DbSet<MstDealer> MstDealers => Set<MstDealer>();
    public DbSet<MstDealerLocation> MstDealerLocations => Set<MstDealerLocation>();
    public DbSet<MstCarModel> MstCarModels => Set<MstCarModel>();
    public DbSet<MstAppointmentType> MstAppointmentTypes => Set<MstAppointmentType>();
    public DbSet<MstComplaintGroupType> MstComplaintGroupTypes => Set<MstComplaintGroupType>();
    public DbSet<MstComplaintTag> MstComplaintTags => Set<MstComplaintTag>();
    public DbSet<MstCustomerSource> MstCustomerSources => Set<MstCustomerSource>();
    public DbSet<MstCustomerTag> MstCustomerTags => Set<MstCustomerTag>();
    public DbSet<MstTradeMark> MstTradeMarks => Set<MstTradeMark>();
    public DbSet<MstSysConfig> MstSysConfigs => Set<MstSysConfig>();
    public DbSet<SerCustomerCar> SerCustomerCars => Set<SerCustomerCar>();
    public DbSet<ReqMemberRegister> ReqMemberRegisters => Set<ReqMemberRegister>();
    public DbSet<HccCusCare72h> HccCusCare72hs => Set<HccCusCare72h>();
    public DbSet<HccCusCare72hCall> HccCusCare72hCalls => Set<HccCusCare72hCall>();
    public DbSet<HccDlsVinSurvey> HccDlsVinSurveys => Set<HccDlsVinSurvey>();
    public DbSet<HccZaloSurvey> HccZaloSurveys => Set<HccZaloSurvey>();
    public DbSet<HccAppointment> HccAppointments => Set<HccAppointment>();
    public DbSet<HccCareCar> HccCareCars => Set<HccCareCar>();
    public DbSet<HccCustomerReminder> HccCustomerReminders => Set<HccCustomerReminder>();
    public DbSet<HccNoShow> HccNoShows => Set<HccNoShow>();
    public DbSet<SerRoStatusHistory> SerRoStatusHistories => Set<SerRoStatusHistory>();
    public DbSet<HccComplaint> HccComplaints => Set<HccComplaint>();
    public DbSet<EtTicket> EtTickets => Set<EtTicket>();
    public DbSet<CallCallback> CallCallbacks => Set<CallCallback>();
    public DbSet<ZaloTemplate> ZaloTemplates => Set<ZaloTemplate>();
    public DbSet<CpnZaloCampaign> CpnZaloCampaigns => Set<CpnZaloCampaign>();
    public DbSet<RecordMedia> RecordMedia => Set<RecordMedia>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<RecordMedia>().HasIndex(x => new { x.Kind, x.RecordKey }).IsUnique();
        if (Database.IsNpgsql())
        {
            modelBuilder.HasDefaultSchema("minihcc");
        }

        modelBuilder.Entity<AppUser>().ToTable("AppUsers").HasIndex(x => x.Email).IsUnique();
        modelBuilder.Entity<MstDealer>().ToTable("MstDealers").HasIndex(x => x.DealerCode).IsUnique();
        modelBuilder.Entity<MstDealerLocation>().ToTable("MstDealerLocations").HasIndex(x => x.DealerLocationCode).IsUnique();
        modelBuilder.Entity<MstCarModel>().ToTable("MstCarModels").HasIndex(x => x.ModelCode).IsUnique();
        modelBuilder.Entity<MstAppointmentType>().ToTable("MstAppointmentTypes").HasIndex(x => x.AppointmentType).IsUnique();
        modelBuilder.Entity<MstComplaintGroupType>().ToTable("MstComplaintGroupTypes").HasIndex(x => x.ComplaintGroupType).IsUnique();
        modelBuilder.Entity<MstComplaintTag>().ToTable("MstComplaintTags").HasIndex(x => x.ComplaintTagCode).IsUnique();
        modelBuilder.Entity<MstCustomerSource>().ToTable("MstCustomerSources").HasIndex(x => x.CustomerSourceCode).IsUnique();
        modelBuilder.Entity<MstCustomerTag>().ToTable("MstCustomerTags").HasIndex(x => x.CustomerTagCode).IsUnique();
        modelBuilder.Entity<MstTradeMark>().ToTable("MstTradeMarks").HasIndex(x => x.TradeMarkCode).IsUnique();
        modelBuilder.Entity<MstSysConfig>().ToTable("MstSysConfigs").HasIndex(x => x.ConfigKey).IsUnique();
        modelBuilder.Entity<SerCustomerCar>().ToTable("SerCustomerCars").HasIndex(x => x.VIN).IsUnique();
        modelBuilder.Entity<ReqMemberRegister>().ToTable("ReqMemberRegisters").HasIndex(x => x.ReqMemberRegisterCode).IsUnique();
        modelBuilder.Entity<HccCusCare72h>().ToTable("HccCusCare72hs").HasIndex(x => x.CusCareCodeSys).IsUnique();
        modelBuilder.Entity<HccCusCare72hCall>().ToTable("HccCusCare72hCalls");
        modelBuilder.Entity<HccDlsVinSurvey>().ToTable("HccDlsVinSurveys").HasIndex(x => x.DealNo).IsUnique();
        modelBuilder.Entity<HccZaloSurvey>().ToTable("HccZaloSurveys");
        modelBuilder.Entity<HccAppointment>().ToTable("HccAppointments").HasIndex(x => x.AppointmentCodeSys).IsUnique();
        modelBuilder.Entity<HccCareCar>().ToTable("HccCareCars").HasIndex(x => x.CareCarCodeSys).IsUnique();
        modelBuilder.Entity<HccCustomerReminder>().ToTable("HccCustomerReminders").HasIndex(x => x.CusReminderCodeSys).IsUnique();
        modelBuilder.Entity<HccNoShow>().ToTable("HccNoShows").HasIndex(x => x.NoShowCodeSys).IsUnique();
        modelBuilder.Entity<SerRoStatusHistory>().ToTable("SerRoStatusHistories").HasIndex(x => x.RONo).IsUnique();
        modelBuilder.Entity<HccComplaint>().ToTable("HccComplaints").HasIndex(x => x.ComplaintCodeSys).IsUnique();
        modelBuilder.Entity<EtTicket>().ToTable("EtTickets").HasIndex(x => x.TicketID).IsUnique();
        modelBuilder.Entity<CallCallback>().ToTable("CallCallbacks").HasIndex(x => x.CallBackId).IsUnique();
        modelBuilder.Entity<ZaloTemplate>().ToTable("ZaloTemplates").HasIndex(x => x.TemplateId).IsUnique();
        modelBuilder.Entity<CpnZaloCampaign>().ToTable("CpnZaloCampaigns").HasIndex(x => x.ZaloCpnCode).IsUnique();

        modelBuilder.Entity<SerRoStatusHistory>().Property(x => x.TotalAmount).HasPrecision(18, 2);
    }
}
