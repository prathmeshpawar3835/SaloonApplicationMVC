using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Identity;
using SalonMitra.Infrastructure.Services;
using SalonMitra.Web.Areas.SuperAdmin.Controllers;

namespace SalonMitra.Web.Controllers;

public record SignupScreen(SalonInput Input, IReadOnlyList<SubscriptionPlan> Plans);

/// <summary>Salons register themselves on a free trial, when the platform allows it.</summary>
public class SignupController(AppDbContext db, OnboardingService onboarding, SignInManager<AppUser> signIn, UserManager<AppUser> users, IConfiguration config) : Controller
{
    private bool Allowed => config["App:AllowSignup"] is "true" or "True" or "1" or "yes";

    private async Task<SignupScreen> ScreenAsync(SalonInput input) =>
        new(input, await db.Plans.AsNoTracking().Where(p => p.IsActive && p.TrialDays > 0).OrderBy(p => p.DisplayOrder).ToListAsync());

    [HttpGet]
    public async Task<IActionResult> Index() => Allowed ? View(await ScreenAsync(new SalonInput())) : View("Closed");

    [HttpPost, EnableRateLimiting("login")]
    public async Task<IActionResult> Index(SalonInput input)
    {
        if (!Allowed) return NotFound();
        input.Trial = true;
        if (ModelState.IsValid)
        {
            // Only a plan that offers a trial can be taken here.
            if (!await db.Plans.AnyAsync(p => p.Id == input.PlanId && p.IsActive && p.TrialDays > 0)) ModelState.AddModelError("", "Choose a plan.");
            else
            {
                try
                {
                    await onboarding.RegisterAsync(new NewSalon(input.Name, input.Slug, input.OwnerName, input.OwnerEmail, input.OwnerPassword, input.BranchName, input.PlanId, true));
                    var user = await users.FindByEmailAsync(input.OwnerEmail.Trim());
                    await signIn.SignInAsync(user!, isPersistent: false);
                    return RedirectToAction("Index", "Setup", new { area = "Owner" });
                }
                catch (BusinessException ex) { ModelState.AddModelError("", ex.Message); }
            }
        }
        return View(await ScreenAsync(input));
    }
}
