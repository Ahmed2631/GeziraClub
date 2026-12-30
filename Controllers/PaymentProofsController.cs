using System.Security.Claims;
using GeziraClubDine.Data;
using GeziraClubDine.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GeziraClubDine.Controllers;

/// <summary>
/// Serves privately stored payment proof screenshots with strict server-side authorization:
/// - ClubAdmin: can view active proofs and soft-deleted proofs (for audit inspection).
/// - RestaurantAdmin: can ONLY view active (non-deleted) proofs for their own venue's orders.
/// - Clients/Anonymous: never allowed to access this endpoint directly.
/// </summary>
[Authorize(Roles = "ClubAdmin,RestaurantAdmin")]
[Route("payment-proofs")]
public class PaymentProofsController : Controller
{
    private readonly AppDbContext _db;
    private readonly IImageUploadService _images;

    public PaymentProofsController(AppDbContext db, IImageUploadService images)
    {
        _db = db;
        _images = images;
    }

    [HttpGet("{proofId:int}")]
    public async Task<IActionResult> ViewProof(int proofId)
    {
        var proof = await _db.PaymentProofs
            .AsNoTracking()
            .Include(p => p.ClubOrder)
            .FirstOrDefaultAsync(p => p.Id == proofId);

        if (proof?.ClubOrder == null)
            return NotFound();

        var isClubAdmin = User.IsInRole("ClubAdmin");

        // ONLY Club Admin may view soft-deleted proof images
        if (proof.IsDeleted && !isClubAdmin)
            return Forbid();

        if (!isClubAdmin)
        {
            // Strictly enforce venue ownership via claim + active VenueAccount
            var restClaim = User.FindFirstValue("RestaurantId");
            var emailClaim = User.FindFirstValue(ClaimTypes.Email) ?? User.Identity?.Name;
            if (!int.TryParse(restClaim, out var restaurantId) ||
                restaurantId <= 0 ||
                string.IsNullOrWhiteSpace(emailClaim) ||
                proof.ClubOrder.RestaurantId != restaurantId)
            {
                return Forbid();
            }

            var normalizedEmail = emailClaim.Trim().ToUpperInvariant();
            var activeAccount = await _db.VenueAccounts
                .AsNoTracking()
                .AnyAsync(a => a.RestaurantId == restaurantId && a.NormalizedEmail == normalizedEmail && a.IsActive);

            if (!activeAccount)
                return Forbid();
        }

        var physicalPath = _images.ResolvePrivatePaymentProofPath(proof.StoredFileName);
        if (physicalPath == null)
            return NotFound();

        Response.Headers.CacheControl = "no-store, no-cache, private";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return PhysicalFile(physicalPath, proof.ContentType);
    }
}
