using OrderFlow.ConsoleClient.Services;

// ─────────────────────────────────────────────────────────────────────────────
// Program.cs — entry point, wires everything together
//
// 1. Load config (API base URL, seller registry file path)
// 2. Create HttpClient with SSL bypass (needed for localhost dev certificates)
// 3. Create all services
// 4. Start the console app loop
// ─────────────────────────────────────────────────────────────────────────────

Console.OutputEncoding = System.Text.Encoding.UTF8; // enables ✔ ✘ ⚠ symbols

var config = AppConfig.Load();

// SSL bypass handler — required for local development with self-signed certificates
// Without this, HTTPS calls to localhost will throw certificate validation errors
// In production this would be removed
var handler = new HttpClientHandler
{
    ServerCertificateCustomValidationCallback =
        HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
};

using var httpClient = new HttpClient(handler)
{
    BaseAddress = new Uri(config.ApiBaseUrl)
};

// Wire up all services — same pattern as DI in your Web API (constructor injection)
var apiClient      = new ApiClient(httpClient);
var sellerRegistry = new SellerRegistry(config.SellerRegistryFile);
var cartService    = new CartService();
var app            = new ConsoleFlow(apiClient, sellerRegistry, cartService);

// Start the app — runs until user selects Exit
await app.RunAsync();
