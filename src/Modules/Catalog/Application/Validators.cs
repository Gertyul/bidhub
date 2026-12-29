using BidHub.Catalog.Domain;
using FluentValidation;

namespace BidHub.Catalog.Application;

internal sealed class CreateLotRequestValidator : AbstractValidator<CreateLotRequest>
{
    public CreateLotRequestValidator() => Include(new LotContentValidator());
}

internal sealed class UpdateLotRequestValidator : AbstractValidator<UpdateLotRequest>
{
    public UpdateLotRequestValidator()
    {
        RuleFor(x => x.Version).GreaterThan(0);
        Include(new LotContentValidator());
    }
}

internal sealed class SubmitLotRequestValidator : AbstractValidator<SubmitLotRequest>
{
    public SubmitLotRequestValidator() => RuleFor(x => x.Version).GreaterThan(0);
}

internal sealed class OrderPhotosRequestValidator : AbstractValidator<OrderPhotosRequest>
{
    public OrderPhotosRequestValidator()
    {
        RuleFor(x => x.Version).GreaterThan(0);
        RuleFor(x => x.PhotoIds)
            .Cascade(CascadeMode.Stop)
            .NotNull()
            .Must(ids => ids.Length <= LotPhoto.MaximumPerLot && ids.Distinct().Count() == ids.Length)
            .WithMessage($"'Photo Ids' must contain at most {LotPhoto.MaximumPerLot} different photos.");
    }
}

internal sealed class ApproveLotRequestValidator : AbstractValidator<ApproveLotRequest>
{
    public ApproveLotRequestValidator() => RuleFor(x => x.Submission).GreaterThan(0);
}

internal sealed class ReturnLotRequestValidator : AbstractValidator<ReturnLotRequest>
{
    public ReturnLotRequestValidator()
    {
        RuleFor(x => x.Submission).GreaterThan(0);
        RuleFor(x => x.Reason).PlainText("Reason", 10, 1000);
    }
}

internal sealed class LotContentValidator : AbstractValidator<ILotContent>
{
    private const int MaximumDescriptionLength = 5000;

    public LotContentValidator()
    {
        RuleFor(x => x.Title)
            .PlainText("Title", 3, 120)
            .Must(title => !title.Any(char.IsControl))
            .WithMessage("'Title' must be a single line without control characters.");
        RuleFor(x => x.Category)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .Must(category => Categories.Find(category) is not null)
            .WithMessage("'Category' is not a known category.");
        RuleFor(x => x.Description!)
            .PlainText("Description", 0, MaximumDescriptionLength)
            .When(x => !string.IsNullOrEmpty(x.Description));
        RuleFor(x => x.StartPriceCents!.Value)
            .Must(price => price is >= LotTerms.MinimumPriceCents and <= LotTerms.MaximumPriceCents
                && price % LotTerms.CentsPerDollar == 0)
            .WithMessage("'Start Price Cents' must be a whole number of dollars from $1 to $1,000,000.")
            .OverridePropertyName(nameof(ILotContent.StartPriceCents))
            .When(x => x.StartPriceCents is not null);
        RuleFor(x => x.EndsAt!.Value)
            .Must((lot, endsAt) => IsValidDuration(endsAt - lot.StartsAt!.Value))
            .WithMessage("The auction must last from 1 hour to 30 days.")
            .OverridePropertyName(nameof(ILotContent.EndsAt))
            .When(x => x.StartsAt is not null && x.EndsAt is not null);
        RuleFor(x => x).Custom((lot, context) =>
        {
            if (Categories.Find(lot.Category) is not { } category)
            {
                return;
            }

            foreach (var (key, message) in LotAttributes.Validate(category, lot.Attributes))
            {
                context.AddFailure($"{nameof(ILotContent.Attributes)}.{key}", message);
            }
        });
    }

    private static bool IsValidDuration(TimeSpan duration) =>
        duration >= LotTerms.MinimumDuration && duration <= LotTerms.MaximumDuration;
}

internal sealed class LotSubmissionValidator : AbstractValidator<Lot>
{
    public LotSubmissionValidator(TimeProvider timeProvider)
    {
        RuleFor(x => x.Description).NotEmpty();
        RuleFor(x => x.Photos).NotEmpty().WithMessage("Add at least one photo.");
        RuleFor(x => x.StartPriceCents).NotNull();
        RuleFor(x => x.StartsAt)
            .Cascade(CascadeMode.Stop)
            .NotNull()
            .Must(startsAt => IsValidLead(startsAt!.Value - timeProvider.GetUtcNow()))
            .WithMessage("The auction must start from 1 hour to 90 days from now.");
        RuleFor(x => x.EndsAt).NotNull();
        RuleFor(x => x).Custom((lot, context) =>
        {
            foreach (var attribute in LotAttributes.FindMissing(Categories.Find(lot.Category)!, lot.Attributes))
            {
                context.AddFailure($"{nameof(Lot.Attributes)}.{attribute.Key}", $"'{attribute.Name}' must not be empty.");
            }
        });
    }

    private static bool IsValidLead(TimeSpan lead) => lead >= LotTerms.MinimumLead && lead <= LotTerms.MaximumLead;
}

internal static class TextRules
{
    public static IRuleBuilderOptions<T, string> PlainText<T>(
        this IRuleBuilderInitial<T, string> rule,
        string name,
        int minimumLength,
        int maximumLength) =>
        rule.Cascade(CascadeMode.Stop)
            .NotEmpty()
            .Must(text => text.Trim().Length >= minimumLength && text.Trim().Length <= maximumLength)
            .WithMessage($"'{name}' must be between {minimumLength} and {maximumLength} characters.")
            .Must(text => !text.Any(IsForbidden))
            .WithMessage($"'{name}' must not contain control characters.");

    private static bool IsForbidden(char character) =>
        char.IsControl(character) && character is not ('\n' or '\r' or '\t');
}
