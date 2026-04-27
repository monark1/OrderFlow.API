using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using OrderFlow.ConsoleClient.Models;
using OrderFlow.ConsoleClient.Exceptions;

namespace OrderFlow.ConsoleClient.Services;

// ─────────────────────────────────────────────────────────────────────────────
// ApiClient.cs — the ONLY class that talks to OrderFlow.API
//
// Every method here = one HTTP endpoint call.
// No business logic here — just send request, receive response.
//
// Why a separate class?
//   → If the API URL or response shape changes, you only update here.
//   → ConsoleFlow never sees HttpClient directly — clean separation (SRP).
//
// Interview answer:
//   "I isolated all HTTP communication in ApiClient so the rest of
//    the app doesn't know or care how data is fetched."
// ─────────────────────────────────────────────────────────────────────────────

public sealed class ApiClient
{
    private readonly HttpClient _httpClient;

    // JSON options: case-insensitive so API's camelCase maps to our PascalCase DTOs
    // Example: API returns "orderId" → maps to OrderId property correctly
    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public ApiClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  CUSTOMER ENDPOINTS
    // ─────────────────────────────────────────────────────────────────────────

    // GET /api/customers
    // Used for login — fetch all, filter by email in ConsoleFlow
    public async Task<List<CustomerDto>> GetCustomersAsync()
    {
        return await GetAsync<List<CustomerDto>>("api/customers")
               ?? new List<CustomerDto>();
    }

    // POST /api/customers
    // Register a new customer
    public async Task<CustomerDto> CreateCustomerAsync(CreateCustomerRequest request)
    {
        return await PostAsync<CreateCustomerRequest, CustomerDto>("api/customers", request)
               ?? throw new ApiException("Customer creation failed — API returned no data.");
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  PRODUCT ENDPOINTS
    // ─────────────────────────────────────────────────────────────────────────

    // GET /api/products
    // Fetches all non-deleted products (Global Query Filter handles soft delete)
    public async Task<List<ProductDto>> GetProductsAsync()
    {
        return await GetAsync<List<ProductDto>>("api/products")
               ?? new List<ProductDto>();
    }

    // GET /api/products/{id}
    // Fetch one product by ID — used before update/delete to show current values
    public async Task<ProductDto> GetProductByIdAsync(int id)
    {
        return await GetAsync<ProductDto>($"api/products/{id}")
               ?? throw new ApiException($"Product {id} not found.", HttpStatusCode.NotFound);
    }

    // GET /api/products/low-stock?threshold={n}
    // Returns products with stock below the threshold
    public async Task<List<ProductDto>> GetLowStockProductsAsync(int threshold)
    {
        return await GetAsync<List<ProductDto>>(
                   $"api/products/low-stock?threshold={threshold}")
               ?? new List<ProductDto>();
    }

    // POST /api/products
    // Create a new product (seller flow)
    public async Task<ProductDto> CreateProductAsync(CreateProductRequest request)
    {
        return await PostAsync<CreateProductRequest, ProductDto>("api/products", request)
               ?? throw new ApiException("Product creation failed.");
    }

    // PUT /api/products/{id}
    // Update existing product (seller flow)
    public async Task<ProductDto> UpdateProductAsync(int id, CreateProductRequest request)
    {
        return await PutAsync<CreateProductRequest, ProductDto>($"api/products/{id}", request)
               ?? throw new ApiException("Product update failed.");
    }

    // DELETE /api/products/{id}
    // Soft delete — API sets IsDeleted=true, row stays in DB
    public async Task DeleteProductAsync(int id)
    {
        var response = await _httpClient.DeleteAsync($"api/products/{id}");
        await EnsureSuccessAsync(response);
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  ORDER ENDPOINTS
    // ─────────────────────────────────────────────────────────────────────────

    // POST /api/orders
    // Place a new order — sends cart items as payload
    // API deducts stock and snapshots prices internally
    public async Task<OrderDto> CreateOrderAsync(CreateOrderRequest request)
    {
        return await PostAsync<CreateOrderRequest, OrderDto>("api/orders", request)
               ?? throw new ApiException("Order creation failed.");
    }

    // GET /api/orders/{id}
    // Fetch full order detail including all items
    public async Task<OrderDto> GetOrderByIdAsync(int id)
    {
        return await GetAsync<OrderDto>($"api/orders/{id}")
               ?? throw new ApiException($"Order {id} not found.", HttpStatusCode.NotFound);
    }

    // GET /api/orders
    // Fetch all orders — used in seller dashboard
    // This endpoint was added to your API for the seller view
    public async Task<List<OrderDto>> GetAllOrdersAsync()
    {
        return await GetAsync<List<OrderDto>>("api/orders")
               ?? new List<OrderDto>();
    }

    // GET /api/customers/{id}/orders
    // Fetch orders for a specific customer — used in "My Orders"
    public async Task<List<OrderDto>> GetCustomerOrdersAsync(int customerId)
    {
        return await GetAsync<List<OrderDto>>($"api/customers/{customerId}/orders")
               ?? new List<OrderDto>();
    }

    // PATCH /api/orders/{id}/status
    // Update order status — sends integer value matching OrderStatus enum:
    //   1 = Confirmed, 2 = Shipped, 3 = Delivered
    // FIX: sends int not string — your API [FromBody] expects OrderStatus enum (int)
    public async Task UpdateOrderStatusAsync(int orderId, int newStatus)
    {
        // Serialize as plain integer — matches [FromBody] OrderStatus on API side
        var response = await _httpClient.PatchAsJsonAsync(
            $"api/orders/{orderId}/status",
            newStatus,
            _jsonOptions);

        await EnsureSuccessAsync(response);
    }

    // PATCH /api/orders/{id}/cancel
    // Cancel an order — stock is restored by API automatically
    // FIX: sends empty JSON object instead of null to avoid 400 from some middleware
    public async Task CancelOrderAsync(int orderId)
    {
        var response = await _httpClient.PatchAsJsonAsync(
            $"api/orders/{orderId}/cancel",
            new { }, // empty JSON body — not null
            _jsonOptions);

        await EnsureSuccessAsync(response);
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  GENERIC HTTP HELPERS
    //  These avoid repeating try/catch and deserialization in every method above
    // ─────────────────────────────────────────────────────────────────────────

    // Sends GET, deserializes response to T
    private async Task<T?> GetAsync<T>(string url)
    {
        var response = await _httpClient.GetAsync(url);
        await EnsureSuccessAsync(response);
        return await response.Content.ReadFromJsonAsync<T>(_jsonOptions);
    }

    // Sends POST with JSON body, deserializes response to TResponse
    private async Task<TResponse?> PostAsync<TRequest, TResponse>(
        string url, TRequest request)
    {
        var response = await _httpClient.PostAsJsonAsync(url, request, _jsonOptions);
        await EnsureSuccessAsync(response);
        return await response.Content.ReadFromJsonAsync<TResponse>(_jsonOptions);
    }

    // Sends PUT with JSON body, deserializes response to TResponse
    private async Task<TResponse?> PutAsync<TRequest, TResponse>(
        string url, TRequest request)
    {
        var response = await _httpClient.PutAsJsonAsync(url, request, _jsonOptions);
        await EnsureSuccessAsync(response);
        return await response.Content.ReadFromJsonAsync<TResponse>(_jsonOptions);
    }

    // Checks if response was successful — if not, extracts error message from
    // API's JSON error body and throws ApiException
    // This is why controllers never need try/catch — errors surface here cleanly
    private static async Task EnsureSuccessAsync(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode) return;

        var body = await response.Content.ReadAsStringAsync();
        var message = ExtractErrorMessage(body);
        throw new ApiException(message, response.StatusCode, body);
    }

    // Try to extract "error" or "message" field from API's JSON error response
    // Falls back to raw body if JSON parsing fails
    private static string ExtractErrorMessage(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
            return "API returned an empty error response.";

        try
        {
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;

            if (root.TryGetProperty("error", out var error))
                return error.GetString() ?? body;

            if (root.TryGetProperty("message", out var message))
                return message.GetString() ?? body;
        }
        catch
        {
            // JSON parse failed — return raw body as message
        }

        return body;
    }
}

// ─────────────────────────────────────────────────────────────────────────────
// ApiException — thrown when API returns a non-success status code
//
// Why a custom exception?
//   → Carries HTTP status code alongside the message
//   → ConsoleFlow can catch this specifically without catching all exceptions
//   → Keeps error handling clean and explicit
// ─────────────────────────────────────────────────────────────────────────────

