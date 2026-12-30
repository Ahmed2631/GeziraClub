using System.Security.Claims;
using GeziraClubDine.Data;
using GeziraClubDine.Filters;
using GeziraClubDine.Models;
using GeziraClubDine.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GeziraClubDine.Controllers;

[GracefulAntiforgeryFilter]
public class AccountController : Controller
{
    private readonly AppDbContext _db;
    private readonly IPasswordHashingService _passwordHasher;

    public AccountController(AppDbContext db, IPasswordHashingService passwordHasher)
    {
        _db = db;
        _passwordHasher = passwordHasher;
    }

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            if (User.IsInRole("ClubAdmin"))
            {
                if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                    return Redirect(returnUrl);
                return Redirect("/admin/admin/club");
            }

            if (User.IsInRole("RestaurantAdmin"))
            {
                if (!string.IsNullOrEmpty(returnUrl) &&
                    Url.IsLocalUrl(returnUrl) &&
                    returnUrl.StartsWith("/venue", StringComparison.OrdinalIgnoreCase))
                {
                    return Redirect(returnUrl);
                }
                return Redirect("/venue");
            }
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

        var trimmedEmail = model.Email.Trim();
        var normalizedEmail = trimmedEmail.ToUpperInvariant();

        // 1. Check Club Admin account (hashed password)
        var adminUser = await _db.AdminUsers
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail && u.IsActive);

        if (adminUser != null && _passwordHasher.VerifyPassword(model.Password, adminUser.PasswordHash))
        {
            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, $"admin:{adminUser.Id}"),
                new(ClaimTypes.Name, adminUser.Email),
                new(ClaimTypes.Email, adminUser.Email),
                new(ClaimTypes.Role, "ClubAdmin")
            };

            await SignInClaimsAsync(claims);

            if (!string.IsNullOrEmpty(returnUrl) &&
                Url.IsLocalUrl(returnUrl) &&
                !returnUrl.StartsWith("/venue", StringComparison.OrdinalIgnoreCase))
            {
                return Redirect(returnUrl);
            }
            return Redirect("/admin/admin/club");
        }

        // 2. Check Restaurant / Cafe Admin account (hashed password)
        var venueAccount = await _db.VenueAccounts
            .AsNoTracking()
            .Include(a => a.Restaurant)
            .FirstOrDefaultAsync(a => a.NormalizedEmail == normalizedEmail && a.IsActive);

        if (venueAccount?.Restaurant != null &&
            _passwordHasher.VerifyPassword(model.Password, venueAccount.PasswordHash))
        {
            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, $"venue:{venueAccount.Id}"),
                new(ClaimTypes.Name, venueAccount.Email),
                new(ClaimTypes.Email, venueAccount.Email),
                new(ClaimTypes.Role, "RestaurantAdmin"),
                new("RestaurantId", venueAccount.RestaurantId.ToString()),
                new("RestaurantName", venueAccount.Restaurant.Name)
            };

            await SignInClaimsAsync(claims);

            if (!string.IsNullOrEmpty(returnUrl) &&
                Url.IsLocalUrl(returnUrl) &&
                returnUrl.StartsWith("/venue", StringComparison.OrdinalIgnoreCase))
            {
                return Redirect(returnUrl);
            }
            return Redirect("/venue");
        }

        ModelState.AddModelError(string.Empty, "The email or password entered is incorrect. Please try again.");
        return View(model);
    }

    [HttpGet]
    public IActionResult AccessDenied()
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction("Index", "Home");
    }

    private Task SignInClaimsAsync(List<Claim> claims)
    {
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        return HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity));
    }
}
