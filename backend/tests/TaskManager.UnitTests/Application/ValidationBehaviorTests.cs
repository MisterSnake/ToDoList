using Bogus;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TaskManager.Application;
using TaskManager.Application.Behaviors;
using ValidationException = FluentValidation.ValidationException;

namespace TaskManager.UnitTests.Application;

public class ValidationBehaviorTests
{
    private readonly Faker _faker = new();
    private int _handlerCalls;

    [Fact]
    public async Task Valid_request_reaches_the_handler()
    {
        var behavior = BehaviorWith(new NameValidator(), new QuantityValidator());
        var request = new SampleRequest(_faker.Commerce.ProductName(), _faker.Random.Int(1, 100));

        var response = await behavior.Handle(request, Next, TestContext.Current.CancellationToken);

        response.ShouldBe("handled");
        _handlerCalls.ShouldBe(1);
    }

    [Fact]
    public async Task Request_without_validators_reaches_the_handler()
    {
        var behavior = BehaviorWith();

        await behavior.Handle(new SampleRequest("", 0), Next, TestContext.Current.CancellationToken);

        _handlerCalls.ShouldBe(1);
    }

    [Fact]
    public async Task Invalid_request_throws_with_the_failures_of_every_validator_and_skips_the_handler()
    {
        var behavior = BehaviorWith(new NameValidator(), new QuantityValidator());
        var request = new SampleRequest(string.Empty, -_faker.Random.Int(1, 100));

        var exception = await Should.ThrowAsync<ValidationException>(
            () => behavior.Handle(request, Next, TestContext.Current.CancellationToken));

        exception.Errors.Select(error => error.PropertyName)
            .ShouldBe([nameof(SampleRequest.Name), nameof(SampleRequest.Quantity)], ignoreOrder: true);
        _handlerCalls.ShouldBe(0);
    }

    [Fact]
    public void AddApplication_registers_the_validation_behavior_in_the_pipeline()
    {
        var services = new ServiceCollection();

        services.AddApplication(new ConfigurationBuilder().Build());

        services.ShouldContain(descriptor =>
            descriptor.ServiceType == typeof(IPipelineBehavior<,>) &&
            descriptor.ImplementationType == typeof(ValidationBehavior<,>));
    }

    private static ValidationBehavior<SampleRequest, string> BehaviorWith(
        params IValidator<SampleRequest>[] validators) => new(validators);

    private Task<string> Next(CancellationToken cancellationToken)
    {
        _handlerCalls++;
        return Task.FromResult("handled");
    }

    private sealed record SampleRequest(string Name, int Quantity) : IRequest<string>;

    private sealed class NameValidator : AbstractValidator<SampleRequest>
    {
        public NameValidator() => RuleFor(request => request.Name).NotEmpty();
    }

    private sealed class QuantityValidator : AbstractValidator<SampleRequest>
    {
        public QuantityValidator() => RuleFor(request => request.Quantity).GreaterThan(0);
    }
}
