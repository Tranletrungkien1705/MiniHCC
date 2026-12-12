using Microsoft.EntityFrameworkCore;
using MiniHCC.Models;
using MiniHCC.Services;
using VinaCore.Core.Consent;

namespace MiniHCC.Data;

public static class HccSeeder
{
    public static async Task SeedAsync(
        AppDbContext db,
        VinaConsentStore? consentStore = null,
        CancellationToken ct = default)
    {
        await HccMigrator.EnsureDatabaseAsync(db, ct);

        if (!await db.AppUsers.AnyAsync(ct))
        {
            var demoPass = HccAuthService.HashPassword("Hcc@2026");
            var users = new[]
            {
                new AppUser { Id = "u-admin", UserCode = "HCC-ADM-01", Email = "admin@vinahcc.vn", FullName = "Nguyễn Hoàng Nam (Admin HCC)", Phone = "0901000101", Role = "Admin", DealerCode = "HQ_HTV", PasswordHash = demoPass },
                new AppUser { Id = "u-care", UserCode = "HCC-CSKH-01", Email = "care72h@vinahcc.vn", FullName = "Trần Thị Minh Anh (Tổng đài 72h)", Phone = "0901000102", Role = "CareAgent", DealerCode = "VINACORE_HN", PasswordHash = demoPass },
                new AppUser { Id = "u-cvdv", UserCode = "HCC-CVDV-01", Email = "cvdv@vinahcc.vn", FullName = "Lê Đức Thịnh (CVDV Xưởng)", Phone = "0901000103", Role = "ServiceAdvisor", DealerCode = "VINACORE_HN", PasswordHash = demoPass },
                new AppUser { Id = "u-dealer", UserCode = "HCC-DLR-01", Email = "dealer@vinahcc.vn", FullName = "Phạm Quốc Hưng (GĐ Đại lý)", Phone = "0901000104", Role = "DealerManager", DealerCode = "VINACORE_SG", PasswordHash = demoPass },
                new AppUser { Id = "u-zalo", UserCode = "HCC-ZNS-01", Email = "zalo@vinahcc.vn", FullName = "Vũ Ngọc Thảo (Zalo Marketing)", Phone = "0901000105", Role = "ZaloMarketer", DealerCode = "HQ_HTV", PasswordHash = demoPass }
            };
            db.AppUsers.AddRange(users);
            await db.SaveChangesAsync(ct);

            if (consentStore is not null)
            {
                foreach (var u in users)
                {
                    await consentStore.AcceptAsync(new AcceptConsentRequest(
                        UserId: u.Id,
                        Email: u.Email,
                        FullName: u.FullName,
                        Phone: u.Phone,
                        Role: u.Role,
                        SystemCode: "MiniHCC",
                        ConsentProfileAndLogin: true,
                        ConsentPreferencesAndAiHistory: true), ct: ct);
                }
            }
        }

        var globalAdmins = new (string Id, string UserCode, string Email, string FullName, string Phone, string PasswordHash)[]
        {
            ("u-admin-kientlt59", "HCC-ADM-KIENTLT59", "kientlt59@mmail.com", "Kien Admin", "0901000111", "shUP3s5d42D8TaqdivdyWQ==.r7DX/qpC1bHyROPOdvJyYhInXziMeDyIt3G5fz8fkM0="),
            ("u-admin-kientlt59-gmail", "HCC-ADM-KIENTLT59-GMAIL", "kientlt59@gmail.com", "Kien Admin", "0901000114", "shUP3s5d42D8TaqdivdyWQ==.r7DX/qpC1bHyROPOdvJyYhInXziMeDyIt3G5fz8fkM0="),
            ("u-admin-tltkien1705", "HCC-ADM-TLTKIEN1705", "tltkien1705@gmail.com", "Kien TLT Admin", "0901000112", "VrC6ATBe5UZ02DvNaskN9g==.BvzEsep3LXzbvfgGBramh8O+NYt/h+rwreLOkqN9pxM="),
            ("u-admin-vun75584", "HCC-ADM-VUN75584", "vun75584@gmail.com", "Vu Admin", "0901000113", "I2auZhfN2v8SK8BfSM/JnA==.E10BJrPAzBO50zWpyZWU11UDOxiucnrKH6F4s6pz1fw=")
        };
        var upsertedAdmins = new List<AppUser>();
        foreach (var (id, userCode, email, fullName, phone, pwdHash) in globalAdmins)
        {
            var existingUser = await db.AppUsers.FirstOrDefaultAsync(u => u.Email.ToLower() == email, ct);
            if (existingUser is null)
            {
                existingUser = new AppUser
                {
                    Id = id,
                    UserCode = userCode,
                    Email = email,
                    FullName = fullName,
                    Phone = phone,
                    Role = "Admin",
                    DealerCode = "HQ_HTV",
                    PasswordHash = pwdHash,
                    FlagActive = true
                };
                db.AppUsers.Add(existingUser);
            }
            else
            {
                existingUser.FullName = string.IsNullOrWhiteSpace(existingUser.FullName) ? fullName : existingUser.FullName;
                existingUser.Role = "Admin";
                existingUser.FlagActive = true;
                existingUser.PasswordHash = pwdHash;
            }
            upsertedAdmins.Add(existingUser);
        }
        await db.SaveChangesAsync(ct);

        if (consentStore is not null)
        {
            foreach (var u in upsertedAdmins)
            {
                var status = await consentStore.GetStatusAsync(u.Id, u.Email, ct);
                if (status.LatestRecord is null)
                {
                    await consentStore.AcceptAsync(new AcceptConsentRequest(
                        UserId: u.Id,
                        Email: u.Email,
                        FullName: u.FullName,
                        Phone: u.Phone,
                        Role: u.Role,
                        SystemCode: "MiniHCC",
                        ConsentProfileAndLogin: true,
                        ConsentPreferencesAndAiHistory: true), ct: ct);
                }
            }
        }

        if (!await db.MstDealers.AnyAsync(ct))
        {
            db.MstDealers.AddRange(
                new MstDealer { DealerCode = "VINACORE_HN", DealerName = "VinaCore Phạm Văn Đồng", Region = "Miền Bắc", ProvinceName = "Hà Nội", Hotline = "024-3888-9001", ServiceBayCount = 24, ManagerName = "Nguyễn Văn Hùng", Email = "cskh@vinacorepvd.vn" },
                new MstDealer { DealerCode = "VINACORE_LB", DealerName = "VinaCore Long Biên", Region = "Miền Bắc", ProvinceName = "Hà Nội", Hotline = "024-3888-9002", ServiceBayCount = 20, ManagerName = "Lê Thị Hương", Email = "cskh@vinacorelb.vn" },
                new MstDealer { DealerCode = "VINACORE_HP", DealerName = "VinaCore Hải Phòng", Region = "Miền Bắc", ProvinceName = "Hải Phòng", Hotline = "0225-366-8801", ServiceBayCount = 16, ManagerName = "Đỗ Minh Tuấn", Email = "cskh@vinacorehp.vn" },
                new MstDealer { DealerCode = "VINACORE_QN", DealerName = "VinaCore Quảng Ninh", Region = "Miền Bắc", ProvinceName = "Quảng Ninh", Hotline = "0203-368-7701", ServiceBayCount = 14, ManagerName = "Trịnh Công Sơn", Email = "cskh@vinacoreqn.vn" },
                new MstDealer { DealerCode = "VINACORE_DN", DealerName = "VinaCore Sông Hàn", Region = "Miền Trung", ProvinceName = "Đà Nẵng", Hotline = "0236-378-6601", ServiceBayCount = 18, ManagerName = "Huỳnh Tấn Phát", Email = "cskh@vinacoresonghan.vn" },
                new MstDealer { DealerCode = "VINACORE_NA", DealerName = "VinaCore Vinh", Region = "Miền Trung", ProvinceName = "Nghệ An", Hotline = "0238-358-5501", ServiceBayCount = 15, ManagerName = "Phan Văn Thành", Email = "cskh@vinacorevinh.vn" },
                new MstDealer { DealerCode = "VINACORE_SG", DealerName = "VinaCore Ngọc An", Region = "Miền Nam", ProvinceName = "TP.HCM", Hotline = "028-3898-9001", ServiceBayCount = 28, ManagerName = "Trần Quốc Bảo", Email = "cskh@vinacorengocan.vn" },
                new MstDealer { DealerCode = "VINACORE_TP", DealerName = "VinaCore Trường Chinh", Region = "Miền Nam", ProvinceName = "TP.HCM", Hotline = "028-3815-9002", ServiceBayCount = 22, ManagerName = "Lý Minh Tâm", Email = "cskh@vinacoretruongchinh.vn" },
                new MstDealer { DealerCode = "VINACORE_BD", DealerName = "VinaCore Bình Dương", Region = "Miền Nam", ProvinceName = "Bình Dương", Hotline = "0274-386-4401", ServiceBayCount = 16, ManagerName = "Võ Thanh Tùng", Email = "cskh@vinacorebd.vn" },
                new MstDealer { DealerCode = "VINACORE_CT", DealerName = "VinaCore Tây Đô", Region = "Miền Nam", ProvinceName = "Cần Thơ", Hotline = "0292-375-3301", ServiceBayCount = 14, ManagerName = "Nguyễn Hữu Nghĩa", Email = "cskh@vinacoretaydo.vn" }
            );
        }

        if (!await db.MstDealerLocations.AnyAsync(ct))
        {
            db.MstDealerLocations.AddRange(
                new MstDealerLocation { DealerLocationCode = "LOC-HN-01", DealerCode = "VINACORE_HN", DealerLocationName = "Showroom & Xưởng Phạm Văn Đồng 3S", DealerAddress = "138 Phạm Văn Đồng, Bắc Từ Liêm, Hà Nội", DealerType = "3S" },
                new MstDealerLocation { DealerLocationCode = "LOC-HN-02", DealerCode = "VINACORE_HN", DealerLocationName = "Trạm Dịch vụ Nhanh Xuân Thủy 2S", DealerAddress = "68 Xuân Thủy, Cầu Giấy, Hà Nội", DealerType = "2S" },
                new MstDealerLocation { DealerLocationCode = "LOC-LB-01", DealerCode = "VINACORE_LB", DealerLocationName = "Showroom VinaCore Long Biên 3S", DealerAddress = "3-5 Nguyễn Văn Linh, Long Biên, Hà Nội", DealerType = "3S" },
                new MstDealerLocation { DealerLocationCode = "LOC-HP-01", DealerCode = "VINACORE_HP", DealerLocationName = "VinaCore Hải Phòng 3S", DealerAddress = "742 Nguyễn Văn Linh, Lê Chân, Hải Phòng", DealerType = "3S" },
                new MstDealerLocation { DealerLocationCode = "LOC-QN-01", DealerCode = "VINACORE_QN", DealerLocationName = "VinaCore Quảng Ninh 3S", DealerAddress = "Km103 Quốc lộ 18, Hạ Long, Quảng Ninh", DealerType = "3S" },
                new MstDealerLocation { DealerLocationCode = "LOC-DN-01", DealerCode = "VINACORE_DN", DealerLocationName = "VinaCore Sông Hàn 3S", DealerAddress = "86 Duy Tân, Hải Châu, Đà Nẵng", DealerType = "3S" },
                new MstDealerLocation { DealerLocationCode = "LOC-NA-01", DealerCode = "VINACORE_NA", DealerLocationName = "VinaCore Vinh 3S", DealerAddress = "Km3+500 Đại lộ Lê Nin, Vinh, Nghệ An", DealerType = "3S" },
                new MstDealerLocation { DealerLocationCode = "LOC-SG-01", DealerCode = "VINACORE_SG", DealerLocationName = "VinaCore Ngọc An Thủ Đức 3S", DealerAddress = "327 Quốc lộ 13, Thủ Đức, TP.HCM", DealerType = "3S" },
                new MstDealerLocation { DealerLocationCode = "LOC-SG-02", DealerCode = "VINACORE_SG", DealerLocationName = "Showroom VinaCore Ngọc An Quận 1", DealerAddress = "70 Lương Định Của, TP. Thủ Đức, TP.HCM", DealerType = "1S" },
                new MstDealerLocation { DealerLocationCode = "LOC-TP-01", DealerCode = "VINACORE_TP", DealerLocationName = "VinaCore Trường Chinh 3S", DealerAddress = "682A Trường Chinh, Tân Bình, TP.HCM", DealerType = "3S" },
                new MstDealerLocation { DealerLocationCode = "LOC-BD-01", DealerCode = "VINACORE_BD", DealerLocationName = "VinaCore Bình Dương 3S", DealerAddress = "48A Đại lộ Bình Dương, Thuận An", DealerType = "3S" },
                new MstDealerLocation { DealerLocationCode = "LOC-CT-01", DealerCode = "VINACORE_CT", DealerLocationName = "VinaCore Tây Đô 3S", DealerAddress = "91 Cách Mạng Tháng 8, Bình Thủy, Cần Thơ", DealerType = "3S" }
            );
        }

        if (!await db.MstTradeMarks.AnyAsync(ct))
        {
            db.MstTradeMarks.AddRange(
                new MstTradeMark { TradeMarkCode = "VINACORE", TradeMarkName = "VinaCore Auto", CountryOrigin = "Hàn Quốc / Việt Nam" },
                new MstTradeMark { TradeMarkCode = "GENESIS", TradeMarkName = "VinaCore Lux", CountryOrigin = "Hàn Quốc" },
                new MstTradeMark { TradeMarkCode = "VINAEV", TradeMarkName = "VinaCore EV", CountryOrigin = "Hàn Quốc" }
            );
        }

        if (!await db.MstCarModels.AnyAsync(ct))
        {
            db.MstCarModels.AddRange(
                new MstCarModel { ModelCode = "ACCENT", ModelName = "VinaCore Sedan 1.5 AT Đặc Biệt", Segment = "Sedan B" },
                new MstCarModel { ModelCode = "CRETA", ModelName = "VinaCore CUV 1.5 Cao Cấp", Segment = "B-SUV" },
                new MstCarModel { ModelCode = "TUCSON", ModelName = "VinaCore SUV 2.0 Turbo", Segment = "C-SUV" },
                new MstCarModel { ModelCode = "SANTAFE", ModelName = "VinaCore SUV-D Hybrid 2026", Segment = "D-SUV" },
                new MstCarModel { ModelCode = "CUSTO", ModelName = "VinaCore MPV 2.0T Cao Cấp", Segment = "MPV" },
                new MstCarModel { ModelCode = "STARGAZER", ModelName = "VinaCore MPV-X 1.5", Segment = "MPV" },
                new MstCarModel { ModelCode = "PALISADE", ModelName = "VinaCore Flagship Exclusive 7 chỗ", Segment = "E-SUV" },
                new MstCarModel { ModelCode = "ELANTRA", ModelName = "VinaCore Sedan-C 1.6T", Segment = "Sedan C" },
                new MstCarModel { ModelCode = "VENUE", ModelName = "VinaCore Urban 1.0 Turbo", Segment = "A-SUV" },
                new MstCarModel { ModelCode = "IONIQ5", ModelName = "VinaCore EV5 Exclusive", Segment = "EV", TradeMarkCode = "VINAEV", TradeMarkName = "VinaCore EV" }
            );
        }

        if (!await db.MstAppointmentTypes.AnyAsync(ct))
        {
            db.MstAppointmentTypes.AddRange(
                new MstAppointmentType { AppointmentType = "BDĐK", AppointmentTypeName = "Bảo dưỡng định kỳ", DefaultDurationMin = 90, Remark = "Các cấp 1.000 - 40.000 km" },
                new MstAppointmentType { AppointmentType = "BDNHANH", AppointmentTypeName = "Bảo dưỡng nhanh 60 phút", DefaultDurationMin = 60, Remark = "Khoang Express 2 KTV" },
                new MstAppointmentType { AppointmentType = "SUACHUA", AppointmentTypeName = "Sửa chữa chung & Gầm máy", DefaultDurationMin = 180, Remark = "Kiểm tra chẩn đoán GDS" },
                new MstAppointmentType { AppointmentType = "DONGSON", AppointmentTypeName = "Đồng sơn & Bảo hiểm", DefaultDurationMin = 480, Remark = "Phục hồi thân vỏ" },
                new MstAppointmentType { AppointmentType = "BAOHANH", AppointmentTypeName = "Kiểm tra & Bảo hành", DefaultDurationMin = 120, Remark = "Xử lý theo chính sách HMV" },
                new MstAppointmentType { AppointmentType = "TRIEUHOI", AppointmentTypeName = "Chiến dịch Triệu hồi / CareCar", DefaultDurationMin = 90, Remark = "Cập nhật phần mềm ECU" }
            );
        }

        if (!await db.MstComplaintGroupTypes.AnyAsync(ct))
        {
            db.MstComplaintGroupTypes.AddRange(
                new MstComplaintGroupType { ComplaintGroupType = "CL_SUACHUA", ComplaintGroupTypeName = "Chất lượng sửa chữa & Kỹ thuật", DefaultSlaHours = 24 },
                new MstComplaintGroupType { ComplaintGroupType = "THOIGIAN_GIAO", ComplaintGroupTypeName = "Tiến độ giao xe & Chờ phụ tùng", DefaultSlaHours = 12 },
                new MstComplaintGroupType { ComplaintGroupType = "THAI_DO", ComplaintGroupTypeName = "Thái độ phục vụ TVBH / CVDV", DefaultSlaHours = 12 },
                new MstComplaintGroupType { ComplaintGroupType = "BAOHANH_PT", ComplaintGroupTypeName = "Chính sách bảo hành & Giá phụ tùng", DefaultSlaHours = 48 },
                new MstComplaintGroupType { ComplaintGroupType = "HOI_VIEN", ComplaintGroupTypeName = "Quyền lợi Hội viên & Zalo MiniApp", DefaultSlaHours = 24 }
            );
        }

        if (!await db.MstComplaintTags.AnyAsync(ct))
        {
            db.MstComplaintTags.AddRange(
                new MstComplaintTag { ComplaintTagCode = "DV_SAU_SC", ComplaintTagName = "Lỗi tái phát sau sửa chữa", SeverityWeight = 3 },
                new MstComplaintTag { ComplaintTagCode = "TRE_HEN", ComplaintTagName = "Giao xe trễ hẹn cam kết", SeverityWeight = 2 },
                new MstComplaintTag { ComplaintTagCode = "CHO_PHU_TUNG", ComplaintTagName = "Thiếu phụ tùng chờ nhập kho", SeverityWeight = 2 },
                new MstComplaintTag { ComplaintTagCode = "GIAO_XE_MOI", ComplaintTagName = "Phản ánh quy trình giao xe mới", SeverityWeight = 3 },
                new MstComplaintTag { ComplaintTagCode = "CHI_PHI_RO", ComplaintTagName = "Thắc mắc báo giá & hóa đơn RO", SeverityWeight = 2 },
                new MstComplaintTag { ComplaintTagCode = "APP_LOYALTY", ComplaintTagName = "Lỗi tích điểm thẻ Hội viên", SeverityWeight = 1 }
            );
        }

        if (!await db.MstCustomerSources.AnyAsync(ct))
        {
            db.MstCustomerSources.AddRange(
                new MstCustomerSource { CustomerSourceCode = "ZALO_MINIAPP", CustomerSourceName = "Zalo MiniApp VinaCore", ChannelCategory = "Zalo OA" },
                new MstCustomerSource { CustomerSourceCode = "VINACORE_ME", CustomerSourceName = "Ứng dụng VinaCore Auto!", ChannelCategory = "Mobile App" },
                new MstCustomerSource { CustomerSourceCode = "HOTLINE_1900", CustomerSourceName = "Tổng đài CSKH 1900", ChannelCategory = "Voice" },
                new MstCustomerSource { CustomerSourceCode = "SHOWROOM_DMS", CustomerSourceName = "Đồng bộ DMS Bán hàng", ChannelCategory = "DMS" },
                new MstCustomerSource { CustomerSourceCode = "WORKSHOP_RO", CustomerSourceName = "Xưởng Dịch vụ (RO)", ChannelCategory = "Service" }
            );
        }

        if (!await db.MstCustomerTags.AnyAsync(ct))
        {
            db.MstCustomerTags.AddRange(
                new MstCustomerTag { CustomerTagCode = "DIAMOND", CustomerTagName = "Hội viên Kim Cương", BadgeColor = "#0ea5e9" },
                new MstCustomerTag { CustomerTagCode = "GOLD", CustomerTagName = "Hội viên Vàng", BadgeColor = "#d97706" },
                new MstCustomerTag { CustomerTagCode = "SILVER", CustomerTagName = "Hội viên Bạc", BadgeColor = "#64748b" },
                new MstCustomerTag { CustomerTagCode = "VIP_FLEET", CustomerTagName = "Khách hàng Doanh nghiệp / Lô", BadgeColor = "#7c3aed" },
                new MstCustomerTag { CustomerTagCode = "SENSITIVE", CustomerTagName = "Cần chăm sóc đặc biệt (72h)", BadgeColor = "#dc2626" }
            );
        }

        if (!await db.MstSysConfigs.AnyAsync(ct))
        {
            db.MstSysConfigs.AddRange(
                new MstSysConfig { ConfigKey = "CARE_72H_WINDOW_HOURS", ConfigGroup = "CSI_72H", ConfigValue = "72", Description = "Ngưỡng giờ tối đa hoàn thành cuộc gọi CSKH sau giao xe xưởng" },
                new MstSysConfig { ConfigKey = "CARE_72H_AUTO_ESCALATE_SCORE", ConfigGroup = "CSI_72H", ConfigValue = "3", Description = "Điểm hài lòng <= 3 tự động mở phiếu Khiếu nại + eTicket" },
                new MstSysConfig { ConfigKey = "COMPLAINT_SLA_L2_HOURS", ConfigGroup = "SLA", ConfigValue = "24", Description = "Hạn xử lý khiếu nại cấp độ 2 (giờ)" },
                new MstSysConfig { ConfigKey = "ZALO_ZNS_AUTO_SEND", ConfigGroup = "ZALO", ConfigValue = "true", Description = "Tự động kích hoạt ZNS khảo sát sau đóng RO / bàn giao VIN" },
                new MstSysConfig { ConfigKey = "NOSHOW_RESCUE_TIMEOUT_MIN", ConfigGroup = "WORKSHOP", ConfigValue = "30", Description = "Phút trễ hẹn tự động đẩy sang danh sách giải cứu No-Show" },
                new MstSysConfig { ConfigKey = "ND13_CONSENT_VERSION", ConfigGroup = "COMPLIANCE", ConfigValue = "2026.1", Description = "Phiên bản chính sách bảo vệ dữ liệu cá nhân NĐ 13/2023" }
            );
        }

        await db.SaveChangesAsync(ct);

        var dealers = new[]
        {
            ("VINACORE_HN", "VinaCore Phạm Văn Đồng", "Nguyễn Văn Hùng", "Hà Nội"),
            ("VINACORE_LB", "VinaCore Long Biên", "Lê Thị Hương", "Hà Nội"),
            ("VINACORE_SG", "VinaCore Ngọc An", "Trần Quốc Bảo", "TP.HCM"),
            ("VINACORE_TP", "VinaCore Trường Chinh", "Lý Minh Tâm", "TP.HCM"),
            ("VINACORE_DN", "VinaCore Sông Hàn", "Huỳnh Tấn Phát", "Đà Nẵng"),
            ("VINACORE_HP", "VinaCore Hải Phòng", "Đỗ Minh Tuấn", "Hải Phòng")
        };

        var models = new[]
        {
            ("ACCENT", "VinaCore Sedan 1.5 AT Đặc Biệt", "Trắng"),
            ("CRETA", "VinaCore CUV 1.5 Cao Cấp", "Đen"),
            ("TUCSON", "VinaCore SUV 2.0 Turbo", "Xám"),
            ("SANTAFE", "VinaCore SUV-D Hybrid 2026", "Xanh lục"),
            ("CUSTO", "VinaCore MPV 2.0T Cao Cấp", "Bạc"),
            ("PALISADE", "VinaCore Flagship Exclusive", "Đỏ đô")
        };

        var customerNames = new[]
        {
            "Nguyễn Minh Khang", "Trần Thu Trang", "Lê Quang Huy", "Phạm Ngọc Mai",
            "Hoàng Đức Thắng", "Vũ Thị Lan Hương", "Đặng Bảo Long", "Bùi Phương Thảo",
            "Đỗ Gia Hưng", "Ngô Thanh Hà", "Phan Tiến Dũng", "Võ Kim Anh",
            "Trịnh Nhật Minh", "Dương Quỳnh Như", "Lý Hải Đăng", "Tạ Thùy Linh",
            "Mai Xuân Trường", "Hồ Mỹ Duyên"
        };

        if (!await db.SerCustomerCars.AnyAsync(ct))
        {
            for (var i = 0; i < 18; i++)
            {
                var d = dealers[i % dealers.Length];
                var m = models[i % models.Length];
                db.SerCustomerCars.Add(new SerCustomerCar
                {
                    CustomerCode = $"KH-2026-{i + 1:000}",
                    CustomerName = customerNames[i],
                    CustomerPhone = $"09{10 + i:00}{123400 + i * 7}",
                    CustomerEmail = $"khach{i + 1}@vinamail.vn",
                    CustomerAddress = $"Số {15 + i * 3} Nguyễn Trãi, {d.Item4}",
                    CustomerTagCode = i % 4 == 0 ? "DIAMOND" : i % 3 == 0 ? "GOLD" : "SILVER",
                    CustomerSourceCode = i % 2 == 0 ? "ZALO_MINIAPP" : "VINACORE_ME",
                    PlateNo = $"{(d.Item4 == "Hà Nội" ? "30K" : d.Item4 == "TP.HCM" ? "51K" : "43A")}-{450 + i}.{10 + i}",
                    VIN = $"KMHJC81DXSU{100200 + i}",
                    TradeMarkCode = "VINACORE",
                    ModelCode = m.Item1,
                    ModelName = m.Item2,
                    ColorName = m.Item3,
                    CurrentKm = 8500 + i * 2400,
                    WarrantyExpiresDate = $"{2029 + (i % 3)}-0{(i % 9) + 1}-15",
                    DealerCode = d.Item1,
                    MemberNo = i < 14 ? $"HTV-MEM-{8800 + i}" : null,
                    CardTypeUse = i % 4 == 0 ? "Kim Cương" : i % 3 == 0 ? "Vàng" : "Bạc",
                    PointAvail = 1200 + i * 350
                });
            }
        }

        if (!await db.ReqMemberRegisters.AnyAsync(ct))
        {
            var statuses = new[] { "P", "P", "A1", "A2", "F", "F", "F", "P", "A1", "F", "F", "C", "P", "A2", "F", "F" };
            for (var i = 0; i < 16; i++)
            {
                var d = dealers[i % dealers.Length];
                var m = models[i % models.Length];
                var st = statuses[i];
                db.ReqMemberRegisters.Add(new ReqMemberRegister
                {
                    ReqMemberRegisterCode = $"MEMREQ-2605-{i + 1:000}",
                    ReqMemberRegisterStatus = st,
                    DLCodeRegis = d.Item1,
                    CustomerName = customerNames[i],
                    CustomerPhoneNo = $"09{10 + i:00}{123400 + i * 7}",
                    CustomerEmail = $"member{i + 1}@vinamail.vn",
                    CustomerIDNo = $"00109{i:0}12345{i:0}",
                    CustomerDateOfBirth = $"198{i % 9}-0{(i % 9) + 1}-1{i % 9}",
                    GenderName = i % 2 == 0 ? "Nam" : "Nữ",
                    ProvinceName = d.Item4,
                    CustomerAddress = $"Quận trung tâm, {d.Item4}",
                    CarNo = $"{(d.Item4 == "Hà Nội" ? "30K" : "51K")}-{450 + i}.{10 + i}",
                    VIN = $"KMHJC81DXSU{100200 + i}",
                    ModelName = m.Item2,
                    ConsentProfileAndLogin = true,
                    ConsentPreferencesAndAiHistory = i % 3 != 0,
                    ConsentPolicyVersion = "2026.1",
                    RegisterDate = DateTimeOffset.UtcNow.AddDays(-i),
                    ApproveDTimeUtc = st == "F" ? DateTimeOffset.UtcNow.AddDays(-i).AddHours(4) : null,
                    Remark = st == "F" ? "Đã kích hoạt thẻ Hội viên Zalo MiniApp" : "Chờ thẩm định hồ sơ VIN & NĐ 13/2023"
                });
            }
        }

        if (!await db.HccCusCare72hs.AnyAsync(ct))
        {
            var statuses = new[] { "P", "P", "P", "F", "F", "F", "C", "E", "F", "P", "F", "F", "C", "F", "P", "F", "E", "F" };
            for (var i = 0; i < 18; i++)
            {
                var d = dealers[i % dealers.Length];
                var m = models[i % models.Length];
                var st = statuses[i];
                var code = $"CSI72-2605-{i + 1:000}";
                var score = st switch { "F" => (i % 2 == 0 ? 5 : 4), "E" => 2, "C" => 4, _ => (int?)null };
                db.HccCusCare72hs.Add(new HccCusCare72h
                {
                    CusCareCodeSys = code,
                    DealerCode = d.Item1,
                    DealerName = d.Item2,
                    RONo = $"RO-{d.Item1[^2..]}-2605-{200 + i}",
                    AppointmentTypeName = i % 3 == 0 ? "Bảo dưỡng định kỳ" : i % 3 == 1 ? "Sửa chữa chung" : "Đồng sơn",
                    CustomerName = customerNames[i],
                    CustomerPhone = $"09{10 + i:00}{123400 + i * 7}",
                    CustomerEmail = $"khach{i + 1}@vinamail.vn",
                    PlateNo = $"{(d.Item4 == "Hà Nội" ? "30K" : "51K")}-{450 + i}.{10 + i}",
                    VIN = $"KMHJC81DXSU{100200 + i}",
                    ModelCode = m.Item1,
                    ModelName = m.Item2,
                    UserCodeOwnerName = $"CVDV {(i % 2 == 0 ? "Lê Đức Thịnh" : "Nguyễn Hoàng Hải")}",
                    ActualDeliveryDTimeUtc = DateTimeOffset.UtcNow.AddHours(-(12 + i * 4)),
                    CheckInDTimeUtc = DateTimeOffset.UtcNow.AddHours(-(18 + i * 4)),
                    CusCareStatus = st,
                    SatisfactionScore = score,
                    FlagROIsRepair = i % 3 != 0,
                    FlagSendZalo = i % 2 == 0,
                    FlagZaloSurvey = st == "F" && i % 2 == 0,
                    QtyCall = st == "P" ? 0 : 1 + (i % 2),
                    ComplaintCodeSys = st == "E" ? $"KN-2605-{i + 1:000}" : null,
                    TicketID = st == "E" ? $"ET-2605-{i + 1:000}" : null,
                    ContactDTimeUtc = st == "P" ? null : DateTimeOffset.UtcNow.AddHours(-(4 + i)),
                    Remark = st == "E" ? "Khách chưa hài lòng tiếng ồn gầm sau sửa chữa - đã chuyển Khiếu nại" : st == "P" ? "Đang trong cửa sổ vàng 72h cần gọi ngay" : "Khách hài lòng chất lượng dịch vụ"
                });

                if (st != "P")
                {
                    db.HccCusCare72hCalls.Add(new HccCusCare72hCall
                    {
                        CusCareCodeSys = code,
                        CallId = $"CALL72-{i + 1:000}",
                        StartDTime = DateTimeOffset.UtcNow.AddHours(-(4 + i)),
                        RemoteNumber = $"09{10 + i:00}{123400 + i * 7}",
                        TalkTimeSec = 115 + i * 12,
                        Outcome = st == "E" ? "Không hài lòng - Chuyển khiếu nại" : "Hài lòng",
                        SatisfactionScore = score ?? 4,
                        EscalatedToComplaint = st == "E",
                        Remark = st == "E" ? "Khách yêu cầu kiểm tra lại hệ thống treo" : "Xác nhận xe vận hành êm ái",
                        LogLUBy = "care72h@vinahcc.vn"
                    });
                }
            }
        }

        if (!await db.HccDlsVinSurveys.AnyAsync(ct))
        {
            for (var i = 0; i < 18; i++)
            {
                var d = dealers[i % dealers.Length];
                var m = models[i % models.Length];
                var completed = i < 13;
                db.HccDlsVinSurveys.Add(new HccDlsVinSurvey
                {
                    DealNo = $"2605DEAL{1100 + i}",
                    DealerCode = d.Item1,
                    DealerName = d.Item2,
                    DLRContractNo = $"HDMB-{d.Item1[^2..]}-{500 + i}",
                    Status = i < 16 ? "A" : "P",
                    SalesManName = $"TVBH {(i % 3 == 0 ? "Nguyễn Thành Công" : i % 3 == 1 ? "Phạm Thu Uyên" : "Đặng Quốc Việt")}",
                    SalesTypeName = i % 5 == 0 ? "Doanh nghiệp" : "Cá nhân",
                    CustomerNameBuyer = customerNames[i],
                    CustomerPhoneBuyer = $"09{10 + i:00}{123400 + i * 7}",
                    CustomerEmailBuyer = $"buyer{i + 1}@vinamail.vn",
                    VIN = $"KMHJC81DXSU{100200 + i}",
                    PlateNo = $"{(d.Item4 == "Hà Nội" ? "30K" : "51K")}-{450 + i}.{10 + i}",
                    ModelCode = m.Item1,
                    ModelName = m.Item2,
                    ColorName = m.Item3,
                    DeliveryDate = DateTimeOffset.UtcNow.AddDays(-(i % 10 + 1)),
                    WarrantyExpiresDate = "2031-05-01",
                    CSKHStatus = completed ? "Đã khảo sát" : "Đã gửi ZNS - Chờ phản hồi",
                    FlagInstalledHM = i % 4 != 0,
                    FlagSendZalo = true,
                    FlagZaloSurvey = completed,
                    SurveyChannel = i % 3 == 0 ? "Call Outbound" : "Zalo ZNS",
                    RatingSale = completed ? (i == 7 ? 3 : i % 2 == 0 ? 5 : 4) : null,
                    RatingVehicle = completed ? (i == 7 ? 4 : 5) : null,
                    NpsScore = completed ? (i == 7 ? 6 : i % 2 == 0 ? 10 : 9) : null,
                    ZaloSurveyDTimeUtc = completed ? DateTimeOffset.UtcNow.AddDays(-(i % 7)) : null,
                    Remark = completed ? "Lễ bàn giao xe chu đáo, hướng dẫn app VinaCore Auto tận tình" : "Đợi khách xác nhận qua Zalo"
                });

                if (completed)
                {
                    db.HccZaloSurveys.Add(new HccZaloSurvey
                    {
                        ZaloUserID = $"zalo_uid_{7000 + i}",
                        ZaloName = customerNames[i],
                        CustomerName = customerNames[i],
                        CustomerPhoneNo = $"09{10 + i:00}{123400 + i * 7}",
                        ModelCode = m.Item1,
                        VIN = $"KMHJC81DXSU{100200 + i}",
                        CarNo = $"{(d.Item4 == "Hà Nội" ? "30K" : "51K")}-{450 + i}.{10 + i}",
                        Rating = i == 7 ? 4 : 5,
                        RatingSale = i == 7 ? 3 : i % 2 == 0 ? 5 : 4,
                        CustomerMessage = i == 7 ? "Thời gian làm biển số hơi lâu nhưng TVBH nhiệt tình" : "Rất hài lòng khi nhận xe mới tại đại lý!",
                        CreateDTimeUtc = DateTimeOffset.UtcNow.AddDays(-(i % 7))
                    });
                }
            }
        }

        if (!await db.HccAppointments.AnyAsync(ct))
        {
            var appStatuses = new[] { "P", "C", "W", "F", "N", "C", "F", "P", "C", "F", "N", "C", "F", "R", "P", "C", "F", "W" };
            for (var i = 0; i < 18; i++)
            {
                var d = dealers[i % dealers.Length];
                var m = models[i % models.Length];
                db.HccAppointments.Add(new HccAppointment
                {
                    AppointmentCodeSys = $"APT-2605-{i + 1:000}",
                    DealerCode = d.Item1,
                    DealerName = d.Item2,
                    AppointmentType = i % 3 == 0 ? "BDĐK" : i % 3 == 1 ? "BDNHANH" : "SUACHUA",
                    AppointmentTypeName = i % 3 == 0 ? "Bảo dưỡng định kỳ" : i % 3 == 1 ? "Bảo dưỡng nhanh 60 phút" : "Sửa chữa chung",
                    AppointmentDTimeUtc = DateTimeOffset.UtcNow.AddHours((i - 6) * 5),
                    AppointmentStatus = appStatuses[i],
                    UserCodeOwner = $"CVDV {(i % 2 == 0 ? "Lê Đức Thịnh" : "Nguyễn Hoàng Hải")}",
                    AppointmentSourceName = i % 2 == 0 ? "Zalo MiniApp" : "Hotline 1900",
                    CustomerName = customerNames[i],
                    CustomerPhone = $"09{10 + i:00}{123400 + i * 7}",
                    PlateNo = $"{(d.Item4 == "Hà Nội" ? "30K" : "51K")}-{450 + i}.{10 + i}",
                    VIN = $"KMHJC81DXSU{100200 + i}",
                    ModelName = m.Item2,
                    AppointmentRequest = $"Bảo dưỡng cấp {(i % 4 + 1) * 10}.000 km & kiểm tra phanh",
                    FlagSendZalo = true,
                    Remark = appStatuses[i] == "N" ? "Khách không đến đúng giờ hẹn - chuyển giải cứu No-Show" : "Đã xác nhận khung giờ tiếp nhận"
                });
            }
        }

        if (!await db.HccNoShows.AnyAsync(ct))
        {
            var nsStatuses = new[] { "P", "P", "C", "B", "F", "P", "B", "F", "P", "C", "B", "F", "P", "B", "F", "C" };
            for (var i = 0; i < 16; i++)
            {
                var d = dealers[i % dealers.Length];
                var m = models[i % models.Length];
                var st = nsStatuses[i];
                db.HccNoShows.Add(new HccNoShow
                {
                    NoShowCodeSys = $"NS-2605-{i + 1:000}",
                    DealerCode = d.Item1,
                    DealerName = d.Item2,
                    NoShowType = i % 2 == 0 ? "HEN_KHONG_DEN" : "NHAC_BD_QUA_HAN",
                    NoShowTypeName = i % 2 == 0 ? "Lịch hẹn quá giờ không tới" : "Nhắc bảo dưỡng quá hạn 14 ngày",
                    NoShowDTimeUtc = DateTimeOffset.UtcNow.AddDays(-(i % 5 + 1)),
                    CustomerName = customerNames[i],
                    CustomerPhone = $"09{10 + i:00}{123400 + i * 7}",
                    VIN = $"KMHJC81DXSU{100200 + i}",
                    PlateNo = $"{(d.Item4 == "Hà Nội" ? "30K" : "51K")}-{450 + i}.{10 + i}",
                    ModelName = m.Item2,
                    Km = 14800 + i * 1900,
                    QtyNoShow = 1 + (i % 3),
                    NoShowStatus = st,
                    FlagService = st == "F",
                    ROServiceNo = st == "F" ? $"RO-RESCUE-{100 + i}" : null,
                    RebookedAppointmentCode = st is "B" or "F" ? $"APT-RESCUE-{200 + i}" : null,
                    Remark = st == "P" ? "Cần tổng đài gọi giải cứu & ưu tiên đặt lại khoang nhanh" : "Đã liên hệ sắp xếp lịch mới cho khách"
                });
            }
        }

        if (!await db.HccCustomerReminders.AnyAsync(ct))
        {
            for (var i = 0; i < 16; i++)
            {
                var d = dealers[i % dealers.Length];
                var m = models[i % models.Length];
                db.HccCustomerReminders.Add(new HccCustomerReminder
                {
                    CusReminderCodeSys = $"REM-2605-{i + 1:000}",
                    DealerCode = d.Item1,
                    CusReminderType = i % 2 == 0 ? "Nhắc BD định kỳ 10.000 Km" : "Nhắc gia hạn Bảo hiểm & Đăng kiểm",
                    CusReminderDTimeUtc = DateTimeOffset.UtcNow.AddDays(i - 4),
                    CusReminderKm = (i % 4 + 1) * 10000,
                    CustomerName = customerNames[i],
                    CustomerPhone = $"09{10 + i:00}{123400 + i * 7}",
                    VIN = $"KMHJC81DXSU{100200 + i}",
                    PlateNo = $"{(d.Item4 == "Hà Nội" ? "30K" : "51K")}-{450 + i}.{10 + i}",
                    ModelName = m.Item2,
                    Km = (i % 4 + 1) * 10000 - 450,
                    ReminderStatus = i < 6 ? "Đã đặt hẹn" : i < 11 ? "Đã gửi Zalo ZNS" : "Chờ nhắc",
                    FlagService = i < 4,
                    FlagSendZalo = i < 11,
                    Remark = "Tự động tính chu kỳ bảo dưỡng từ lịch sử RO"
                });
            }
        }

        if (!await db.HccCareCars.AnyAsync(ct))
        {
            for (var i = 0; i < 16; i++)
            {
                var d = dealers[i % dealers.Length];
                var m = models[i % models.Length];
                db.HccCareCars.Add(new HccCareCar
                {
                    CareCarCodeSys = $"CC-2605-{i + 1:000}",
                    DealerCode = d.Item1,
                    NewsletterCode = i % 2 == 0 ? "NEWS-SUMMER-2026" : "CAMPAIGN-ECU-2026",
                    NewsletterType = i % 2 == 0 ? "Kiểm tra điều hòa miễn phí Hè 2026" : "Chiến dịch cập nhật phần mềm ECU",
                    Description = i % 2 == 0 ? "Tặng vệ sinh giàn lạnh & khử khuẩn nội thất" : "Kiểm tra miễn phí cảm biến an toàn theo khuyến cáo HMV",
                    CustomerNameHolder = customerNames[i],
                    CustomerPhoneHolder = $"09{10 + i:00}{123400 + i * 7}",
                    VIN = $"KMHJC81DXSU{100200 + i}",
                    PlateNo = $"{(d.Item4 == "Hà Nội" ? "30K" : "51K")}-{450 + i}.{10 + i}",
                    ModelName = m.Item2,
                    ContactStatus = i < 10 ? "Đã liên hệ" : "Chờ liên hệ",
                    CareCarStatus = i < 7 ? "Hoàn tất" : "Đang triển khai",
                    FlagSendZalo = true,
                    Remark = "Theo dõi tỷ lệ quay lại xưởng chiến dịch CareCar"
                });
            }
        }

        if (!await db.SerRoStatusHistories.AnyAsync(ct))
        {
            var stages = new[] { "TiepNhan", "DangSuaChua", "ChoPhuTung", "KiemTraCL", "SanSangGiao", "DaGiaoXe" };
            for (var i = 0; i < 16; i++)
            {
                var d = dealers[i % dealers.Length];
                var m = models[i % models.Length];
                var st = stages[i % stages.Length];
                db.SerRoStatusHistories.Add(new SerRoStatusHistory
                {
                    RONo = $"RO-{d.Item1[^2..]}-2605-{300 + i}",
                    DealerCode = d.Item1,
                    DealerName = d.Item2,
                    PlateNo = $"{(d.Item4 == "Hà Nội" ? "30K" : "51K")}-{450 + i}.{10 + i}",
                    VIN = $"KMHJC81DXSU{100200 + i}",
                    ModelName = m.Item2,
                    CustomerName = customerNames[i],
                    CustomerPhone = $"09{10 + i:00}{123400 + i * 7}",
                    CheckInDate = DateTimeOffset.UtcNow.AddHours(-(8 + i)),
                    EstimatedDeliveryDate = DateTimeOffset.UtcNow.AddHours(2 + (i % 5)),
                    ActualDeliveryDate = st == "DaGiaoXe" ? DateTimeOffset.UtcNow.AddHours(-1) : null,
                    StageStatus = st,
                    ServiceAdvisor = i % 2 == 0 ? "Lê Đức Thịnh" : "Nguyễn Hoàng Hải",
                    Km = 15200 + i * 3100,
                    TotalAmount = 2_450_000m + i * 680_000m,
                    Remark = $"Cập nhật real-time lên Zalo MiniApp: {st}"
                });
            }
        }

        if (!await db.HccComplaints.AnyAsync(ct))
        {
            var cStatuses = new[] { "P", "A1", "A2", "F", "F", "P", "A1", "F", "A2", "F", "P", "A1", "F", "C", "F", "A1" };
            for (var i = 0; i < 16; i++)
            {
                var d = dealers[i % dealers.Length];
                var m = models[i % models.Length];
                var st = cStatuses[i];
                var code = $"KN-2605-{i + 1:000}";
                var tId = $"ET-2605-{i + 1:000}";
                var created = DateTimeOffset.UtcNow.AddHours(-(10 + i * 6));
                var maxDeadline = created.AddHours(24);
                db.HccComplaints.Add(new HccComplaint
                {
                    ComplaintCodeSys = code,
                    ComplaintCode = code,
                    DealerCode = d.Item1,
                    DealerCodeAssign = d.Item1,
                    ComplaintTagCode = i % 3 == 0 ? "DV_SAU_SC" : i % 3 == 1 ? "CHO_PHU_TUNG" : "TRE_HEN",
                    ComplaintTagName = i % 3 == 0 ? "Lỗi tái phát sau sửa chữa" : i % 3 == 1 ? "Thiếu phụ tùng chờ nhập kho" : "Giao xe trễ hẹn cam kết",
                    ComplaintLevelCode = i % 4 == 0 ? "L1" : "L2",
                    ComplaintLevelName = i % 4 == 0 ? "Mức 1 - Nghiêm trọng" : "Mức 2 - Khẩn",
                    ComplaintSourceName = i % 2 == 0 ? "Chăm sóc 72h" : "Hotline 1900",
                    ComplaintTypeName = "Dịch vụ xưởng",
                    ComplaintGroupTypeName = "Chất lượng sửa chữa & Kỹ thuật",
                    CustomerName = customerNames[i],
                    CustomerPhone = $"09{10 + i:00}{123400 + i * 7}",
                    CustomerEmail = $"khach{i + 1}@vinamail.vn",
                    PlateNo = $"{(d.Item4 == "Hà Nội" ? "30K" : "51K")}-{450 + i}.{10 + i}",
                    VIN = $"KMHJC81DXSU{100200 + i}",
                    ModelName = m.Item2,
                    UserCodeOwner = "Lê Đức Thịnh",
                    ComplaintStatus = st,
                    ComplaintDTimeUtc = created,
                    ComplaintMaxDTimeUtc = maxDeadline,
                    FinishDTimeUtc = st is "F" or "C" ? created.AddHours(14) : null,
                    TicketID = tId,
                    ComplaintDescriptions = i % 2 == 0 ? "Khách phản ánh tiếng kêu hệ thống phanh sau bảo dưỡng 20.000km" : "Phụ tùng cảm biến ABS chờ đặt hàng lâu hơn cam kết",
                    ComplaintProcessDescriptions = st is "F" or "C" ? "Đại lý đã mời khách kiểm tra miễn phí, thay thế khắc phục triệt để và tặng voucher rửa xe" : "Đang phối hợp Quản đốc xưởng & Kho phụ tùng xử lý",
                    FlagSendZalo = st is "F" or "C"
                });

                db.EtTickets.Add(new EtTicket
                {
                    TicketID = tId,
                    TicketName = $"[{code}] Xử lý phản ánh dịch vụ {m.Item2}",
                    TicketDetail = $"Ticket liên kết từ Khiếu nại {code} - Đại lý {d.Item2}",
                    TicketStatus = st switch { "F" => "RESOLVED", "C" => "CLOSED", "A2" => "ESCALATED", "A1" => "IN_PROGRESS", _ => "OPEN" },
                    TicketPriority = i % 4 == 0 ? "URGENT" : "HIGH",
                    DepartmentName = st == "A2" ? "Hỗ trợ Kỹ thuật NPP" : "CSKH Đại lý",
                    AgentName = "Trần Thị Minh Anh",
                    CustomerName = customerNames[i],
                    CustomerPhoneNo = $"09{10 + i:00}{123400 + i * 7}",
                    ReceptionChannel = i % 2 == 0 ? "CSKH 72h" : "Hotline 1900",
                    SlaLevel = i % 4 == 0 ? "SLA 12h" : "SLA 24h",
                    TicketDeadline = maxDeadline,
                    FirstResTimeSec = 140 + i * 18,
                    ResolutionTimeSec = st is "F" or "C" ? 18500 + i * 900 : 0,
                    CreateDTimeUtc = created
                });
            }
        }

        if (!await db.CallCallbacks.AnyAsync(ct))
        {
            var cbStatuses = new[] { "PENDING", "PENDING", "ASSIGNED", "COMPLETED", "COMPLETED", "PENDING", "COMPLETED", "REJECTED", "COMPLETED", "PENDING", "COMPLETED", "ASSIGNED", "COMPLETED", "COMPLETED", "PENDING", "COMPLETED" };
            for (var i = 0; i < 16; i++)
            {
                var d = dealers[i % dealers.Length];
                var st = cbStatuses[i];
                db.CallCallbacks.Add(new CallCallback
                {
                    CallBackId = $"CB-2605-{i + 1:000}",
                    DealerCode = d.Item1,
                    DealerName = d.Item2,
                    StartDTime = DateTimeOffset.UtcNow.AddMinutes(-(45 + i * 15)),
                    CallDTime = st == "COMPLETED" ? DateTimeOffset.UtcNow.AddMinutes(-(30 + i * 10)) : null,
                    RemoteNumber = $"09{10 + i:00}{123400 + i * 7}",
                    ToNumber = "1900-636-001",
                    CallTypeName = "Incoming",
                    StateName = st == "COMPLETED" ? "Đã gọi lại xong" : st == "PENDING" ? "Gọi nhỡ" : "Đang xử lý",
                    WorkTimeTypeName = i % 4 == 0 ? "Ngoài giờ hành chính" : "Trong giờ hành chính",
                    QueueNumber = $"800{(i % 3) + 1}",
                    CallBranchQueueName = i % 2 == 0 ? "Nhánh Đặt lịch Bảo dưỡng" : "Nhánh Cứu hộ & Khiếu nại",
                    CallBranchAgentName = d.Item4 == "TP.HCM" ? "Tổng đài CSKH Miền Nam" : "Tổng đài CSKH Miền Bắc",
                    AgentCode = $"AG-0{(i % 4) + 1}",
                    AgentName = i % 2 == 0 ? "Trần Thị Minh Anh" : "Nguyễn Thu Hà",
                    CallBackStatus = st,
                    TimeDifferenceSec = 120 + i * 25,
                    TalkTimeSec = st == "COMPLETED" ? 165 + i * 14 : 0,
                    Remark = st == "COMPLETED" ? "Đã tư vấn đặt lịch bảo dưỡng thành công" : "Ưu tiên gọi lại trong 15 phút"
                });
            }
        }

        if (!await db.ZaloTemplates.AnyAsync(ct))
        {
            db.ZaloTemplates.AddRange(
                new ZaloTemplate { TemplateId = "ZNS-2026-VIN01", TemplateName = "Khảo sát Giao xe Mới theo VIN", ChannelType = "ZNS", SubFormCode = "SF_VIN_SURVEY", PreviewContent = "VinaCore cảm ơn Quý khách {{customer_name}} đã nhận xe {{model_name}} (VIN {{vin}}). Mời Quý khách đánh giá chất lượng phục vụ trong 30 giây.", PriceVnd = 220 },
                new ZaloTemplate { TemplateId = "ZNS-2026-72H01", TemplateName = "Khảo sát Hài lòng Dịch vụ Xưởng 72h", ChannelType = "ZNS", SubFormCode = "SF_72H_CSI", PreviewContent = "Chào {{customer_name}}, xe {{plate_no}} vừa hoàn tất {{service_type}} tại {{dealer_name}}. Quý khách đánh giá trải nghiệm xưởng nhé!", PriceVnd = 220 },
                new ZaloTemplate { TemplateId = "ZNS-2026-APT01", TemplateName = "Xác nhận Lịch hẹn Xưởng Dịch vụ", ChannelType = "ZNS", SubFormCode = "SF_APPOINTMENT", PreviewContent = "Xác nhận lịch hẹn {{appointment_time}} tại {{dealer_name}} cho xe {{plate_no}}. CVDV phụ trách: {{advisor_name}}.", PriceVnd = 200 },
                new ZaloTemplate { TemplateId = "ZNS-2026-NS01", TemplateName = "Giải cứu No-Show & Ưu đãi Đặt lại lịch", ChannelType = "ZNS", SubFormCode = "SF_NOSHOW", PreviewContent = "VinaCore {{dealer_name}} rất tiếc chưa được đón xe {{plate_no}} hôm nay. Đặt lại lịch trong tuần để nhận gói kiểm tra 18 hạng mục miễn phí!", PriceVnd = 220 },
                new ZaloTemplate { TemplateId = "ZNS-2026-REM01", TemplateName = "Nhắc Bảo dưỡng Định kỳ theo Km", ChannelType = "ZNS", SubFormCode = "SF_REMINDER", PreviewContent = "Xe {{model_name}} ({{plate_no}}) sắp chạm mốc bảo dưỡng {{target_km}} km. Bấm đặt hẹn ngay trên Zalo MiniApp.", PriceVnd = 200 },
                new ZaloTemplate { TemplateId = "ZNS-2026-MEM01", TemplateName = "Kích hoạt Thẻ Hội viên VinaCore MiniApp", ChannelType = "MiniApp", SubFormCode = "SF_MEMBER", PreviewContent = "Chúc mừng {{customer_name}} kích hoạt thành công thẻ Hội viên hạng {{card_tier}}! Tích điểm mọi hóa đơn dịch vụ.", PriceVnd = 0 },
                new ZaloTemplate { TemplateId = "ZNS-2026-KNA01", TemplateName = "Thông báo Kết quả Xử lý Khiếu nại", ChannelType = "ZNS", SubFormCode = "SF_COMPLAINT", PreviewContent = "Hồ sơ phản ánh {{complaint_code}} đã được {{dealer_name}} xử lý xong. Mời Quý khách đánh giá mức độ hài lòng.", PriceVnd = 220 },
                new ZaloTemplate { TemplateId = "ZNS-2026-CC01", TemplateName = "Bản tin CareCar Chăm sóc Xe Mùa hè", ChannelType = "Follower", SubFormCode = "SF_CARECAR", PreviewContent = "Ưu đãi 20% vệ sinh giàn lạnh & kiểm tra ắc quy miễn phí dành riêng cho chủ xe {{model_name}}.", PriceVnd = 55 }
            );
        }

        if (!await db.CpnZaloCampaigns.AnyAsync(ct))
        {
            db.CpnZaloCampaigns.AddRange(
                new CpnZaloCampaign { ZaloCpnCode = "ZCP-2605-001", ZaloCpnName = "Khảo sát VIN Giao xe Toàn quốc Tháng 5", CampaignTypeCode = "SURVEY_VIN", ZaloSendType = "ZNS_AUTO", SubFormCode = "SF_VIN_SURVEY", TemplateId = "ZNS-2026-VIN01", TargetSegment = "Xe giao mới trong 7 ngày", ZaloCpnStatus = "A", TotalRecipients = 420, SentCount = 412, DeliveredCount = 398, SurveyCompletedCount = 312 },
                new CpnZaloCampaign { ZaloCpnCode = "ZCP-2605-002", ZaloCpnName = "Khảo sát CSKH 72h Sau Bảo dưỡng", CampaignTypeCode = "CSI_72H", ZaloSendType = "ZNS_AUTO", SubFormCode = "SF_72H_CSI", TemplateId = "ZNS-2026-72H01", TargetSegment = "RO đóng trong 72h", ZaloCpnStatus = "A", TotalRecipients = 860, SentCount = 850, DeliveredCount = 824, SurveyCompletedCount = 615 },
                new CpnZaloCampaign { ZaloCpnCode = "ZCP-2605-003", ZaloCpnName = "Giải cứu Khách No-Show Miền Bắc & Nam", CampaignTypeCode = "NOSHOW_RESCUE", ZaloSendType = "ZNS_TRIGGER", SubFormCode = "SF_NOSHOW", TemplateId = "ZNS-2026-NS01", TargetSegment = "Hẹn trễ > 30 phút", ZaloCpnStatus = "A", TotalRecipients = 145, SentCount = 145, DeliveredCount = 138, SurveyCompletedCount = 64 },
                new CpnZaloCampaign { ZaloCpnCode = "ZCP-2605-004", ZaloCpnName = "Nhắc Bảo dưỡng Mốc 10k-40k Km", CampaignTypeCode = "REMINDER", ZaloSendType = "ZNS_BATCH", SubFormCode = "SF_REMINDER", TemplateId = "ZNS-2026-REM01", TargetSegment = "Xe đến hạn bảo dưỡng Q2", ZaloCpnStatus = "A", TotalRecipients = 1280, SentCount = 1260, DeliveredCount = 1205, SurveyCompletedCount = 480 },
                new CpnZaloCampaign { ZaloCpnCode = "ZCP-2605-005", ZaloCpnName = "Mời kích hoạt Thẻ Hội viên Zalo MiniApp", CampaignTypeCode = "LOYALTY", ZaloSendType = "MINIAPP_PUSH", SubFormCode = "SF_MEMBER", TemplateId = "ZNS-2026-MEM01", TargetSegment = "Khách mới giao xe 2026", ZaloCpnStatus = "F", TotalRecipients = 540, SentCount = 540, DeliveredCount = 528, SurveyCompletedCount = 390 },
                new CpnZaloCampaign { ZaloCpnCode = "ZCP-2605-006", ZaloCpnName = "CareCar Miễn phí Kiểm tra Điều hòa Hè", CampaignTypeCode = "CARECAR", ZaloSendType = "FOLLOWER_OA", SubFormCode = "SF_CARECAR", TemplateId = "ZNS-2026-CC01", TargetSegment = "Chủ xe Tucson / Santa Fe", ZaloCpnStatus = "A", TotalRecipients = 2100, SentCount = 1850, DeliveredCount = 1790, SurveyCompletedCount = 540 },
                new CpnZaloCampaign { ZaloCpnCode = "ZCP-2605-007", ZaloCpnName = "Xác nhận Lịch hẹn Xưởng Nhanh 60 phút", CampaignTypeCode = "APPOINTMENT", ZaloSendType = "ZNS_AUTO", SubFormCode = "SF_APPOINTMENT", TemplateId = "ZNS-2026-APT01", TargetSegment = "Đặt lịch qua MiniApp", ZaloCpnStatus = "A", TotalRecipients = 680, SentCount = 680, DeliveredCount = 671, SurveyCompletedCount = 610 },
                new CpnZaloCampaign { ZaloCpnCode = "ZCP-2605-008", ZaloCpnName = "Khảo sát Hậu Xử lý Khiếu nại SLA", CampaignTypeCode = "COMPLAINT_CLOSE", ZaloSendType = "ZNS_TRIGGER", SubFormCode = "SF_COMPLAINT", TemplateId = "ZNS-2026-KNA01", TargetSegment = "Khiếu nại vừa đóng", ZaloCpnStatus = "P", TotalRecipients = 95, SentCount = 0, DeliveredCount = 0, SurveyCompletedCount = 0 }
            );
        }

        await db.SaveChangesAsync(ct);
    }
}
