using OrderFlow.ConsoleClient.Models;

namespace OrderFlow.ConsoleClient.Services;

// ─────────────────────────────────────────────────────────────────────────────
// CartService.cs — manages cart in memory (client-side only)
//
// Why client-side cart?
//   The API has no cart endpoint. Cart is a temporary state that only matters
//   until the customer places an order. Keeping it here avoids unnecessary
//   API calls for every "add to cart" action.
//
// Interview answer:
//   "I managed the cart on the client side to keep the backend focused on
//    order processing. Only the final checkout is sent to the API."
// ─────────────────────────────────────────────────────────────────────────────

public sealed class CartService
{
    // Internal list — only accessible via the Items property (read-only)
    private readonly List<CartItem> _items = new();

    // Read-only view of cart — outside code can read but not modify directly
    public IReadOnlyList<CartItem> Items => _items;

    // Quick check — used in ConsoleFlow to show/hide cart options
    public bool IsEmpty => _items.Count == 0;

    // Total order value — sum of all item subtotals
    // Subtotal on CartItem is computed: UnitPrice × Quantity
    public decimal TotalAmount => _items.Sum(x => x.Subtotal);

    // Add product to cart or increase quantity if already present
    // This handles the case where customer adds the same product twice
    public void AddOrUpdateItem(ProductDto product, int quantity)
    {
        var existing = _items.FirstOrDefault(x => x.ProductId == product.Id);

        if (existing is null)
        {
            // New product — add as new cart item
            _items.Add(new CartItem
            {
                ProductId   = product.Id,
                ProductName = product.Name,
                UnitPrice   = product.Price,
                Quantity    = quantity
            });
            return;
        }

        // Already in cart — just increase quantity
        existing.Quantity += quantity;
    }

    // Remove a specific product from cart by its ID
    // Returns true if found and removed, false if not found
    public bool RemoveItem(int productId)
    {
        var item = _items.FirstOrDefault(x => x.ProductId == productId);
        if (item is null) return false;

        _items.Remove(item);
        return true;
    }

    // Empty the entire cart — called after checkout or logout
    public void Clear() => _items.Clear();
}
