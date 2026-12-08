using FluentValidation;

namespace TaskManager.Application.Users.Register;

/// <summary>Checks only the input, never the database, so a rejection says nothing about existing accounts.</summary>
public sealed class RegisterUserCommandValidator : AbstractValidator<RegisterUserCommand>
{
    public RegisterUserCommandValidator()
    {
        // One message per field: each rule chain stops at its first failure.
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(command => Trimmed(command.Email))
            .NotEmpty().WithMessage("Email is required.")
            .MaximumLength(UserInputRules.EmailMaxLength)
            .WithMessage($"Email must be at most {UserInputRules.EmailMaxLength} characters.")
            .Matches(UserInputRules.EmailFormat()).WithMessage("Email must be a valid email address.")
            .OverridePropertyName(nameof(RegisterUserCommand.Email));

        RuleFor(command => Trimmed(command.DisplayName))
            .NotEmpty().WithMessage("Display name is required.")
            .MaximumLength(UserInputRules.DisplayNameMaxLength)
            .WithMessage($"Display name must be at most {UserInputRules.DisplayNameMaxLength} characters.")
            .OverridePropertyName(nameof(RegisterUserCommand.DisplayName));

        // Not NotEmpty, which would reject a password made of spaces: no composition rules apply.
        RuleFor(command => command.Password)
            .Must(password => !string.IsNullOrEmpty(password)).WithMessage("Password is required.")
            .Length(UserInputRules.PasswordMinLength, UserInputRules.PasswordMaxLength)
            .WithMessage(
                $"Password must be between {UserInputRules.PasswordMinLength} and "
                + $"{UserInputRules.PasswordMaxLength} characters.");
    }

    private static string Trimmed(string? value) => value?.Trim() ?? "";
}
