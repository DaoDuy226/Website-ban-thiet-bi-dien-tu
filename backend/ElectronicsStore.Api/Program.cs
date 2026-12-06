using ElectronicsStore.Api.Extensions;

var builder = WebApplication.CreateBuilder(args);

// ===== 1. Database (EF Core) + Identity =====
// Bật ở việc tiếp theo (tạo Entities, AppDbContext, migration đầu tiên).
// Khi đã có AppDbContext và AppUser, bỏ comment khối dưới:
//
// builder.Services.AddDbContext<AppDbContext>(options =>
//     options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));
//
// builder.Services
//     .AddIdentityCore<AppUser>(options =>
//     {
//         options.Password.RequiredLength = 6;
//         options.Password.RequireNonAlphanumeric = false;
//         options.Password.RequireUppercase = false;
//         options.User.RequireUniqueEmail = true;
//     })
//     .AddRoles<IdentityRole>()
//     .AddEntityFrameworkStores<AppDbContext>();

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
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseCors(ServiceCollectionExtensions.FrontendCorsPolicy);
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
