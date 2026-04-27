using OrderFlow.ConsoleClient.Models;
using OrderFlow.ConsoleClient.Exceptions;

namespace OrderFlow.ConsoleClient.Services;


// ─────────────────────────────────────────────────────────────────────────────
// ConsoleFlow.cs — the entire UI of the console app
//
// Think of this as the "controller" of the console app.
// It receives user input, calls ApiClient for data, and decides what screen
// to show next.
//
// Two roles exist:
//   Customer → browse products, manage cart, place/cancel orders
//   Seller   → manage products, view all orders, update order status
//
// Navigation rule: every screen returns to the one that called it.
// Cart lives in CartService (in-memory) until checkout.
// ─────────────────────────────────────────────────────────────────────────────

public sealed class ConsoleFlow
{
    // ── Dependencies injected from Program.cs ──────────────────────────────
    private readonly ApiClient _api;               // all HTTP calls go through here
    private readonly SellerRegistry _sellerRegistry; // local JSON file for seller ownership
    private readonly CartService _cartService;      // in-memory cart, cleared on logout

    public ConsoleFlow(ApiClient api, SellerRegistry sellerRegistry, CartService cartService)
    {
        _api = api;
        _sellerRegistry = sellerRegistry;
        _cartService = cartService;
    }

    // ═════════════════════════════════════════════════════════════════════════
    //  ENTRY POINT
    // ═════════════════════════════════════════════════════════════════════════

    // This is called from Program.cs — runs until user chooses Exit
    public async Task RunAsync()
    {
        while (true)
        {
            Console.Clear();
            WriteHeader("OrderFlow — E-Commerce Order Management");

            Console.WriteLine("  1. Customer");
            Console.WriteLine("  2. Seller");
            Console.WriteLine("  3. Exit");

            var choice = ReadInt("\n  Choose: ", 1, 3);

            switch (choice)
            {
                case 1: await CustomerEntryAsync(); break;
                case 2: await SellerEntryAsync();   break;
                case 3:
                    Console.WriteLine("\n  Goodbye!\n");
                    return;
            }
        }
    }

    // ═════════════════════════════════════════════════════════════════════════
    //  CUSTOMER FLOW
    // ═════════════════════════════════════════════════════════════════════════

    // Screen: Customer Entry — Register or Login
    private async Task CustomerEntryAsync()
    {
        while (true)
        {
            Console.Clear();
            WriteHeader("Customer — Entry");

            Console.WriteLine("  1. Register");
            Console.WriteLine("  2. Login");
            Console.WriteLine("  3. Back");

            var choice = ReadInt("\n  Choose: ", 1, 3);

            if (choice == 3) return; // back to main menu

            if (choice == 1)
            {
                await CustomerRegisterAsync();
                continue;
            }

            // choice == 2: Login
            var session = await CustomerLoginAsync();
            if (session != null)
            {
                // Login succeeded — enter customer home
                await CustomerHomeAsync(session);
            }
        }
    }

    // Screen: Customer Register
    // Calls POST /api/customers
    private async Task CustomerRegisterAsync()
    {
        Console.Clear();
        WriteHeader("Customer — Register");

        var request = new CreateCustomerRequest
        {
            Name    = ReadRequired("  Full Name     : "),
            Email   = ReadRequired("  Email         : "),
            Phone   = ReadOptional("  Phone (optional, Enter to skip): "),
            Address = ReadRequired("  Address       : ")
        };

        try
        {
            var customer = await _api.CreateCustomerAsync(request);
            WriteSuccess($"Registered successfully! Your Customer ID is {customer.Id}");
            WriteInfo("You can now login with your email.");
        }
        catch (ApiException ex)
        {
            WriteError(ex.Message);
        }

        Pause();
    }

    // Screen: Customer Login
    // No auth system — looks up customer by email from GET /api/customers
    private async Task<CustomerSession?> CustomerLoginAsync()
    {
        Console.Clear();
        WriteHeader("Customer — Login");

        var email = ReadRequired("  Enter your email: ").Trim().ToLowerInvariant();

        try
        {
            // Fetch all customers and find by email
            // In a real system this would be a POST /auth/login call
            var customers = await _api.GetCustomersAsync();
            var match = customers.FirstOrDefault(c =>
                c.Email.Trim().ToLowerInvariant() == email);

            if (match == null)
            {
                WriteError("No customer found with that email. Please register first.");
                Pause();
                return null;
            }

            WriteSuccess($"Welcome back, {match.Name}!");
            Pause();

            // Return session — this travels with the customer for the whole session
            return new CustomerSession
            {
                Id      = match.Id,
                Name    = match.Name,
                Email   = match.Email,
                Address = match.Address
            };
        }
        catch (ApiException ex)
        {
            WriteError(ex.Message);
            Pause();
            return null;
        }
    }

    // Screen: Customer Home
    // This is the main dashboard after login
    private async Task CustomerHomeAsync(CustomerSession session)
    {
        // Clear cart from any previous session
        _cartService.Clear();

        while (true)
        {
            Console.Clear();
            WriteHeader($"Customer Home — {session.Name}");

            // Show cart item count if cart has items — helpful reminder
            if (!_cartService.IsEmpty)
            {
                WriteInfo($"Cart: {_cartService.Items.Count} item(s) | Total: Rs {_cartService.TotalAmount:N2}");
            }

            Console.WriteLine("  1. Browse Products");
            Console.WriteLine("  2. View Cart");
            Console.WriteLine("  3. My Orders");
            Console.WriteLine("  4. Logout");

            var choice = ReadInt("\n  Choose: ", 1, 4);

            switch (choice)
            {
                case 1: await CustomerBrowseProductsAsync(session); break;
                case 2: await CustomerViewCartAsync(session);       break;
                case 3: await CustomerMyOrdersAsync(session);       break;
                case 4:
                    _cartService.Clear(); // always clear cart on logout
                    WriteInfo("Logged out.");
                    Pause();
                    return;
            }
        }
    }

    // Screen: Browse Products
    // Calls GET /api/products and shows the list
    // Customer can select a product to add to cart
    private async Task CustomerBrowseProductsAsync(CustomerSession session)
    {
        while (true)
        {
            Console.Clear();
            WriteHeader("Browse Products");

            List<ProductDto> products;
            try
            {
                products = await _api.GetProductsAsync();
            }
            catch (ApiException ex)
            {
                WriteError(ex.Message);
                Pause();
                return;
            }

            if (products.Count == 0)
            {
                WriteInfo("No products available at the moment.");
                Pause();
                return;
            }

            // Print product table
            Console.WriteLine();
            Console.WriteLine($"  {"ID",-5} {"Name",-28} {"Price",-12} {"Stock",-8} {"Status"}");
            Console.WriteLine($"  {"──",-5} {"────",-28} {"─────",-12} {"─────",-8} {"──────"}");

            foreach (var p in products)
            {
                // Color products by stock status
                if (p.IsOutOfStock)
                    Console.ForegroundColor = ConsoleColor.DarkRed;
                else if (p.IsLowStock)
                    Console.ForegroundColor = ConsoleColor.Yellow;
                else
                    Console.ForegroundColor = ConsoleColor.White;

                var status = p.IsOutOfStock ? "[OUT OF STOCK]"
                           : p.IsLowStock   ? "[LOW STOCK]"
                           : "";

                Console.WriteLine($"  {p.Id,-5} {p.Name,-28} Rs {p.Price,-9:N2} {p.StockQuantity,-8} {status}");
                Console.ResetColor();
            }

            Console.WriteLine();
            Console.WriteLine("  Enter Product ID to add to cart");
            Console.WriteLine("  0 = Back to Home");
            Console.Write("\n  Choice: ");

            var input = Console.ReadLine()?.Trim();

            if (!int.TryParse(input, out int productId) || productId < 0)
            {
                WriteError("Invalid input.");
                Pause();
                continue;
            }

            if (productId == 0) return; // back to customer home

            // Find selected product
            var selected = products.FirstOrDefault(p => p.Id == productId);
            if (selected == null)
            {
                WriteError("Product not found in list. Try again.");
                Pause();
                continue;
            }

            if (selected.IsOutOfStock)
            {
                WriteError($"'{selected.Name}' is out of stock. Choose another product.");
                Pause();
                continue;
            }

            // Go to product detail / add-to-cart screen
            await CustomerSelectProductAsync(selected, session);
        }
    }

    // Screen: Product Detail + Add to Cart
    // Shows product details and asks for quantity
    private async Task CustomerSelectProductAsync(ProductDto product, CustomerSession session)
    {
        Console.Clear();
        WriteHeader("Product Detail");

        Console.WriteLine();
        WriteInfo($"Name        : {product.Name}");
        WriteInfo($"Description : {product.Description ?? "—"}");
        WriteInfo($"Price       : Rs {product.Price:N2}");
        WriteInfo($"In Stock    : {product.StockQuantity} units");

        if (product.IsLowStock)
            WriteWarning("Only a few units left!");

        Console.WriteLine();

        // Ask quantity — validate against available stock
        int qty = ReadIntInRange(
            $"  Quantity (1 – {product.StockQuantity}): ",
            1,
            product.StockQuantity
        );

        // Add to cart (CartService handles duplicates — adds to existing qty)
        _cartService.AddOrUpdateItem(product, qty);

        WriteSuccess($"{product.Name} x{qty} added to cart!");
        WriteInfo($"Cart total: Rs {_cartService.TotalAmount:N2}");

        Console.WriteLine();
        Console.WriteLine("  1. Add another product");
        Console.WriteLine("  2. View Cart");
        Console.WriteLine("  3. Back to Products");

        var choice = ReadInt("\n  Choose: ", 1, 3);

        switch (choice)
        {
            case 1: return; // returns to browse loop — user picks another product
            case 2: await CustomerViewCartAsync(session); return;
            case 3: return;
        }
    }

    // Screen: Cart
    // Shows all cart items, total, and options
    private async Task CustomerViewCartAsync(CustomerSession session)
    {
        while (true)
        {
            Console.Clear();
            WriteHeader("Your Cart");

            if (_cartService.IsEmpty)
            {
                WriteInfo("Your cart is empty.");
                Console.WriteLine("\n  1. Browse Products");
                Console.WriteLine("  2. Back");

                var emptyChoice = ReadInt("\n  Choose: ", 1, 2);
                if (emptyChoice == 1) await CustomerBrowseProductsAsync(session);
                return;
            }

            // Print cart items
            Console.WriteLine();
            Console.WriteLine($"  {"Product",-28} {"Qty",-6} {"Unit Price",-14} {"Subtotal"}");
            Console.WriteLine($"  {"───────",-28} {"───",-6} {"──────────",-14} {"────────"}");

            foreach (var item in _cartService.Items)
            {
                Console.WriteLine(
                    $"  {item.ProductName,-28} {item.Quantity,-6} Rs {item.UnitPrice,-11:N2} Rs {item.Subtotal:N2}");
            }

            Console.WriteLine();
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine($"  Total: Rs {_cartService.TotalAmount:N2}");
            Console.ResetColor();

            Console.WriteLine();
            Console.WriteLine("  1. Add More Products");
            Console.WriteLine("  2. Remove an Item");
            Console.WriteLine("  3. Clear Cart");
            Console.WriteLine("  4. Checkout");
            Console.WriteLine("  5. Back to Home");

            var choice = ReadInt("\n  Choose: ", 1, 5);

            switch (choice)
            {
                case 1:
                    await CustomerBrowseProductsAsync(session);
                    break;

                case 2:
                    Console.Write("\n  Enter Product ID to remove: ");
                    if (int.TryParse(Console.ReadLine(), out int removeId))
                    {
                        bool removed = _cartService.RemoveItem(removeId);
                        if (removed) WriteSuccess("Item removed.");
                        else WriteError("Product ID not found in cart.");
                    }
                    else WriteError("Invalid input.");
                    Pause();
                    break;

                case 3:
                    _cartService.Clear();
                    WriteSuccess("Cart cleared.");
                    Pause();
                    break;

                case 4:
                    await CustomerCheckoutAsync(session);
                    return; // after checkout, go back to home

                case 5:
                    return;
            }
        }
    }

    // Screen: Checkout
    // Collects shipping address + notes, then calls POST /api/orders
    private async Task CustomerCheckoutAsync(CustomerSession session)
    {
        Console.Clear();
        WriteHeader("Checkout");

        if (_cartService.IsEmpty)
        {
            WriteError("Cart is empty. Add products first.");
            Pause();
            return;
        }

        // Show order summary before confirming
        Console.WriteLine("\n  ── Order Summary ────────────────────────────────");
        foreach (var item in _cartService.Items)
        {
            Console.WriteLine(
                $"  {item.ProductName,-28} x{item.Quantity}  Rs {item.Subtotal:N2}");
        }
        Console.WriteLine($"\n  Total: Rs {_cartService.TotalAmount:N2}");
        Console.WriteLine("  ─────────────────────────────────────────────────\n");

        // Shipping address — default to customer's registered address if Enter pressed
        Console.WriteLine($"  Registered address: {session.Address ?? "none"}");
        var address = ReadOptional(
            "  Shipping address (Enter to use registered address): ");

        if (string.IsNullOrWhiteSpace(address))
            address = session.Address;

        var notes = ReadOptional("  Notes (optional): ");

        Console.Write("\n  Confirm and place order? (y/n): ");
        var confirm = Console.ReadLine()?.Trim().ToLower();
        if (confirm != "y")
        {
            WriteInfo("Order cancelled. Cart preserved.");
            Pause();
            return;
        }

        // Build request from cart items
        var request = new CreateOrderRequest
        {
            CustomerId      = session.Id,
            ShippingAddress = address,
            Notes           = string.IsNullOrWhiteSpace(notes) ? null : notes,
            Items = _cartService.Items.Select(i => new OrderItemRequest
            {
                ProductId = i.ProductId,
                Quantity  = i.Quantity
            }).ToList()
        };

        try
        {
            var order = await _api.CreateOrderAsync(request);

            // Clear cart after successful order
            _cartService.Clear();

            WriteSuccess("Order placed successfully!");
            Console.WriteLine();
            WriteInfo($"Order ID    : {order.OrderId}");
            WriteInfo($"Status      : {order.Status}");
            WriteInfo($"Total       : Rs {order.TotalAmount:N2}");
            WriteInfo($"Shipping to : {order.ShippingAddress ?? "—"}");
        }
        catch (ApiException ex)
        {
            WriteError($"Order failed: {ex.Message}");
        }

        Pause();
    }

    // Screen: My Orders
    // Calls GET /api/customers/{id}/orders and shows order list
    private async Task CustomerMyOrdersAsync(CustomerSession session)
    {
        while (true)
        {
            Console.Clear();
            WriteHeader("My Orders");

            List<OrderDto> orders;
            try
            {
                orders = await _api.GetCustomerOrdersAsync(session.Id);
            }
            catch (ApiException ex)
            {
                WriteError(ex.Message);
                Pause();
                return;
            }

            if (orders.Count == 0)
            {
                WriteInfo("You have no orders yet.");
                Pause();
                return;
            }

            // Print order list
            Console.WriteLine();
            Console.WriteLine($"  {"ID",-6} {"Status",-12} {"Total",-14} {"Items",-8} {"Date"}");
            Console.WriteLine($"  {"──",-6} {"──────",-12} {"─────",-14} {"─────",-8} {"────"}");

            foreach (var o in orders)
            {
                // Color by status
                Console.ForegroundColor = o.Status switch
                {
                    "Pending"   => ConsoleColor.Yellow,
                    "Confirmed" => ConsoleColor.Cyan,
                    "Shipped"   => ConsoleColor.Blue,
                    "Delivered" => ConsoleColor.Green,
                    "Cancelled" => ConsoleColor.DarkRed,
                    _           => ConsoleColor.White
                };

                Console.WriteLine(
                    $"  {o.OrderId,-6} {o.Status,-12} Rs {o.TotalAmount,-11:N2} {o.ItemCount,-8} {o.CreatedAt:dd MMM yyyy}");
                Console.ResetColor();
            }

            Console.WriteLine();
            Console.WriteLine("  Enter Order ID to view details / cancel");
            Console.WriteLine("  0 = Back");
            Console.Write("\n  Choice: ");

            var input = Console.ReadLine()?.Trim();

            if (!int.TryParse(input, out int orderId) || orderId < 0)
            {
                WriteError("Invalid input.");
                Pause();
                continue;
            }

            if (orderId == 0) return;

            var selected = orders.FirstOrDefault(o => o.OrderId == orderId);
            if (selected == null)
            {
                WriteError("Order ID not found in your list.");
                Pause();
                continue;
            }

            await CustomerOrderDetailAsync(selected);
        }
    }

    // Screen: Order Detail + Cancel option
    // Calls GET /api/orders/{id} for full detail
    private async Task CustomerOrderDetailAsync(OrderDto order)
    {
        Console.Clear();
        WriteHeader($"Order #{order.OrderId}");

        Console.WriteLine();
        WriteInfo($"Status      : {order.Status}");
        WriteInfo($"Total       : Rs {order.TotalAmount:N2}");
        WriteInfo($"Shipping to : {order.ShippingAddress ?? "—"}");
        WriteInfo($"Notes       : {order.Notes ?? "—"}");
        WriteInfo($"Placed on   : {order.CreatedAt:dd MMM yyyy HH:mm}");

        Console.WriteLine("\n  Items:");
        Console.WriteLine($"  {"Product",-28} {"Qty",-6} {"Unit Price",-14} {"Subtotal"}");
        Console.WriteLine($"  {"───────",-28} {"───",-6} {"──────────",-14} {"────────"}");

        foreach (var item in order.Items)
        {
            Console.WriteLine(
                $"  {item.ProductName,-28} {item.Quantity,-6} Rs {item.UnitPrice,-11:N2} Rs {item.Subtotal:N2}");
        }

        Console.WriteLine();

        // Can only cancel Pending or Confirmed orders
        bool canCancel = order.Status == "Pending" || order.Status == "Confirmed";

        if (canCancel)
        {
            Console.WriteLine("  1. Cancel This Order");
            Console.WriteLine("  2. Back");

            var choice = ReadInt("\n  Choose: ", 1, 2);

            if (choice == 1)
            {
                Console.Write("\n  Are you sure you want to cancel? Stock will be restored. (y/n): ");
                var confirm = Console.ReadLine()?.Trim().ToLower();

                if (confirm == "y")
                {
                    try
                    {
                        await _api.CancelOrderAsync(order.OrderId);
                        WriteSuccess("Order cancelled. Stock has been restored.");
                    }
                    catch (ApiException ex)
                    {
                        WriteError(ex.Message);
                    }
                    Pause();
                }
            }
        }
        else
        {
            WriteInfo($"This order cannot be cancelled (Status: {order.Status}).");
            Console.WriteLine("\n  Press any key to go back...");
            Console.ReadKey();
        }
    }

    // ═════════════════════════════════════════════════════════════════════════
    //  SELLER FLOW
    // ═════════════════════════════════════════════════════════════════════════

    // Screen: Seller Entry — just asks for email (no auth system)
    // SellerRegistry stores seller → product ownership in a local JSON file
    private async Task SellerEntryAsync()
    {
        Console.Clear();
        WriteHeader("Seller — Login");

        var email = ReadRequired("  Enter seller email: ").Trim().ToLowerInvariant();

        // Register seller in local registry if first time
        // This doesn't call any API — it just ensures the seller exists in the JSON file
        _sellerRegistry.EnsureSeller(email);

        var session = new SellerSession { Email = email };

        WriteSuccess($"Logged in as seller: {email}");
        Pause();

        await SellerHomeAsync(session);
    }

    // Screen: Seller Home Dashboard
    private async Task SellerHomeAsync(SellerSession session)
    {
        while (true)
        {
            Console.Clear();
            WriteHeader($"Seller Dashboard — {session.Email}");

            Console.WriteLine("  1. View All Products");
            Console.WriteLine("  2. Add Product");
            Console.WriteLine("  3. Update Product");
            Console.WriteLine("  4. Delete Product");
            Console.WriteLine("  5. Low Stock Products");
            Console.WriteLine("  6. View All Orders");
            Console.WriteLine("  7. Update Order Status");
            Console.WriteLine("  8. Logout");

            var choice = ReadInt("\n  Choose: ", 1, 8);

            switch (choice)
            {
                case 1: await SellerViewProductsAsync(session);    break;
                case 2: await SellerAddProductAsync(session);      break;
                case 3: await SellerUpdateProductAsync(session);   break;
                case 4: await SellerDeleteProductAsync(session);   break;
                case 5: await SellerLowStockAsync();               break;
                case 6: await SellerViewAllOrdersAsync();          break;
                case 7: await SellerUpdateOrderStatusAsync();      break;
                case 8:
                    WriteInfo("Logged out.");
                    Pause();
                    return;
            }
        }
    }

    // Screen: Seller — View All Products
    // Shows all products, marks which ones this seller owns
    private async Task SellerViewProductsAsync(SellerSession session)
    {
        Console.Clear();
        WriteHeader("All Products");

        List<ProductDto> products;
        try
        {
            products = await _api.GetProductsAsync();
        }
        catch (ApiException ex)
        {
            WriteError(ex.Message);
            Pause();
            return;
        }

        if (products.Count == 0)
        {
            WriteInfo("No products in the catalog.");
            Pause();
            return;
        }

        var ownedIds = _sellerRegistry.GetOwnedProductIds(session.Email);

        Console.WriteLine();
        Console.WriteLine($"  {"ID",-5} {"Name",-28} {"Price",-12} {"Stock",-8} {"Owner"}");
        Console.WriteLine($"  {"──",-5} {"────",-28} {"─────",-12} {"─────",-8} {"─────"}");

        foreach (var p in products)
        {
            bool isOwned = ownedIds.Contains(p.Id);

            if (p.IsOutOfStock)       Console.ForegroundColor = ConsoleColor.DarkRed;
            else if (p.IsLowStock)    Console.ForegroundColor = ConsoleColor.Yellow;
            else                      Console.ForegroundColor = ConsoleColor.White;

            var owner = isOwned ? "[YOURS]" : "";
            Console.WriteLine($"  {p.Id,-5} {p.Name,-28} Rs {p.Price,-9:N2} {p.StockQuantity,-8} {owner}");
            Console.ResetColor();
        }

        Console.WriteLine();
        Pause();
    }

    // Screen: Seller — Add Product
    // Calls POST /api/products and registers product ownership in SellerRegistry
    private async Task SellerAddProductAsync(SellerSession session)
    {
        Console.Clear();
        WriteHeader("Add New Product");

        var request = new CreateProductRequest
        {
            Name          = ReadRequired("  Name        : "),
            Description   = ReadOptional("  Description (optional): "),
            Price         = ReadDecimal("  Price (Rs)  : "),
            StockQuantity = ReadIntInRange("  Stock Qty   : ", 0, 100000)
        };

        try
        {
            var product = await _api.CreateProductAsync(request);

            // Register ownership — this seller created this product
            // Stored in seller-registry.json locally
            _sellerRegistry.AddProduct(session.Email, product.Id);

            WriteSuccess($"Product created! ID: {product.Id}");
            WriteInfo($"Name  : {product.Name}");
            WriteInfo($"Price : Rs {product.Price:N2}");
            WriteInfo($"Stock : {product.StockQuantity}");
        }
        catch (ApiException ex)
        {
            WriteError(ex.Message);
        }

        Pause();
    }

    // Screen: Seller — Update Product
    // Fetches current values, lets seller change only what they want
    // Calls PUT /api/products/{id}
    private async Task SellerUpdateProductAsync(SellerSession session)
    {
        Console.Clear();
        WriteHeader("Update Product");

        int id = ReadIntInRange("  Product ID: ", 1, int.MaxValue);

        // Ownership check — seller can only update their own products
        if (!_sellerRegistry.OwnsProduct(session.Email, id))
        {
            WriteError("You do not own this product. Only the seller who created it can update it.");
            Pause();
            return;
        }

        ProductDto current;
        try
        {
            current = await _api.GetProductByIdAsync(id);
        }
        catch (ApiException ex)
        {
            WriteError(ex.Message);
            Pause();
            return;
        }

        Console.WriteLine($"\n  Current values shown in [brackets] — press Enter to keep them.\n");

        // For each field: show current value, use it if Enter pressed
        var name  = ReadStringWithDefault("  Name", current.Name);
        var desc  = ReadStringWithDefault("  Description", current.Description ?? "");
        var price = ReadDecimalWithDefault("  Price (Rs)", current.Price);
        var stock = ReadIntWithDefault("  Stock Qty", current.StockQuantity);

        var request = new CreateProductRequest
        {
            Name          = name,
            Description   = string.IsNullOrWhiteSpace(desc) ? null : desc,
            Price         = price,
            StockQuantity = stock
        };

        try
        {
            var updated = await _api.UpdateProductAsync(id, request);
            WriteSuccess("Product updated successfully!");
            WriteInfo($"Name  : {updated.Name}");
            WriteInfo($"Price : Rs {updated.Price:N2}");
            WriteInfo($"Stock : {updated.StockQuantity}");
        }
        catch (ApiException ex)
        {
            WriteError(ex.Message);
        }

        Pause();
    }

    // Screen: Seller — Delete Product
    // Calls DELETE /api/products/{id} (soft delete on API side)
    // Also removes from SellerRegistry
    private async Task SellerDeleteProductAsync(SellerSession session)
    {
        Console.Clear();
        WriteHeader("Delete Product");

        int id = ReadIntInRange("  Product ID: ", 1, int.MaxValue);

        // Ownership check
        if (!_sellerRegistry.OwnsProduct(session.Email, id))
        {
            WriteError("You do not own this product.");
            Pause();
            return;
        }

        // Fetch and show product before confirming delete
        try
        {
            var product = await _api.GetProductByIdAsync(id);
            WriteInfo($"Product: {product.Name} | Price: Rs {product.Price:N2} | Stock: {product.StockQuantity}");
        }
        catch (ApiException ex)
        {
            WriteError(ex.Message);
            Pause();
            return;
        }

        Console.Write("\n  Confirm soft-delete? Product will be hidden from catalog. (y/n): ");
        var confirm = Console.ReadLine()?.Trim().ToLower();

        if (confirm != "y")
        {
            WriteInfo("Delete cancelled.");
            Pause();
            return;
        }

        try
        {
            await _api.DeleteProductAsync(id);

            // Remove from seller's ownership list in local registry
            _sellerRegistry.RemoveProduct(session.Email, id);

            WriteSuccess("Product deleted (soft delete — row preserved in DB).");
        }
        catch (ApiException ex)
        {
            WriteError(ex.Message);
        }

        Pause();
    }

    // Screen: Seller — Low Stock Products
    // Calls GET /api/products/low-stock?threshold=5
    private async Task SellerLowStockAsync()
    {
        Console.Clear();
        WriteHeader("Low Stock Products");

        int threshold = ReadIntWithDefault("  Threshold", 5);

        try
        {
            var products = await _api.GetLowStockProductsAsync(threshold);

            if (products.Count == 0)
            {
                WriteSuccess($"All products have stock above {threshold} units.");
                Pause();
                return;
            }

            Console.WriteLine();
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine($"  {products.Count} product(s) with stock below {threshold}:\n");
            Console.ResetColor();

            Console.WriteLine($"  {"ID",-5} {"Name",-28} {"Price",-12} {"Stock"}");
            Console.WriteLine($"  {"──",-5} {"────",-28} {"─────",-12} {"─────"}");

            foreach (var p in products)
            {
                Console.ForegroundColor = p.StockQuantity == 0
                    ? ConsoleColor.DarkRed
                    : ConsoleColor.Yellow;

                Console.WriteLine($"  {p.Id,-5} {p.Name,-28} Rs {p.Price,-9:N2} {p.StockQuantity}");
                Console.ResetColor();
            }
        }
        catch (ApiException ex)
        {
            WriteError(ex.Message);
        }

        Pause();
    }

    // Screen: Seller — View All Orders
    // Calls GET /api/orders (the endpoint we added for seller dashboard)
    private async Task SellerViewAllOrdersAsync()
    {
        while (true)
        {
            Console.Clear();
            WriteHeader("All Orders");

            List<OrderDto> orders;
            try
            {
                orders = await _api.GetAllOrdersAsync();
            }
            catch (ApiException ex)
            {
                WriteError(ex.Message);
                Pause();
                return;
            }

            if (orders.Count == 0)
            {
                WriteInfo("No orders in the system.");
                Pause();
                return;
            }

            Console.WriteLine();
            Console.WriteLine($"  {"ID",-6} {"Customer",-20} {"Status",-12} {"Total",-14} {"Date"}");
            Console.WriteLine($"  {"──",-6} {"────────",-20} {"──────",-12} {"─────",-14} {"────"}");

            foreach (var o in orders)
            {
                Console.ForegroundColor = o.Status switch
                {
                    "Pending"   => ConsoleColor.Yellow,
                    "Confirmed" => ConsoleColor.Cyan,
                    "Shipped"   => ConsoleColor.Blue,
                    "Delivered" => ConsoleColor.Green,
                    "Cancelled" => ConsoleColor.DarkRed,
                    _           => ConsoleColor.White
                };

                Console.WriteLine(
                    $"  {o.OrderId,-6} {o.CustomerName,-20} {o.Status,-12} Rs {o.TotalAmount,-11:N2} {o.CreatedAt:dd MMM yyyy}");
                Console.ResetColor();
            }

            Console.WriteLine();
            Console.WriteLine("  Enter Order ID to view full details");
            Console.WriteLine("  0 = Back");
            Console.Write("\n  Choice: ");

            var input = Console.ReadLine()?.Trim();
            if (!int.TryParse(input, out int orderId) || orderId < 0)
            {
                WriteError("Invalid input.");
                Pause();
                continue;
            }

            if (orderId == 0) return;

            var selected = orders.FirstOrDefault(o => o.OrderId == orderId);
            if (selected == null)
            {
                WriteError("Order ID not found.");
                Pause();
                continue;
            }

            await SellerOrderDetailAsync(selected);
        }
    }

    // Screen: Seller — Order Detail (read-only view)
    private async Task SellerOrderDetailAsync(OrderDto order)
    {
        Console.Clear();
        WriteHeader($"Order #{order.OrderId}");

        Console.WriteLine();
        WriteInfo($"Customer    : {order.CustomerName}");
        WriteInfo($"Status      : {order.Status}");
        WriteInfo($"Total       : Rs {order.TotalAmount:N2}");
        WriteInfo($"Shipping to : {order.ShippingAddress ?? "—"}");
        WriteInfo($"Notes       : {order.Notes ?? "—"}");
        WriteInfo($"Placed on   : {order.CreatedAt:dd MMM yyyy HH:mm}");
        if (order.UpdatedAt.HasValue)
            WriteInfo($"Updated     : {order.UpdatedAt:dd MMM yyyy HH:mm}");

        Console.WriteLine("\n  Items:");
        Console.WriteLine($"  {"Product",-28} {"Qty",-6} {"Unit Price",-14} {"Subtotal"}");
        Console.WriteLine($"  {"───────",-28} {"───",-6} {"──────────",-14} {"────────"}");

        foreach (var item in order.Items)
        {
            Console.WriteLine(
                $"  {item.ProductName,-28} {item.Quantity,-6} Rs {item.UnitPrice,-11:N2} Rs {item.Subtotal:N2}");
        }

        Console.WriteLine();
        Pause();
    }

    // Screen: Seller — Update Order Status
    // Calls PATCH /api/orders/{id}/status
    // Only allows forward transitions: Pending→Confirmed→Shipped→Delivered
    private async Task SellerUpdateOrderStatusAsync()
    {
        Console.Clear();
        WriteHeader("Update Order Status");

        int orderId = ReadIntInRange("  Order ID: ", 1, int.MaxValue);

        // Fetch current order to show context
        OrderDto order;
        try
        {
            order = await _api.GetOrderByIdAsync(orderId);
        }
        catch (ApiException ex)
        {
            WriteError(ex.Message);
            Pause();
            return;
        }

        WriteInfo($"Customer    : {order.CustomerName}");
        WriteInfo($"Current Status: {order.Status}");
        WriteInfo($"Total       : Rs {order.TotalAmount:N2}");

        // Show only valid next statuses (no backward moves, no cancelled via this screen)
        Console.WriteLine("\n  Select new status:");
        Console.WriteLine("  1. Confirmed  (1)");
        Console.WriteLine("  2. Shipped    (2)");
        Console.WriteLine("  3. Delivered  (3)");
        Console.WriteLine("  4. Back");

        var choice = ReadInt("\n  Choose: ", 1, 4);

        if (choice == 4) return;

        // Map choice to enum integer value
        // These match your OrderStatus enum: Confirmed=1, Shipped=2, Delivered=3
        int newStatusValue = choice; // choice 1=Confirmed, 2=Shipped, 3=Delivered

        try
        {
            // Sends integer to PATCH /api/orders/{id}/status
            await _api.UpdateOrderStatusAsync(orderId, newStatusValue);

            var statusName = newStatusValue switch
            {
                1 => "Confirmed",
                2 => "Shipped",
                3 => "Delivered",
                _ => "Unknown"
            };

            WriteSuccess($"Order #{orderId} status updated to {statusName}.");
        }
        catch (ApiException ex)
        {
            WriteError($"Update failed: {ex.Message}");
        }

        Pause();
    }

    // ═════════════════════════════════════════════════════════════════════════
    //  INPUT HELPERS
    // ═════════════════════════════════════════════════════════════════════════

    // Read integer in range — loops until valid
    private static int ReadInt(string prompt, int min, int max)
    {
        while (true)
        {
            Console.Write(prompt);
            if (int.TryParse(Console.ReadLine(), out int v) && v >= min && v <= max)
                return v;
            WriteError($"Enter a number between {min} and {max}.");
        }
    }

    // Read integer in range — same as above but with different name for clarity
    private static int ReadIntInRange(string prompt, int min, int max)
    {
        while (true)
        {
            Console.Write(prompt);
            if (int.TryParse(Console.ReadLine(), out int v) && v >= min && v <= max)
                return v;
            WriteError($"Enter a valid number ({min} – {max}).");
        }
    }

    // Read integer with default value (Enter = keep current)
    private static int ReadIntWithDefault(string label, int current)
    {
        Console.Write($"  {label} [{current}]: ");
        var input = Console.ReadLine()?.Trim();
        if (string.IsNullOrWhiteSpace(input)) return current;
        return int.TryParse(input, out int v) ? v : current;
    }

    // Read required string — loops until user types something
    private static string ReadRequired(string prompt)
    {
        while (true)
        {
            Console.Write(prompt);
            var value = Console.ReadLine()?.Trim();
            if (!string.IsNullOrWhiteSpace(value)) return value;
            WriteError("This field is required.");
        }
    }

    // Read optional string — null if Enter pressed
    private static string? ReadOptional(string prompt)
    {
        Console.Write(prompt);
        var value = Console.ReadLine()?.Trim();
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    // Read string with default (Enter = keep current value)
    private static string ReadStringWithDefault(string label, string current)
    {
        Console.Write($"  {label} [{current}]: ");
        var input = Console.ReadLine()?.Trim();
        return string.IsNullOrWhiteSpace(input) ? current : input;
    }

    // Read decimal — loops until valid positive number
    private static decimal ReadDecimal(string prompt)
    {
        while (true)
        {
            Console.Write(prompt);
            if (decimal.TryParse(Console.ReadLine(), out decimal v) && v > 0)
                return v;
            WriteError("Enter a valid price (e.g. 1500.00).");
        }
    }

    // Read decimal with default (Enter = keep current)
    private static decimal ReadDecimalWithDefault(string label, decimal current)
    {
        Console.Write($"  {label} [{current:N2}]: ");
        var input = Console.ReadLine()?.Trim();
        if (string.IsNullOrWhiteSpace(input)) return current;
        return decimal.TryParse(input, out decimal v) ? v : current;
    }

    // ═════════════════════════════════════════════════════════════════════════
    //  DISPLAY HELPERS
    // ═════════════════════════════════════════════════════════════════════════

    private static void WriteHeader(string title)
    {
        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine("  ══════════════════════════════════════════════");
        Console.WriteLine($"  {title}");
        Console.WriteLine("  ══════════════════════════════════════════════");
        Console.ResetColor();
        Console.WriteLine();
    }

    private static void WriteSuccess(string msg)
    {
        Console.ForegroundColor = ConsoleColor.Green;
        Console.WriteLine($"\n  ✔ {msg}");
        Console.ResetColor();
    }

    private static void WriteError(string msg)
    {
        Console.ForegroundColor = ConsoleColor.Red;
        Console.WriteLine($"\n  ✘ {msg}");
        Console.ResetColor();
    }

    private static void WriteInfo(string msg)
    {
        Console.ForegroundColor = ConsoleColor.DarkCyan;
        Console.WriteLine($"  {msg}");
        Console.ResetColor();
    }

    private static void WriteWarning(string msg)
    {
        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.WriteLine($"  ⚠ {msg}");
        Console.ResetColor();
    }

    private static void Pause()
    {
        Console.ForegroundColor = ConsoleColor.DarkGray;
        Console.Write("\n  Press any key to continue...");
        Console.ResetColor();
        Console.ReadKey();
    }
}
