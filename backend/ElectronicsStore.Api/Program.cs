using ElectronicsStore.Api.Common;
using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Entities;
using ElectronicsStore.Api.Extensions;
using ElectronicsStore.Api.Services;
using ElectronicsStore.Api.Services.Checkout;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;
using ElectronicsStore.Api.Services.Payments;
using ElectronicsStore.Api.Services.Orders;
using ElectronicsStore.Api.Services.Chat;

var builder = WebApplication.CreateBuilder(args);

// ===== 1. Database (EF Core + SQL Server) + Identity =====
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));
builder.Services.AddScoped<CatalogSeeder>();

builder.Services
    .AddIdentityCore<AppUser>(options =>
    {
        options.Password.RequiredLength = 6;
        options.Password.RequireNonAlphanumeric = false;
        options.Password.RequireUppercase = false;
        options.Password.RequireLowercase = false;
        options.Password.RequireDigit = false;   // khớp form React: "Tối thiểu 6 ký tự"
        options.User.RequireUniqueEmail = true;
        // Khóa tạm 5 phút nếu nhập sai mật khẩu 5 lần liên tiếp
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
        // Claim trong JWT dùng tên ngắn (sub, role) nên báo cho Identity biết
        options.ClaimsIdentity.UserIdClaimType = AppClaimTypes.UserId;
        options.ClaimsIdentity.RoleClaimType = AppClaimTypes.Role;
        options.ClaimsIdentity.EmailClaimType = AppClaimTypes.Email;
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<AppDbContext>()
    .AddSignInManager()
    .AddDefaultTokenProviders()
    .AddErrorDescriber<VietnameseIdentityErrorDescriber>();

// ===== 2. Xác thực JWT + phân quyền =====
builder.Services.AddJwtAuthentication(builder.Configuration);
builder.Services.AddTokenRevocationCheck();
builder.Services.AddScoped<IJwtTokenService, JwtTokenService>();
builder.Services.AddScoped<IImageStorage, LocalImageStorage>();
builder.Services.AddSingleton<ImageReferenceGate>();
builder.Services.AddScoped<IImageUsage, DbImageUsage>();
builder.Services.AddScoped<ImageReferences>();
builder.Services.AddScoped<CheckoutPricingService>();
builder.Services.AddSingleton<TimeProvider>(TimeProvider.System);
builder.Services.AddScoped<LoyaltyService>();
builder.Services.AddScoped<LoyaltyDemoSeeder>();
builder.Services.AddScoped<OrderLifecycleService>();
builder.Services.AddHostedService<VnPayOrderExpiryWorker>();
builder.Services.AddSingleton<VnPayOptionsValidator>();
builder.Services.AddOptions<VnPayOptions>()
    .BindConfiguration(VnPayOptions.SectionName);   // ưu tiên sẵn: biến môi trường > User Secrets > appsettings
builder.Services.AddSingleton<VnPayService>();

// ===== 3. CORS cho front-end React (Vite) =====
builder.Services.AddFrontendCors(builder.Configuration, builder.Environment.IsDevelopment());

// ===== IP và giao thức thật của khách khi chạy sau proxy =====
builder.Services.AddTrustedForwardedHeaders(builder.Configuration);

// ===== Chat tư vấn (Gemini) + rate limit theo IP =====
builder.Services.AddStoreChat(builder.Configuration);
builder.Services.AddAuthRateLimit(builder.Configuration);

// ===== 4. Controllers + Swagger =====
builder.Services.AddControllers().AddValidationProblemResponse();
builder.Services.AddApiErrorHandling();
builder.Services.AddSwaggerWithJwt();

var app = builder.Build();

// Đặt đầu tiên: các bước sau (HTTPS, rate limit, link ảnh, VNPay) cần IP và giao thức thật của khách
app.UseForwardedHeaders();

// Tạo role Admin/Customer/Marketing, tài khoản admin và marketing mẫu (đọc từ mục SeedAdmin, SeedMarketing)
await IdentitySeeder.SeedAsync(app.Services);

// ===== Pipeline xử lý request (thứ tự quan trọng) =====
await CatalogStartup.TrySeedCatalogAsync(
    app.Services,
    app.Environment.IsDevelopment(),
    app.Configuration,
    app.Lifetime.ApplicationStopping);
await LoyaltyDemoSeeder.TrySeedAsync(
    app.Services, app.Environment.IsDevelopment(), app.Configuration, app.Lifetime.ApplicationStopping);

app.UseApiErrorHandling();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// CORS đứng trước chuyển hướng HTTPS: trình duyệt không chấp nhận request thăm dò (OPTIONS) bị chuyển hướng
app.UseCors(ServiceCollectionExtensions.FrontendCorsPolicy);

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();   // nhắc trình duyệt chỉ dùng HTTPS cho các lần sau, bỏ qua localhost
}
app.UseHttpsRedirection();

var uploadsPath = Path.Combine(app.Environment.ContentRootPath, "wwwroot", "uploads");
Directory.CreateDirectory(uploadsPath);
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(uploadsPath),
    RequestPath = "/uploads",
    // Trình duyệt phải tin Content-Type, không tự đoán file ảnh thành trang web
    OnPrepareResponse = context => context.Context.Response.Headers.XContentTypeOptions = "nosniff"
});

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapControllers();

await app.RunAsync();

internal static class CatalogStartup
{
    internal static async Task TrySeedCatalogAsync(
        IServiceProvider services,
        bool isDevelopment,
        IConfiguration configuration,
        CancellationToken cancellationToken)
    {
        if (!CatalogSeeder.IsEnabled(isDevelopment, configuration))
            return;

        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("CatalogSeeder");
        try
        {
            await using var scope = services.CreateAsyncScope();
            var catalogSeeder = scope.ServiceProvider.GetRequiredService<CatalogSeeder>();
            var result = await catalogSeeder.SeedAsync(cancellationToken);
            logger.LogInformation(
                "Catalog seed completed. Added {ProductsAdded} products and {VariantsAdded} variants; skipped {ProductsSkipped} existing products; added measurements to {DimensionsAdded} existing products.",
                result.ProductsAdded, result.VariantsAdded, result.ProductsSkipped, result.DimensionsAdded);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Catalog seed failed. API startup will continue without catalog seed completion.");
        }
    }
}
