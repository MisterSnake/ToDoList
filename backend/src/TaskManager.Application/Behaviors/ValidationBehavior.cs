using FluentValidation;
using MediatR;

namespace TaskManager.Application.Behaviors;

/// <summary>Runs every validator registered for a request before its handler is invoked.</summary>
public sealed class ValidationBehavior<TRequest, TResponse>(IEnumerable<IValidator<TRequest>> validators)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var failures = new List<FluentValidation.Results.ValidationFailure>();

        // Sequential on purpose: validators may share a scoped dependency that is not thread-safe.
        foreach (var validator in validators)
        {
            // A context per validator: a context accumulates failures, so sharing one would duplicate them.
            var result = await validator.ValidateAsync(new ValidationContext<TRequest>(request), cancellationToken);
            failures.AddRange(result.Errors);
        }

        return failures.Count == 0
            ? await next(cancellationToken)
            : throw new ValidationException(failures);
    }
}
