using System.Text.Json;

namespace OrderFlow.ConsoleClient.Services;

// Reads configuration from appsettings.json at startup
// Provides ApiBaseUrl and SellerRegistryFile path to the rest of the app
public sealed class AppConfig
{
    public string ApiBaseUrl         { get; set; } = "https://localhost:7270/";
    public string SellerRegistryFile { get; set; } = "seller-registry.json";

    public static AppConfig Load()
    {
        var config   = new AppConfig();
        var filePath = Path.Combine(AppContext.BaseDirectory, "appsettings.json");

        if (!File.Exists(filePath)) return config;

        try
        {
            var json     = File.ReadAllText(filePath);
            using var doc = JsonDocument.Parse(json);
            var root     = doc.RootElement;

            if (root.TryGetProperty("ApiBaseUrl", out var baseUrl))
                config.ApiBaseUrl = baseUrl.GetString() ?? config.ApiBaseUrl;

            if (root.TryGetProperty("SellerRegistryFile", out var regFile))
                config.SellerRegistryFile = regFile.GetString() ?? config.SellerRegistryFile;
        }
        catch { /* use defaults */ }

        return config;
    }
}
