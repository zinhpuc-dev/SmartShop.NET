using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;

namespace SmartShop.Admin.Security;

public static class XacThucQuanTri
{
    public static IServiceCollection DangKyQuanTri(this IServiceCollection services)
    {
        services.AddSingleton<DangNhapQuanTri>();
        services.AddSingleton<PhienQuanTri>();
        services.AddCascadingAuthenticationState();
        services.AddScoped<AuthenticationStateProvider, BoKiemTraPhienQuanTri>();
        services.AddAuthentication(DangNhapQuanTri.Scheme).AddCookie(DangNhapQuanTri.Scheme, options =>
        {
            options.Cookie.Name = "SmartShop.Admin";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
            options.LoginPath = "/admin/login";
            options.AccessDeniedPath = "/admin/login";
            options.ExpireTimeSpan = TimeSpan.FromHours(8);
            options.SlidingExpiration = false;
            options.Events.OnValidatePrincipal = context =>
            {
                if (!context.HttpContext.RequestServices.GetRequiredService<PhienQuanTri>().PhienHopLe(context.Principal!))
                    context.RejectPrincipal();
                return Task.CompletedTask;
            };
        });
        services.AddAuthorization(options => options.AddPolicy(DangNhapQuanTri.Policy,
            policy => policy.AddAuthenticationSchemes(DangNhapQuanTri.Scheme).RequireAuthenticatedUser().RequireRole("Admin")));
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy("admin-signin", context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "local", _ => new FixedWindowRateLimiterOptions
                { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
        });
        return services;
    }

    public static WebApplication KhaiBaoDuongDanQuanTri(this WebApplication app)
    {
        // A normal HTTP form is needed to set the authentication cookie, outside the Blazor circuit.
        app.MapGet("/admin/login", IResult (HttpContext context, IAntiforgery antiforgery) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            if (context.User.IsInRole("Admin")) return Results.Redirect("/admin");
            var tokens = antiforgery.GetAndStoreTokens(context);
            string token = HtmlEncoder.Default.Encode(tokens.RequestToken ?? "");
            string field = HtmlEncoder.Default.Encode(tokens.FormFieldName);
            string message = context.Request.Query.ContainsKey("error")
                ? "Tên đăng nhập hoặc mật khẩu không đúng. Vui lòng thử lại." : "";
            string returnUrl = HtmlEncoder.Default.Encode(DuongDanQuanTriNoiBo(context.Request.Query["returnUrl"].ToString()));
            string errorBlock = message.Length == 0 ? "" : $"<p class=\"auth-error\" role=\"alert\">{HtmlEncoder.Default.Encode(message)}</p>";
            string html = $$"""
                <!doctype html><html lang="vi"><head><meta charset="utf-8">
                <meta name="viewport" content="width=device-width,initial-scale=1"><title>Đăng nhập quản trị — SmartShop</title>
                <link rel="stylesheet" href="/app.css"></head><body class="auth-page auth-admin">
                <main class="auth-layout">
                    <section class="auth-story" aria-label="SmartShop quản trị cửa hàng">
                        <a class="brand auth-brand" href="/"><span class="brand-icon">S</span>Smart<span>Shop</span><small>ADMINISTRATION</small></a>
                        <div class="auth-story-copy">
                            <span class="auth-eyebrow"><i></i>SMARTSHOP OPERATIONS</span>
                            <h1>Mọi hoạt động<br>trong <em>tầm kiểm soát.</em></h1>
                            <p>Không gian quản trị riêng cho sản phẩm, đơn hàng, kho và báo cáo cửa hàng.</p>
                        </div>
                        <div class="auth-device-stage" aria-hidden="true">
                            <div class="auth-orbit auth-orbit-one"></div><div class="auth-orbit auth-orbit-two"></div>
                            <div class="device-art auth-phone" style="--tone:#58b4dc"><div class="device-back"><i></i><i></i><i></i><span>●</span></div><div class="device-front"><span></span><b></b></div></div>
                            <div class="auth-laptop"><div class="auth-laptop-screen"><div class="auth-laptop-top"><i></i><i></i><i></i></div><div class="auth-chart"><b></b><b></b><b></b><b></b><b></b><b></b><b></b></div><div class="auth-laptop-lines"><i></i><i></i><i></i></div></div><div class="auth-laptop-base"></div></div>
                            <div class="auth-float-card"><span class="auth-float-icon">↗</span><span><small>DOANH THU HÔM NAY</small><strong>+12,8%</strong></span></div>
                        </div>
                        <div class="auth-story-footer"><span>01 / 02</span><span>QUẢN TRỊ ĐỘC LẬP · BẢO MẬT THEO PHIÊN</span></div>
                    </section>
                    <section class="auth-card-wrap">
                        <div class="auth-card">
                            <span class="auth-card-label">KHU VỰC QUẢN TRỊ</span>
                            <h2>Đăng nhập</h2>
                            <p class="auth-subtitle">Sử dụng tài khoản quản trị để tiếp tục.</p>
                            {{errorBlock}}
                            <form method="post" action="/admin/sign-in">
                                <input type="hidden" name="{{field}}" value="{{token}}">
                                <input type="hidden" name="returnUrl" value="{{returnUrl}}">
                                <label class="auth-field">Tên đăng nhập<span class="auth-input-wrap"><span aria-hidden="true">♙</span><input name="username" autocomplete="username" maxlength="100" required autofocus placeholder="Nhập tên đăng nhập"></span></label>
                                <label class="auth-field">Mật khẩu<span class="auth-input-wrap"><span aria-hidden="true">⌑</span><input type="password" name="password" autocomplete="current-password" maxlength="256" required placeholder="Nhập mật khẩu"></span></label>
                                <button class="primary auth-submit" type="submit">Vào trang quản trị <span>→</span></button>
                            </form>
                            <div class="auth-divider"><span></span><small>QUẢN TRỊ VÀ KHÁCH HÀNG DÙNG KHÔNG GIAN RIÊNG</small><span></span></div>
                            <a class="auth-back-link" href="/">← Trở về cửa hàng khách hàng</a>
                        </div>
                        <p class="auth-legal">SmartShop · Hệ thống quản lý cửa hàng điện tử</p>
                    </section>
                </main></body></html>
                """;
            return Results.Content(html, "text/html; charset=utf-8");
        }).AllowAnonymous();

        app.MapPost("/admin/sign-in", async Task<IResult> (HttpContext context, IAntiforgery antiforgery,
            DangNhapQuanTri login, PhienQuanTri sessions) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            try { await antiforgery.ValidateRequestAsync(context); }
            catch (AntiforgeryValidationException) { return Results.BadRequest("Phiên biểu mẫu đã hết hạn. Vui lòng tải lại trang đăng nhập."); }
            if (!context.Request.HasFormContentType) return Results.BadRequest();
            var form = await context.Request.ReadFormAsync();
            string next = DuongDanQuanTriNoiBo(form["returnUrl"].ToString());
            if (!login.KiemTraDuLieu(form["username"].ToString(), form["password"].ToString()))
                return Results.Redirect("/admin/login?error=1&returnUrl=" + Uri.EscapeDataString(next));
            DateTimeOffset expires = DateTimeOffset.UtcNow.AddHours(8);
            var identity = new ClaimsIdentity(new[] {
                new Claim(ClaimTypes.Name, login.Username), new Claim(ClaimTypes.Role, "Admin"),
                new Claim("admin_session", sessions.Tao(expires)) }, DangNhapQuanTri.Scheme);
            await context.SignInAsync(DangNhapQuanTri.Scheme, new ClaimsPrincipal(identity),
                new AuthenticationProperties { IsPersistent = false, ExpiresUtc = expires });
            return Results.Redirect(next);
        }).AllowAnonymous().RequireRateLimiting("admin-signin");

        app.MapPost("/admin/sign-out", async Task<IResult> (HttpContext context, IAntiforgery antiforgery, PhienQuanTri sessions) =>
        {
            try { await antiforgery.ValidateRequestAsync(context); }
            catch (AntiforgeryValidationException) { return Results.BadRequest("Vui lòng tải lại trang trước khi đăng xuất."); }
            sessions.ThuHoi(context.User);
            await context.SignOutAsync(DangNhapQuanTri.Scheme);
            return Results.Redirect("/admin/login");
        }).RequireAuthorization(DangNhapQuanTri.Policy);
        return app;
    }

    private static string DuongDanQuanTriNoiBo(string value)
        => value == "/admin" || (value.StartsWith("/admin/", StringComparison.Ordinal)
            && !value.Contains('\\') && !value.Contains('\r') && !value.Contains('\n')
            && !value.StartsWith("/admin/login", StringComparison.Ordinal)
            && !value.StartsWith("/admin/sign-", StringComparison.Ordinal)) ? value : "/admin";
}
