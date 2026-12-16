using FluentValidation;
using Microsoft.AspNetCore.Mvc.Filters;
using SalonMitra.Web.Areas.Owner.Controllers;
using SalonMitra.Web.Areas.SuperAdmin.Controllers;
using SalonMitra.Web.Controllers;

namespace SalonMitra.Web.Validators;

// Rules that look at more than one field, or that annotations cannot say. The annotations on the input classes still apply.

public class BranchInputValidator : AbstractValidator<BranchInput>
{
    public BranchInputValidator()
    {
        RuleFor(x => x.ClosesAt).GreaterThan(x => x.OpensAt).WithMessage("The branch must close after it opens.");
        RuleFor(x => x.Phone).Matches(@"^\+?[0-9 \-]{6,20}$").When(x => !string.IsNullOrWhiteSpace(x.Phone)).WithMessage("Enter a valid phone number.");
    }
}

public class ProductInputValidator : AbstractValidator<ProductInput>
{
    public ProductInputValidator()
    {
        RuleFor(x => x.MaximumStock).GreaterThanOrEqualTo(x => x.MinimumStock).When(x => x.MaximumStock > 0).WithMessage("Maximum stock cannot be below the low stock level.");
        RuleFor(x => x.Barcode).Matches(@"^[A-Za-z0-9\-_.]+$").When(x => !string.IsNullOrWhiteSpace(x.Barcode)).WithMessage("A barcode can have letters, numbers, dash, dot and underscore only.");
        RuleFor(x => x.Sku).Matches(@"^[A-Za-z0-9\-_./ ]+$").WithMessage("A SKU can have letters, numbers, spaces, dash, dot, slash and underscore only.");
    }
}

public class CustomerInputValidator : AbstractValidator<CustomerInput>
{
    public CustomerInputValidator()
    {
        RuleFor(x => x.DateOfBirth).Must(d => d is null || (d.Value.Year >= 1900 && d.Value <= DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)))).WithMessage("Check the date of birth.");
        RuleFor(x => x.Anniversary).Must(d => d is null || (d.Value.Year >= 1900 && d.Value <= DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)))).WithMessage("Check the anniversary date.");
    }
}

public class PlanInputValidator : AbstractValidator<PlanInput>
{
    public PlanInputValidator()
    {
        RuleFor(x => x.ValidityDays).NotNull().When(x => x.Cycle == SalonMitra.Domain.Enums.BillingCycle.Custom).WithMessage("A custom plan needs the number of days.");
        RuleFor(x => x.Features).NotEmpty().WithMessage("Choose at least one feature for the plan.");
    }
}

public class SalonInputValidator : AbstractValidator<SalonInput>
{
    public SalonInputValidator()
    {
        RuleFor(x => x.Slug).Matches("^[a-z0-9]+(-[a-z0-9]+)*$").WithMessage("The web address can have small letters, numbers and single hyphens only.");
        RuleFor(x => x.OwnerPassword).MinimumLength(10).WithMessage("Use a password of at least 10 characters.");
    }
}

/// <summary>Runs every FluentValidation validator that matches an action's inputs, and reports into ModelState like annotations do.</summary>
public class FluentValidationFilter(IServiceProvider services) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        foreach (var argument in context.ActionArguments.Values.Where(a => a is not null))
        {
            if (services.GetService(typeof(IValidator<>).MakeGenericType(argument!.GetType())) is not IValidator validator) continue;
            var result = await validator.ValidateAsync(new ValidationContext<object>(argument));
            foreach (var failure in result.Errors) context.ModelState.AddModelError(failure.PropertyName, failure.ErrorMessage);
        }
        await next();
    }
}
