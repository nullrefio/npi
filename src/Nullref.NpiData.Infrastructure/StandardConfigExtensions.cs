namespace Nullref.NpiData.Infrastructure;

/// <summary>
/// The one configuration source order every runnable in this solution uses (API, migration
/// runner, importer). Last source wins:
/// <list type="number">
/// <item><c>appsettings.json</c> — committed, secrets left empty</item>
/// <item><c>appsettings.development.json</c> — <b>Debug builds only</b>, per developer</item>
/// <item>command-line arguments</item>
/// <item>environment variables (<c>ConnectionStrings__Default</c>, …)</item>
/// </list>
/// </summary>
public static class StandardConfigExtensions
{
    public const string SettingsFile = "appsettings.json";
    public const string DevelopmentSettingsFile = "appsettings.development.json";

    public static IConfigurationBuilder StandardConfig(this IConfigurationBuilder builder, string[] args)
        => builder.StandardConfig(AppContext.BaseDirectory, args);

    public static IConfigurationBuilder StandardConfig(this IConfigurationBuilder builder, string basePath, string[] args)
    {
        builder.Sources.Clear();
        builder
            .SetBasePath(basePath)
            .AddJsonFile(SettingsFile, optional: false, reloadOnChange: false);
#if DEBUG
        // Matched case-insensitively so appsettings.Development.json (the ASP.NET Core spelling)
        // is found on case-sensitive file systems too.
        var developmentFile = Directory.Exists(basePath)
            ? Directory.EnumerateFiles(basePath, "appsettings.*.json")
                .Select(Path.GetFileName)
                .FirstOrDefault(x => string.Equals(x, DevelopmentSettingsFile, StringComparison.OrdinalIgnoreCase))
            : null;
        if (developmentFile is not null)
        {
            builder.AddJsonFile(developmentFile, optional: true, reloadOnChange: false);
        }
#endif
        return builder
            .AddCommandLine(args)
            .AddEnvironmentVariables();
    }

    /// <summary>
    /// Reads a required setting, failing fast with the key's name when it is missing or empty.
    /// </summary>
    public static string GetRequiredValue(this IConfiguration configuration, string key)
    {
        var value = configuration[key];
        return string.IsNullOrWhiteSpace(value)
            ? throw new InvalidOperationException($"{key} is not configured.")
            : value;
    }
}
