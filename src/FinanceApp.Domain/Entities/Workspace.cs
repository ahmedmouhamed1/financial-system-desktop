using System.Text.Json;
using FinanceApp.Domain.Common;

namespace FinanceApp.Domain.Entities;

/// <summary>Section 7: one workspace per installation tenant; exactly one Host (its creator).</summary>
public sealed class Workspace : Entity
{
    private static readonly JsonSerializerOptions SettingsSerializerOptions = new(JsonSerializerDefaults.Web);

    public string Name { get; set; } = string.Empty;

    /// <summary>Short code typed on the login screen (FR-AUTH-2). Unique across the installation.</summary>
    public string Code { get; set; } = string.Empty;

    public string CurrencyCode { get; set; } = "EGP";

    public string CurrencySymbol { get; set; } = "ج.م";

    public Guid HostUserId { get; set; }

    /// <summary>FR-SET preferences, persisted as JSON per Section 7.</summary>
    public string SettingsJson { get; set; } = "{}";

    public WorkspaceSettings GetSettings()
    {
        try
        {
            return JsonSerializer.Deserialize<WorkspaceSettings>(SettingsJson, SettingsSerializerOptions)
                   ?? new WorkspaceSettings();
        }
        catch (JsonException)
        {
            return new WorkspaceSettings();
        }
    }

    public void SetSettings(WorkspaceSettings settings) =>
        SettingsJson = JsonSerializer.Serialize(settings, SettingsSerializerOptions);

    public static string NormalizeCode(string code) => code.Trim().ToUpperInvariant();
}

/// <summary>FR-SET-1: per-workspace preferences.</summary>
public sealed class WorkspaceSettings
{
    /// <summary>"en" or "ar".</summary>
    public string Language { get; set; } = "en";

    /// <summary>"light" or "dark".</summary>
    public string Theme { get; set; } = "light";

    public string DateFormat { get; set; } = "dd/MM/yyyy";

    public decimal DefaultLowStockThreshold { get; set; } = 5m;

    /// <summary>FR-OUT-2: when false, Staff cannot change a line's unit price.</summary>
    public bool AllowStaffPriceOverride { get; set; }

    /// <summary>Section 9: Western digits (false) or Arabic-Indic digits (true).</summary>
    public bool UseArabicIndicDigits { get; set; }
}
