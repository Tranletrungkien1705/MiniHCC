using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using MiniHCC.Data;
using MiniHCC.Models;
using VinaCore.Core.Consent;
using VinaCore.Core.Copilot;

namespace MiniHCC.Services;

public sealed class HccAuthService
{
    private readonly AppDbContext _db;
    private readonly VinaConsentStore _consentStore;
    private readonly string _jwtSecret;
    private readonly bool _production;

    public HccAuthService(AppDbContext db, VinaConsentStore consentStore, IConfiguration config, IHostEnvironment env)
    {
        _db = db;
        _consentStore = consentStore;
        _production = !env.IsDevelopment() && !env.IsEnvironment("Testing"); // thiếu biến môi trường hoặc gõ sai tên thì coi là máy chủ thật
        _jwtSecret = config["Jwt:Secret"]
            ?? Environment.GetEnvironmentVariable("JWT_SIGNING_KEY")
            ?? Environment.GetEnvironmentVariable("JWT_SECRET")
            ?? throw new InvalidOperationException("JWT_SIGNING_KEY or JWT_SECRET must be configured.");
    }

    public SymmetricSecurityKey GetSigningKey() =>
        new(SHA256.HashData(Encoding.UTF8.GetBytes(_jwtSecret)));

    public static string HashPassword(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, 10_000, HashAlgorithmName.SHA256, 32);
        return $"{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
    }

    public static bool VerifyPassword(string password, string stored)
    {
        var parts = stored.Split('.', 2);
        if (parts.Length != 2) return false;
        try
        {
            var salt = Convert.FromBase64String(parts[0]);
            var expected = Convert.FromBase64String(parts[1]);
            var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, 10_000, HashAlgorithmName.SHA256, 32);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch
        {
            return false;
        }
    }

    public async Task<(bool Ok, string? ErrorCode, string? Message, AuthResponse? Data)> LoginAsync(
        LoginRequest req,
        CancellationToken ct = default)
    {
        var email = (req.Email ?? string.Empty).Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(req.Password))
        {
            return (false, "INVALID_CREDENTIALS", "Vui lòng nhập đầy đủ Email và Mật khẩu.", null);
        }

        // Mật khẩu mẫu nằm sẵn trong mã nguồn và giao diện, nên không được mở cửa trên máy chủ thật.
        if (_production && req.Password == HccSeeder.DemoPassword)
        {
            return (false, "DEMO_PASSWORD", "Tài khoản mẫu chỉ dùng trên máy phát triển. Hãy đăng nhập qua MiniSSO.", null);
        }

        var user = await _db.AppUsers.AsNoTracking()
            .FirstOrDefaultAsync(u => u.Email.ToLower() == email && u.FlagActive, ct);

        if (user is null || !VerifyPassword(req.Password, user.PasswordHash))
        {
            return (false, "INVALID_CREDENTIALS", "Sai Email hoặc Mật khẩu đăng nhập.", null);
        }

        var consent = await _consentStore.GetStatusAsync(user.Id, user.Email, ct);
        var token = GenerateJwt(user);
        return (true, null, null, new AuthResponse(
            Token: token,
            User: new AuthUserDto(user.Id, user.UserCode, user.Email, user.FullName, user.Phone, user.Role, user.DealerCode),
            ConsentTier1: consent.HasAcceptedTier1,
            ConsentTier2: consent.HasAcceptedTier2));
    }

    public async Task<(bool Ok, string? ErrorCode, string? Message, AuthResponse? Data)> RegisterAsync(
        RegisterRequest req,
        string? ipAddress,
        string? userAgent,
        CancellationToken ct = default)
    {
        var consentCheck = VinaConsentValidator.ValidateRegistration(
            req.ConsentProfileAndLogin,
            req.Email,
            req.FullName);

        if (!consentCheck.IsValid)
        {
            return (false, consentCheck.ErrorCode, consentCheck.Message, null);
        }

        if (string.IsNullOrWhiteSpace(req.Password) || req.Password.Length < 6)
        {
            return (false, "WEAK_PASSWORD", "Mật khẩu phải từ 6 ký tự trở lên.", null);
        }

        // Ai cũng gọi được API này: trên máy chủ thật, tài khoản và vai trò phải do MiniSSO cấp.
        if (_production)
        {
            return (false, "USE_MINISSO", "Hãy đăng ký tài khoản tại MiniSSO, quản trị viên sẽ cấp vai trò.", null);
        }

        var email = req.Email.Trim().ToLowerInvariant();
        if (await _db.AppUsers.AnyAsync(u => u.Email.ToLower() == email, ct))
        {
            return (false, "EMAIL_EXISTS", $"Email '{email}' đã được đăng ký trên hệ thống.", null);
        }

        var allowedRoles = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "CareAgent", "ServiceAdvisor", "DealerManager", "ZaloMarketer", "CSKH", "User"
        };
        var requestedRole = req.Role?.Trim();
        if (!string.IsNullOrWhiteSpace(requestedRole) && !allowedRoles.Contains(requestedRole))
        {
            return (false, "INVALID_ROLE", $"Vai trò '{requestedRole}' không hợp lệ để tự đăng ký.", null);
        }
        var role = string.IsNullOrWhiteSpace(requestedRole)
            ? "CareAgent"
            : allowedRoles.First(r => string.Equals(r, requestedRole, StringComparison.OrdinalIgnoreCase));

        var user = new AppUser
        {
            Id = Guid.NewGuid().ToString("N"),
            UserCode = HccCareService.NewCode("HCC"),
            Email = email,
            FullName = req.FullName.Trim(),
            Phone = string.IsNullOrWhiteSpace(req.Phone) ? null : req.Phone.Trim(),
            Role = role,
            DealerCode = string.IsNullOrWhiteSpace(req.DealerCode) ? "VINACORE_HN" : req.DealerCode.Trim(),
            PasswordHash = HashPassword(req.Password),
            FlagActive = true,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };

        _db.AppUsers.Add(user);
        await _db.SaveChangesAsync(ct);

        await _consentStore.AcceptAsync(
            new AcceptConsentRequest(
                UserId: user.Id,
                Email: user.Email,
                FullName: user.FullName,
                Phone: user.Phone,
                Role: user.Role,
                SystemCode: "MiniHCC",
                ConsentProfileAndLogin: req.ConsentProfileAndLogin,
                ConsentPreferencesAndAiHistory: req.ConsentPreferencesAndAiHistory),
            ipAddress,
            userAgent,
            ct);

        var token = GenerateJwt(user);
        return (true, null, null, new AuthResponse(
            Token: token,
            User: new AuthUserDto(user.Id, user.UserCode, user.Email, user.FullName, user.Phone, user.Role, user.DealerCode),
            ConsentTier1: req.ConsentProfileAndLogin,
            ConsentTier2: req.ConsentPreferencesAndAiHistory));
    }

    public string GenerateJwt(AppUser user)
    {
        var claims = new List<Claim>
        {
            new("sub", user.Id),
            new("sid", Guid.NewGuid().ToString("N")),
            new(ClaimTypes.NameIdentifier, user.Id),
            new("email", user.Email),
            new(ClaimTypes.Email, user.Email),
            new("name", user.FullName),
            new(ClaimTypes.Name, user.FullName),
            new("role", user.Role),
            new(ClaimTypes.Role, user.Role),
            new("dealer_code", user.DealerCode ?? string.Empty),
            new("tenant", string.IsNullOrWhiteSpace(user.DealerCode) ? "VinaCore" : user.DealerCode!)
        };

        var creds = new SigningCredentials(GetSigningKey(), SecurityAlgorithms.HmacSha256);
        var jwt = new JwtSecurityToken(
            issuer: "MiniHCC",
            audience: "MiniHCC",
            claims: claims,
            expires: DateTime.UtcNow.AddDays(3),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(jwt);
    }

    public static CopilotActorContext ResolveCopilotActor(HttpContext http)
    {
        var user = http.User;
        if (user.Identity?.IsAuthenticated == true)
        {
            var uid = user.FindFirstValue("sub")
                ?? user.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? user.FindFirstValue("email")
                ?? "authenticated-user";
            var email = user.FindFirstValue("email") ?? user.FindFirstValue(ClaimTypes.Email);
            var fullName = user.FindFirstValue("name") ?? user.FindFirstValue(ClaimTypes.Name) ?? email;
            var roles = user.FindAll(ClaimTypes.Role)
                .Concat(user.FindAll("role"))
                .Select(c => c.Value)
                .Where(v => !string.IsNullOrWhiteSpace(v))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (roles.Count == 0) roles.Add("User"); // không tự gán vai nghiệp vụ

            return new CopilotActorContext(
                UserId: uid,
                Email: email,
                FullName: fullName,
                Roles: roles,
                TenantId: user.FindFirstValue("dealer_code") ?? user.FindFirstValue("tenant"),
                IpAddress: http.Connection.RemoteIpAddress?.ToString());
        }

        // Anonymous callers remain strictly restricted to Guest role
        return new CopilotActorContext(
            UserId: "guest",
            Email: null,
            FullName: "Khách truy cập",
            Roles: ["Guest"],
            IpAddress: http.Connection.RemoteIpAddress?.ToString());
    }
}
