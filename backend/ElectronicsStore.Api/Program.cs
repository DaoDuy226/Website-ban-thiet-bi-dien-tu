using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Entities;
using ElectronicsStore.Api.Extensions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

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
        options.User.RequireUniqueEmail = true;
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<AppDbContext>()
    .AddSignInManager()
    .AddDefaultTokenProviders();

// ===== 2. Xác thực JWT + phân quyền =====
builder.Services.AddJwtAuthentication(builder.Configuration);

// ===== 3. CORS cho front-end React (Vite) =====
builder.Services.AddFrontendCors(builder.Configuration);

// ===== 4. Controllers + Swagger =====
builder.Services.AddControllers();
builder.Services.AddSwaggerWithJwt();

var app = builder.Build();

// ===== Pipeline xử lý request (thứ tự quan trọng) =====
if (app.Environment.IsDevelopment())
{
    await using (var scope = app.Services.CreateAsyncScope())
    {
        var catalogSeeder = scope.ServiceProvider.GetRequiredService<CatalogSeeder>();
        await catalogSeeder.SeedAsync(app.Lifetime.ApplicationStopping);
    }

    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseCors(ServiceCollectionExtensions.FrontendCorsPolicy);
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
