using System.Text;
using System.Text.Json;
using ElectronicsStore.Api.Common;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

namespace ElectronicsStore.Api.Extensions;

public static class ServiceCollectionExtensions
{
    public const string FrontendCorsPolicy = "FrontendCors";

    /// <summary>Xác thực bằng JWT Bearer. Đọc cấu hình từ mục "Jwt" trong appsettings.</summary>
    public static IServiceCollection AddJwtAuthentication(this IServiceCollection services, IConfiguration config)
    {
        var jwt = config.GetSection("Jwt");
        var key = jwt["Key"];
        if (string.IsNullOrWhiteSpace(key) || key.Length < 32)
        {
            throw new InvalidOperationException(
                "Thiếu Jwt:Key (cần ít nhất 32 ký tự). Hãy copy appsettings.Development.example.json " +
                "thành appsettings.Development.json rồi điền Jwt:Key.");
        }
        if (string.IsNullOrWhiteSpace(jwt["Issuer"]) || string.IsNullOrWhiteSpace(jwt["Audience"]))
        {
            throw new InvalidOperationException("Jwt:Issuer và Jwt:Audience không được để trống.");
        }
        if (jwt.GetValue("ExpiresInMinutes", 120) <= 0)
        {
            throw new InvalidOperationException("Jwt:ExpiresInMinutes phải lớn hơn 0.");
        }

        services
            .AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer(options =>
            {
                // Giữ nguyên tên claim ngắn trong token (sub, email, name, role), không đổi sang URI dài của .NET
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],   // đúng thuật toán JwtTokenService dùng để ký
                    ValidIssuer = jwt["Issuer"],
                    ValidAudience = jwt["Audience"],
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
                    ClockSkew = TimeSpan.Zero,
                    NameClaimType = AppClaimTypes.Name,
                    RoleClaimType = AppClaimTypes.Role   // để [Authorize(Roles = AppRoles.Admin)] hoạt động
                };

                // Trả lỗi 401/403 dạng JSON có "code" giống các API khác
                options.Events = new JwtBearerEvents
                {
                    OnChallenge = async context =>
                    {
                        context.HandleResponse();
                        await WriteProblemAsync(context.Response, StatusCodes.Status401Unauthorized,
                            "AUTH_REQUIRED", "Bạn cần đăng nhập để tiếp tục.");
                    },
                    OnForbidden = context => WriteProblemAsync(context.Response, StatusCodes.Status403Forbidden,
                        "FORBIDDEN", "Tài khoản của bạn không có quyền thực hiện thao tác này.")
                };
            });

        services.AddAuthorization();
        return services;
    }

    /// <summary>Lỗi nhập liệu (400) trả về dạng problem+json có code VALIDATION_ERROR, tên trường viết camelCase.</summary>
    public static IMvcBuilder AddValidationProblemResponse(this IMvcBuilder builder)
    {
        builder.ConfigureApiBehaviorOptions(options =>
        {
            options.InvalidModelStateResponseFactory = context =>
            {
                var errors = CollectErrors(context);
                var message = errors.Values.SelectMany(v => v).FirstOrDefault() ?? "Dữ liệu gửi lên không hợp lệ.";
                return ApiProblem.Create(StatusCodes.Status400BadRequest, "VALIDATION_ERROR", message, errors);
            };
        });
        return builder;
    }

    /// <summary>
    /// Gom lỗi theo tên trường. Lỗi đọc JSON (khóa bắt đầu bằng "$", ví dụ gửi chữ vào ô số) có câu báo lỗi
    /// tiếng Anh kèm tên kiểu .NET, nên thay bằng câu tiếng Việt.
    /// </summary>
    private static Dictionary<string, string[]> CollectErrors(ActionContext context)
    {
        const string unreadable = "Dữ liệu gửi lên không đúng định dạng.";
        var entries = context.ModelState.Where(entry => entry.Value is { Errors.Count: > 0 }).ToList();

        // Body không đọc được thì ASP.NET Core báo thêm "The request field is required." theo tên tham số của action
        var bodyParameters = context.ActionDescriptor.Parameters
            .Where(parameter => parameter.BindingInfo?.BindingSource == BindingSource.Body)
            .Select(parameter => parameter.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var bodyUnreadable = entries.Any(entry => IsBodyError(entry.Key));

        return entries
            .Where(entry => !(bodyUnreadable && bodyParameters.Contains(entry.Key)))
            .GroupBy(
                entry => ToCamelCasePath(entry.Key),
                entry => IsBodyError(entry.Key) ? [unreadable] : entry.Value!.Errors.Select(e => e.ErrorMessage))
            .ToDictionary(group => group.Key, group => group.SelectMany(messages => messages).Distinct().ToArray());

        static bool IsBodyError(string key) => key.Length == 0 || key[0] == '$';
    }

    /// <summary>"ShippingAddress.Phone" → "shippingAddress.phone", "$.items[0].quantity" → "items[0].quantity".</summary>
    private static string ToCamelCasePath(string key) => string.Join('.', key
        .TrimStart('$', '.')
        .Split('.')
        .Select(JsonNamingPolicy.CamelCase.ConvertName));

    private static Task WriteProblemAsync(HttpResponse response, int status, string code, string message)
    {
        response.StatusCode = status;
        response.ContentType = "application/problem+json";
        var problem = new ProblemDetails
        {
            Status = status,
            Title = Microsoft.AspNetCore.WebUtilities.ReasonPhrases.GetReasonPhrase(status),
            Detail = message,
            Extensions = { ["code"] = code, ["message"] = message }
        };
        return response.WriteAsJsonAsync(problem, (JsonSerializerOptions?)null, "application/problem+json");
    }

    /// <summary>Cho phép front-end React (Vite) gọi API. Danh sách origin nằm ở "Cors:AllowedOrigins".</summary>
    /// <param name="allowLocalhost">Chưa cấu hình origin nào thì cho phép localhost:5173. Chỉ bật ở máy lập trình.</param>
    public static IServiceCollection AddFrontendCors(
        this IServiceCollection services, IConfiguration config, bool allowLocalhost = false)
    {
        // Trình duyệt gửi Origin không có dấu / ở cuối, nên cắt đi phòng khi cấu hình dán cả dấu /
        var origins = (config.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
            .Where(origin => !string.IsNullOrWhiteSpace(origin))
            .Select(origin => origin.Trim().TrimEnd('/'))
            .ToArray();
        if (origins.Length == 0 && allowLocalhost)
        {
            origins = ["http://localhost:5173", "https://localhost:5173"];
        }

        services.AddCors(options =>
        {
            options.AddPolicy(FrontendCorsPolicy, policy => policy
                .WithOrigins(origins)
                .AllowAnyHeader()
                .AllowAnyMethod()
                // Trình duyệt mặc định giấu header này với JavaScript; widget chat cần đọc để báo thời gian chờ
                .WithExposedHeaders("Retry-After"));
        });
        return services;
    }

    /// <summary>Swagger có nút "Authorize" để dán JWT khi thử các API cần đăng nhập.</summary>
    public static IServiceCollection AddSwaggerWithJwt(this IServiceCollection services)
    {
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "Electronics Store API",
                Version = "v1",
                Description = "API cho website bán thiết bị điện tử"
            });

            options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                In = ParameterLocation.Header,
                Description = "Dán JWT vào đây (không cần gõ chữ Bearer)."
            });

            options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference("Bearer", document)] = []
            });
        });
        return services;
    }
}
