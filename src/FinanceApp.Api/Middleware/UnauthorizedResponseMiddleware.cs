namespace FinanceApp.Api.Middleware;

using System.Text.Json;
using FinanceApp.Application.Abstractions;

/// <summary>Replaces the framework's empty 401 with the Section 8 error envelope.</summary>
public sealed class UnauthorizedResponseMiddleware
{
    private readonly RequestDelegate _next;

    public UnauthorizedResponseMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext context, IMessageLocalizer localizer)
    {
        await _next(context);

        if (context.Response.StatusCode == StatusCodes.Status401Unauthorized && !context.Response.HasStarted)
        {
            context.Response.ContentType = "application/json; charset=utf-8";
            var language = context.Request.Headers.AcceptLanguage.ToString();
            var payload = JsonSerializer.Serialize(new
            {
                code = Domain.Common.ErrorCodes.Unauthorized,
                message = localizer.Get(Domain.Common.ErrorCodes.Unauthorized, language),
            });
            await context.Response.WriteAsync(payload);
        }
    }
}
