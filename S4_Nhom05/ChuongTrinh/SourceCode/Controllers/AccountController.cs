using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartShop.Business.Models;
using SmartShop.Web.Models;
using BusinessAuthenticationService = SmartShop.Business.Services.AuthenticationService;

namespace SmartShop.Web.Controllers;

public sealed class AccountController(BusinessAuthenticationService authentication) : Controller
{
    [AllowAnonymous]
    [HttpGet]
    public IActionResult Login(string? email = null)
    {
        if (User.Identity?.IsAuthenticated == true)
            return User.IsInRole(AccountRoles.Customer) ? RedirectForCurrentRole() : Forbid();
        return View(new LoginViewModel { Email = email ?? string.Empty });
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Login(LoginViewModel model) => SignInForRole(model, AccountRoles.Customer);

    [AllowAnonymous]
    [HttpGet("/Admin/Login")]
    public IActionResult AdminLogin()
    {
        if (User.Identity?.IsAuthenticated == true)
            return User.IsInRole(AccountRoles.Admin) ? RedirectForCurrentRole() : Forbid();
        return View("AdminLogin", new LoginViewModel());
    }

    [AllowAnonymous]
    [HttpPost("/Admin/Login")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> AdminLogin(LoginViewModel model) => SignInForRole(model, AccountRoles.Admin);

    [AllowAnonymous]
    [HttpGet]
    public IActionResult Register()
    {
        if (User.Identity?.IsAuthenticated == true)
            return User.IsInRole(AccountRoles.Customer) ? RedirectForCurrentRole() : Forbid();
        return View(new RegisterViewModel());
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        if (!authentication.RegisterCustomer(model.FullName, model.Email, model.Phone, model.Password, out var error))
        {
            ModelState.AddModelError(nameof(model.Email), error);
            return View(model);
        }

        TempData["AccountNotice"] = "Tạo tài khoản khách hàng thành công. Vui lòng đăng nhập.";
        return RedirectToAction(nameof(Login), new { email = model.Email });
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        var wasAdmin = User.IsInRole(AccountRoles.Admin);
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return wasAdmin ? RedirectToAction(nameof(AdminLogin)) : RedirectToAction(nameof(Login));
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult AccessDenied() => View();

    [AllowAnonymous]
    [HttpGet]
    public IActionResult ForgotPassword() => View(new ForgotPasswordViewModel());

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult ForgotPassword(ForgotPasswordViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        ViewBag.Submitted = true;
        return View(model);
    }

    private async Task<IActionResult> SignInForRole(LoginViewModel model, string requiredRole)
    {
        if (User.Identity?.IsAuthenticated == true)
            return User.IsInRole(requiredRole) ? RedirectForCurrentRole() : Forbid();

        if (!ModelState.IsValid)
            return View(requiredRole == AccountRoles.Admin ? "AdminLogin" : "Login", model);

        var account = authentication.SignIn(model.Email, model.Password);
        if (account is null || account.Role != requiredRole)
        {
            ModelState.AddModelError(string.Empty, requiredRole == AccountRoles.Admin
                ? "Thông tin đăng nhập Admin không hợp lệ."
                : "Thông tin đăng nhập khách hàng không hợp lệ.");
            return View(requiredRole == AccountRoles.Admin ? "AdminLogin" : "Login", model);
        }

        await SignInAccount(account, model.RememberMe);
        return RedirectToRoleHome(requiredRole);
    }

    private async Task SignInAccount(Account account, bool rememberMe)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, account.Id.ToString()),
            new(ClaimTypes.Name, account.FullName),
            new(ClaimTypes.Email, account.Email),
            new(ClaimTypes.Role, account.Role)
        };
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = rememberMe, AllowRefresh = true });
    }

    private IActionResult RedirectForCurrentRole() => RedirectToRoleHome(User.FindFirstValue(ClaimTypes.Role));

    private IActionResult RedirectToRoleHome(string? role) => role == AccountRoles.Admin
        ? RedirectToAction("Index", "Admin")
        : RedirectToAction("Orders", "Home");
}
