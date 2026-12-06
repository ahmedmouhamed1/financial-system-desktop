namespace FinanceApp.Api.Middleware;

using System.Reflection;
using System.Text.Json;
using FinanceApp.Application.Abstractions;
using FinanceApp.Application.Common;
using FinanceApp.Domain.Common;

/// <summary>
/// Section 8 error contract: every failure returns { code, message, details } with a stable code and
/// a message in the language of the Accept-Language header.
/// </summary>
public sealed class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, IMessageLocalizer localizer, ICurrentUser currentUser)
    {
        try
        {
            await _next(context);
        }
        catch (Exception exception)
        {
            await HandleAsync(context, exception, localizer, currentUser);
        }
    }

    private async Task HandleAsync(
        HttpContext context,
        Exception exception,
        IMessageLocalizer localizer,
        ICurrentUser currentUser)
    {
        if (context.Response.HasStarted)
        {
            _logger.LogError(exception, "Response already started; cannot write the error envelope.");
            return;
        }

        var language = currentUser.Language;

        var (status, code, message, details) = exception switch
        {
            DomainRuleException domain => (
                StatusCodes.Status422UnprocessableEntity,
                domain.Code,
                ResolveMessage(localizer, domain.Code, language, domain.Details) ?? domain.Message,
                domain.Details),

            ValidationAppException validation => (
                StatusCodes.Status400BadRequest,
                ErrorCodes.ValidationFailed,
                localizer.Get(ErrorCodes.ValidationFailed, language),
                new { errors = validation.Errors }),

            NotFoundAppException notFound => (
                StatusCodes.Status404NotFound,
                notFound.Code,
                ResolveMessage(localizer, notFound.Code, language, null) ?? notFound.Message,
                null),

            ForbiddenAppException forbidden => (
                StatusCodes.Status403Forbidden,
                forbidden.Code,
                ResolveMessage(localizer, forbidden.Code, language, forbidden.Details) ?? forbidden.Message,
                forbidden.Details),

            UnauthorizedAppException unauthorized => (
                StatusCodes.Status401Unauthorized,
                unauthorized.Code,
                ResolveMessage(localizer, unauthorized.Code, language, null) ?? unauthorized.Message,
                null),

            ConflictAppException conflict => (
                StatusCodes.Status409Conflict,
                conflict.Code,
                ResolveMessage(localizer, conflict.Code, language, conflict.Details) ?? conflict.Message,
                conflict.Details),

            UnauthorizedAccessException => (
                StatusCodes.Status401Unauthorized,
                ErrorCodes.Unauthorized,
                localizer.Get(ErrorCodes.Unauthorized, language),
                null),

            Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException concurrency => (
                StatusCodes.Status409Conflict,
                ErrorCodes.ConcurrencyConflict,
                localizer.Get(ErrorCodes.ConcurrencyConflict, language),
                null),

            JsonException json => (
                StatusCodes.Status400BadRequest,
                ErrorCodes.ValidationFailed,
                localizer.Get(ErrorCodes.ValidationFailed, language),
                new { errors = new Dictionary<string, string[]> { ["body"] = new[] { json.Message } } }),

            _ => (
                StatusCodes.Status500InternalServerError,
                ErrorCodes.Unexpected,
                localizer.Get(ErrorCodes.Unexpected, language),
                null),
        };

        if (status >= StatusCodes.Status500InternalServerError)
        {
            _logger.LogError(exception, "Unhandled exception on {Method} {Path}", context.Request.Method, context.Request.Path);
        }
        else
        {
            _logger.LogInformation(
                "Request {Method} {Path} failed with {Status} {Code}",
                context.Request.Method,
                context.Request.Path,
                status,
                code);
        }

        context.Response.Clear();
        context.Response.StatusCode = status;
        context.Response.ContentType = "application/json; charset=utf-8";

        var payload = JsonSerializer.Serialize(
            new { code, message, details },
            new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull });

        await context.Response.WriteAsync(payload, context.RequestAborted);
    }

    /// <summary>
    /// Uses the localized template when the code has one; arguments come from the detail object's
    /// properties in declaration order, which is how the domain builds them (for example item name,
    /// item code, available quantity for STOCK_INSUFFICIENT).
    /// </summary>
    private static string? ResolveMessage(IMessageLocalizer localizer, string code, string language, object? details)
    {
        var template = localizer.Get(code, language);
        if (string.IsNullOrEmpty(template) || string.Equals(template, code, StringComparison.Ordinal))
        {
            return null;
        }

        if (!template.Contains('{', StringComparison.Ordinal))
        {
            return template;
        }

        var arguments = ExtractArguments(details);
        return arguments.Length == 0 ? null : localizer.Get(code, language, arguments);
    }

    private static object?[] ExtractArguments(object? details)
    {
        if (details is null)
        {
            return [];
        }

        var properties = details.GetType()
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .OrderBy(p => p.MetadataToken)
            .Select(p => p.GetValue(details))
            .ToArray();

        return properties;
    }
}
