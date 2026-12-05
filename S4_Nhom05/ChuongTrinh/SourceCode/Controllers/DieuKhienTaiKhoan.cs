using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartShop.Business.Models;
using SmartShop.Web.Models;
using BusinessAuthenticationService = SmartShop.Business.Services.AuthenticationService;

// Mục đích: Tiếp nhận đăng ký, đăng nhập theo vai trò, đăng xuất và các trang xác thực.
namespace SmartShop.Web.Controllers;

public sealed class AccountController(BusinessAuthenticationService authentication) : Controller
{
    [AllowAnonymous]
    [HttpGet]
    // Giải thích: Hiển thị hoặc xử lý đăng nhập cho vai trò tương ứng.
    public IActionResult Login(string? email = null)
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToRoleHome(AccountRoles.Customer);
        return View("DangNhap", new LoginViewModel { Email = email ?? string.Empty });
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    // Giải thích: Hiển thị hoặc xử lý đăng nhập cho vai trò tương ứng.
    public Task<IActionResult> Login(LoginViewModel model) => SignInForRole(model, AccountRoles.Customer);

    [AllowAnonymous]
    [HttpGet("/Admin/Login")]
    // Giải thích: Hiển thị hoặc xử lý đăng nhập riêng cho Admin.
    public async Task<IActionResult> AdminLogin()
    {
        var adminSession = await HttpContext.AuthenticateAsync(AuthenticationSchemes.Admin);
        if (adminSession.Succeeded)
            return RedirectToAction("Index", "Admin");
        return View("DangNhapQuanTri", new LoginViewModel());
    }

    [AllowAnonymous]
    [HttpPost("/Admin/Login")]
    [ValidateAntiForgeryToken]
    // Giải thích: Hiển thị hoặc xử lý đăng nhập riêng cho Admin.
    public Task<IActionResult> AdminLogin(LoginViewModel model) => SignInForRole(model, AccountRoles.Admin);

    [AllowAnonymous]
    [HttpGet]
    // Giải thích: Hiển thị biểu mẫu hoặc tạo tài khoản khách hàng mới.
    public IActionResult Register()
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToRoleHome(AccountRoles.Customer);
        return View("DangKy", new RegisterViewModel());
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    // Giải thích: Hiển thị biểu mẫu hoặc tạo tài khoản khách hàng mới.
    public IActionResult Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid) return View("DangKy", model);
        if (!authentication.RegisterCustomer(model.FullName, model.Email, model.Phone, model.Password, out var error))
        {
            ModelState.AddModelError(nameof(model.Email), error);
            return View("DangKy", model);
        }

        TempData["AccountNotice"] = "Tạo tài khoản khách hàng thành công. Vui lòng đăng nhập.";
        return RedirectToAction(nameof(Login), new { email = model.Email });
    }

    [Authorize(AuthenticationSchemes = AuthenticationSchemes.Customer, Roles = AccountRoles.Customer)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    // Giải thích: Kết thúc phiên đăng nhập và điều hướng theo vai trò.
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(AuthenticationSchemes.Customer);
        return RedirectToAction(nameof(Login));
    }

    [Authorize(AuthenticationSchemes = AuthenticationSchemes.Admin, Roles = AccountRoles.Admin)]
    [HttpPost("/Admin/Logout")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AdminLogout()
    {
        await HttpContext.SignOutAsync(AuthenticationSchemes.Admin);
        return RedirectToAction(nameof(AdminLogin));
    }

    [AllowAnonymous]
    [HttpGet]
    // Giải thích: Trả về trang báo không đủ quyền truy cập.
    public IActionResult AccessDenied() => View("TuChoiTruyCap");

    [AllowAnonymous]
    [HttpGet]
    // Giải thích: Hiển thị biểu mẫu hoặc tiếp nhận yêu cầu khôi phục mật khẩu.
    public IActionResult ForgotPassword() => View("QuenMatKhau", new ForgotPasswordViewModel());

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    // Giải thích: Hiển thị biểu mẫu hoặc tiếp nhận yêu cầu khôi phục mật khẩu.
    public IActionResult ForgotPassword(ForgotPasswordViewModel model)
    {
        if (!ModelState.IsValid) return View("QuenMatKhau", model);
        ViewBag.Submitted = true;
        return View("QuenMatKhau", model);
    }

    // Giải thích: Xác minh tài khoản đúng vai trò rồi tạo cookie đăng nhập.
    private async Task<IActionResult> SignInForRole(LoginViewModel model, string requiredRole)
    {
        var scheme = requiredRole == AccountRoles.Admin ? AuthenticationSchemes.Admin : AuthenticationSchemes.Customer;
        var currentSession = await HttpContext.AuthenticateAsync(scheme);
        if (currentSession.Succeeded)
            return RedirectToRoleHome(requiredRole);

        if (!ModelState.IsValid)
            return View(requiredRole == AccountRoles.Admin ? "DangNhapQuanTri" : "DangNhap", model);

        var account = authentication.SignIn(model.Email, model.Password);
        if (account is null || account.Role != requiredRole)
        {
            ModelState.AddModelError(string.Empty, requiredRole == AccountRoles.Admin
                ? "Thông tin đăng nhập Admin không hợp lệ."
                : "Thông tin đăng nhập khách hàng không hợp lệ.");
            return View(requiredRole == AccountRoles.Admin ? "DangNhapQuanTri" : "DangNhap", model);
        }

        await SignInAccount(account, model.RememberMe, scheme);
        return RedirectToRoleHome(requiredRole);
    }

    // Giải thích: Tạo claim và phát hành cookie xác thực.
    private async Task SignInAccount(Account account, bool rememberMe, string scheme)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, account.Id.ToString()),
            new(ClaimTypes.Name, account.FullName),
            new(ClaimTypes.Email, account.Email),
            new(ClaimTypes.Role, account.Role)
        };
        var identity = new ClaimsIdentity(claims, scheme);
        await HttpContext.SignInAsync(
            scheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = rememberMe, AllowRefresh = true });
    }

    // Giải thích: Điều hướng tài khoản về khu vực đúng vai trò.
    // Giải thích: Chọn trang đích theo vai trò tài khoản.
    private IActionResult RedirectToRoleHome(string? role) => role == AccountRoles.Admin
        ? RedirectToAction("Index", "Admin")
        : RedirectToAction("Orders", "Home");
}
