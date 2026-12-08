using FluentValidation;

namespace TaskManager.Application.Users.Login;

/// <summary>
/// Requires both values and bounds their length, which also bounds the cost of verification. Registration rules
/// such as the email format are not repeated: a login only has to match an account.
/// </summary>
public sealed class LoginQueryValidator : AbstractValidator<LoginQuery>
{
    public LoginQueryValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(query => query.Email == null ? "" : query.Email.Trim())
            .NotEmpty().WithMessage("Email is required.")
            .MaximumLength(UserInputRules.EmailMaxLength)
            .WithMessage($"Email must be at most {UserInputRules.EmailMaxLength} characters.")
            .OverridePropertyName(nameof(LoginQuery.Email));

        RuleFor(query => query.Password)
            .Must(password => !string.IsNullOrEmpty(password)).WithMessage("Password is required.")
            .MaximumLength(UserInputRules.PasswordMaxLength)
            .WithMessage($"Password must be at most {UserInputRules.PasswordMaxLength} characters.");
    }
}
