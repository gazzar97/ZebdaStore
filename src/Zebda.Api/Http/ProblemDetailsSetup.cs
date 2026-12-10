using System.Diagnostics;
using Microsoft.Extensions.Options;

namespace Zebda.Api.Http;

/// <summary>RFC 9457 Problem Details with <c>code</c>, <c>traceId</c> and an Arabic <c>title</c> (docs/06 §1.1).</summary>
public static class ProblemDetailsSetup
{
    public const string CodeKey = "code";

    public const string TraceIdKey = "traceId";

    public static IServiceCollection AddZebdaProblemDetails(this IServiceCollection services)
    {
        services.AddOptions<ErrorsOptions>()
            .BindConfiguration(ErrorsOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
        {
            var problem = context.ProblemDetails;
            var http = context.HttpContext;
            var status = problem.Status ?? http.Response.StatusCode;

            var code = problem.Extensions.TryGetValue(CodeKey, out var value) ? value as string : null;
            if (code is null && CommonErrors.ForStatus(status) is { } common)
            {
                code = common.Code;
                problem.Extensions[CodeKey] = code;
                problem.Title = common.Title;
            }

            if (status >= StatusCodes.Status500InternalServerError)
            {
                // Never expose exception details.
                problem.Detail = null;
                problem.Title = CommonErrors.InternalError.Title;
            }

            if (code is not null)
            {
                var baseUri = http.RequestServices.GetRequiredService<IOptions<ErrorsOptions>>().Value.TypeBaseUri;
                problem.Type = baseUri.EndsWith('/') ? baseUri + code : $"{baseUri}/{code}";
            }

            problem.Extensions.Remove("exception");
            problem.Extensions[TraceIdKey] = Activity.Current?.Id ?? http.TraceIdentifier;
        });

        return services;
    }
}
