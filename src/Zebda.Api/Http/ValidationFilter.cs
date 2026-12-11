using FluentValidation;
using Zebda.Application.Common.Validation;

namespace Zebda.Api.Http;

/// <summary>Validates the <typeparamref name="TRequest"/> argument with FluentValidation before the handler runs.</summary>
public sealed class ValidationFilter<TRequest> : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        var validator = context.HttpContext.RequestServices.GetService<IValidator<TRequest>>();
        var request = context.Arguments.OfType<TRequest>().FirstOrDefault();
        if (validator is null || request is null)
        {
            return await next(context);
        }

        var result = await validator.ValidateAsync(request, context.HttpContext.RequestAborted);
        if (result.IsValid)
        {
            return await next(context);
        }

        return TypedResults.ValidationProblem(
            ValidationErrorFormatter.ToErrorDictionary(result.Errors),
            title: CommonErrors.ValidationFailed.Title,
            extensions: new Dictionary<string, object?> { [ProblemDetailsSetup.CodeKey] = CommonErrors.ValidationFailed.Code });
    }
}

public static class ValidationEndpointExtensions
{
    /// <summary>Runs <see cref="ValidationFilter{TRequest}"/> for this endpoint (400 <c>common.validation_failed</c>).</summary>
    public static RouteHandlerBuilder WithValidation<TRequest>(this RouteHandlerBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        return builder
            .AddEndpointFilter<ValidationFilter<TRequest>>()
            .ProducesValidationProblem();
    }
}

public static class ValidationHttpExtensions
{
    /// <summary>Validates <paramref name="value"/> inside a handler; returns the 400 problem or <c>null</c> when valid.</summary>
    public static async Task<IResult?> ValidateAsync<T>(this HttpContext http, T value)
    {
        ArgumentNullException.ThrowIfNull(http);

        var validator = http.RequestServices.GetService<IValidator<T>>();
        if (validator is null)
        {
            return null;
        }

        var result = await validator.ValidateAsync(value, http.RequestAborted);
        return result.IsValid
            ? null
            : TypedResults.ValidationProblem(
                ValidationErrorFormatter.ToErrorDictionary(result.Errors),
                title: CommonErrors.ValidationFailed.Title,
                extensions: new Dictionary<string, object?> { [ProblemDetailsSetup.CodeKey] = CommonErrors.ValidationFailed.Code });
    }
}
