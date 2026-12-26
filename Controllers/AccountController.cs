using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using GeziraClubDine.Filters;
using GeziraClubDine.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;

namespace GeziraClubDine.Controllers;

[GracefulAntiforgeryFilter]
public class AccountController : Controller
{
    private readonly IConfiguration _config;

    public AccountController(IConfiguration config) => _config = config;

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true && User.IsInRole("ClubAdmin"))
        {
            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                return Redirect(returnUrl);
            return Redirect("/admin/admin/club");
        }

        ViewData["ReturnUrl"] = returnUrl;
        return View(new LoginViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        if (!ModelState.IsValid) return View(model);

        var adminUser = _config["AdminAuth:Username"];
        var adminPass = _config["AdminAuth:Password"];

        if (!string.IsNullOrWhiteSpace(adminUser) &&
            !string.IsNullOrEmpty(adminPass) &&
            string.Equals(model.Email.Trim(), adminUser, StringComparison.OrdinalIgnoreCase) &&
            FixedTimeStringEquals(model.Password, adminPass))
        {
            var claims = new List<Claim>
            {
                new(ClaimTypes.Name, adminUser),
                new(ClaimTypes.Role, "ClubAdmin")
            };
            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));

            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                return Redirect(returnUrl);
            return Redirect("/admin/admin/club");
        }

        ModelState.AddModelError(string.Empty, "The email or password entered is incorrect. Please try again.");
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction("Index", "Home");
    }

    private static bool FixedTimeStringEquals(string a, string b)
    {
        var aBytes = Encoding.UTF8.GetBytes(a);
        var bBytes = Encoding.UTF8.GetBytes(b);
        return CryptographicOperations.FixedTimeEquals(aBytes, bBytes);
    }
}
