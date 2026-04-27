using System.Text.Json;

namespace OrderFlow.ConsoleClient.Services;

// ─────────────────────────────────────────────────────────────────────────────
// SellerRegistry.cs — simulates seller ownership using a local JSON file
//
// Why this exists:
//   Your Web API has no seller entity or authentication system.
//   To still demonstrate who "owns" which products (for update/delete checks),
//   we store a mapping of sellerEmail → List<productId> in a local JSON file.
//
// Structure of seller-registry.json:
//   {
//     "seller@example.com": [1, 2, 5],
//     "another@example.com": [3, 4]
//   }
//
// Interview answer:
//   "Since the backend had no seller system, I simulated product ownership
//    with a lightweight local JSON registry. This kept the backend clean
//    while still demonstrating the concept."
// ─────────────────────────────────────────────────────────────────────────────

public sealed class SellerRegistry
{
    private readonly string _filePath;

    // In-memory dictionary: email → list of owned product IDs
    private readonly Dictionary<string, List<int>> _sellerProducts;

    private readonly JsonSerializerOptions _jsonOptions = new() { WriteIndented = true };

    public SellerRegistry(string fileName)
    {
        _filePath = Path.Combine(AppContext.BaseDirectory, fileName);
        _sellerProducts = Load(); // load from file on startup
    }

    // Normalize email to avoid case mismatch issues
    // "Seller@Gmail.com" and "seller@gmail.com" are treated as the same seller
    public string NormalizeEmail(string email) =>
        email.Trim().ToLowerInvariant();

    // Register seller if not already in registry
    // Called on every seller login — safe to call multiple times
    public void EnsureSeller(string sellerEmail)
    {
        sellerEmail = NormalizeEmail(sellerEmail);

        if (!_sellerProducts.ContainsKey(sellerEmail))
        {
            _sellerProducts[sellerEmail] = new List<int>();
            Save(); // persist to file
        }
    }

    // Record that this seller created a product
    // Called after POST /api/products succeeds
    public void AddProduct(string sellerEmail, int productId)
    {
        sellerEmail = NormalizeEmail(sellerEmail);
        EnsureSeller(sellerEmail);

        if (!_sellerProducts[sellerEmail].Contains(productId))
        {
            _sellerProducts[sellerEmail].Add(productId);
            Save();
        }
    }

    // Check if seller owns a product — used before update/delete
    public bool OwnsProduct(string sellerEmail, int productId)
    {
     
        sellerEmail = NormalizeEmail(sellerEmail);

        // Fallback — if registry file doesn't exist, allow all operations
        if (!File.Exists(_filePath))
            return true;

        return _sellerProducts.TryGetValue(sellerEmail, out var ids)
               && ids.Contains(productId);
    }
    

    // Get all product IDs owned by this seller
    // Used to mark "[YOURS]" in the products list
    public List<int> GetOwnedProductIds(string sellerEmail)
    {
        sellerEmail = NormalizeEmail(sellerEmail);
        return _sellerProducts.TryGetValue(sellerEmail, out var ids)
            ? new List<int>(ids)
            : new List<int>();
    }

    // Remove product from seller's ownership list after delete
    public void RemoveProduct(string sellerEmail, int productId)
    {
        sellerEmail = NormalizeEmail(sellerEmail);

        if (_sellerProducts.TryGetValue(sellerEmail, out var ids))
        {
            ids.Remove(productId);
            Save();
        }
    }

    // Load registry from JSON file — called once on startup
    private Dictionary<string, List<int>> Load()
    {
        try
        {
            if (!File.Exists(_filePath))
                return new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);

            var json = File.ReadAllText(_filePath);
            return JsonSerializer.Deserialize<Dictionary<string, List<int>>>(json, _jsonOptions)
                   ?? new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
        }
        catch
        {
            return new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
        }
    }

    // Save current state to JSON file
    private void Save()
    {
        var json = JsonSerializer.Serialize(_sellerProducts, _jsonOptions);
        File.WriteAllText(_filePath, json);
    }
}
