// Mục đích: Cấu hình DI, kết nối SQL Server, xác thực cookie, phân quyền và pipeline HTTP của ứng dụng.
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Authentication;
using System.Security.Claims;
using SmartShop.Business.Contracts;
using SmartShop.Business.Services;
using SmartShop.Data;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Services.AddControllersWithViews();
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(builder.Environment.ContentRootPath, ".data-protection")));
var connectionString = builder.Configuration.GetConnectionString("SmartShop")
    ?? throw new InvalidOperationException("Missing ConnectionStrings:SmartShop configuration.");
builder.Services.AddSingleton<IAccountRepository>(_ => new SqlAccountRepository(connectionString));
builder.Services.AddSingleton<IProductRepository>(_ => new SqlProductRepository(connectionString));
builder.Services.AddSingleton<ICustomerCommerceRepository>(_ => new SqlCustomerCommerceRepository(connectionString));
builder.Services.AddSingleton<IAdminRepository>(_ => new SqlAdminRepository(connectionString));
builder.Services.AddSingleton<SmartShop.Business.Services.AuthenticationService>();
builder.Services.AddSingleton<CatalogService>();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.Events = new CookieAuthenticationEvents
        {
            OnValidatePrincipal = async context =>
            {
                var id = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
                if (!int.TryParse(id, out var accountId) || !context.HttpContext.RequestServices.GetRequiredService<IAccountRepository>().IsAccountActive(accountId))
                {
                    context.RejectPrincipal();
                    await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                }
            },
            OnRedirectToLogin = context =>
            {
                var loginPath = context.Request.Path.StartsWithSegments("/Admin") ? "/Admin/Login" : "/Account/Login";
                context.Response.Redirect(loginPath);
                return Task.CompletedTask;
            }
        };
        options.Cookie.Name = "SmartShop.Session";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.SlidingExpiration = true;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
    });
builder.Services.AddAuthorization();

var app = builder.Build();
app.Services.GetRequiredService<IAdminRepository>().EnsureWorkflowSchema();
app.Services.GetRequiredService<ICustomerCommerceRepository>().EnsureSchema();
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");
app.Run();
