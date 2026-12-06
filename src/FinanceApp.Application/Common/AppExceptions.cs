namespace FinanceApp.Application.Common;

/// <summary>HTTP 400 with per-field validation messages (Section 8).</summary>
public sealed class ValidationAppException : Exception
{
    public ValidationAppException(IDictionary<string, string[]> errors)
        : base("One or more validation errors occurred.")
    {
        Errors = errors;
    }

    public IDictionary<string, string[]> Errors { get; }
}

/// <summary>HTTP 404. Workspace isolation deliberately answers 404 for foreign data (acceptance criterion 7).</summary>
public sealed class NotFoundAppException : Exception
{
    public NotFoundAppException(string message = "The requested resource was not found.", string? code = null)
        : base(message)
    {
        Code = code ?? Domain.Common.ErrorCodes.NotFound;
    }

    public string Code { get; }
}

/// <summary>HTTP 401. Used when credentials, a session or a refresh token are not valid.</summary>
public sealed class UnauthorizedAppException : Exception
{
    public UnauthorizedAppException(string code, string message)
        : base(message)
    {
        Code = code;
    }

    public string Code { get; }
}

/// <summary>HTTP 403.</summary>
public sealed class ForbiddenAppException : Exception
{
    public ForbiddenAppException(string message = "You do not have permission to perform this action.", string? code = null, object? details = null)
        : base(message)
    {
        Code = code ?? Domain.Common.ErrorCodes.Forbidden;
        Details = details;
    }

    /// <summary>Specific code such as USER_PENDING_APPROVAL, so the UI can show the right message.</summary>
    public string Code { get; }

    /// <summary>Optional structured context used to fill localized message placeholders.</summary>
    public object? Details { get; }
}

/// <summary>HTTP 409.</summary>
public sealed class ConflictAppException : Exception
{
    public ConflictAppException(string code, string message, object? details = null)
        : base(message)
    {
        Code = code;
        Details = details;
    }

    public string Code { get; }

    public object? Details { get; }
}

/// <summary>Thrown when a request body fails a simple guard check before reaching a use case.</summary>
public static class Guard
{
    public static string Required(string? value, string field, int maxLength = 0)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ValidationAppException(new Dictionary<string, string[]>
            {
                [field] = new[] { "This field is required." },
            });
        }

        var trimmed = value.Trim();
        if (maxLength > 0 && trimmed.Length > maxLength)
        {
            throw new ValidationAppException(new Dictionary<string, string[]>
            {
                [field] = new[] { $"This field cannot exceed {maxLength} characters." },
            });
        }

        return trimmed;
    }

    public static decimal Positive(decimal value, string field)
    {
        if (value <= 0)
        {
            throw new ValidationAppException(new Dictionary<string, string[]>
            {
                [field] = new[] { "The value must be greater than zero." },
            });
        }

        return value;
    }

    public static decimal NotNegative(decimal value, string field)
    {
        if (value < 0)
        {
            throw new ValidationAppException(new Dictionary<string, string[]>
            {
                [field] = new[] { "The value cannot be negative." },
            });
        }

        return value;
    }
}
