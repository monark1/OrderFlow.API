using OrderFlow.ConsoleClient.Exceptions;
using OrderFlow.ConsoleClient.Models;
using OrderFlow.ConsoleClient.Services;

namespace OrderFlow.ConsoleClient.UI;

// Handles the entire customer journey:
// Register → Login → Browse → Cart → Checkout → My Orders → Cancel
public sealed class CustomerFlow
{
    private readonly ApiClient _api;
    private readonly CartService _cartService;

    public CustomerFlow(ApiClient api, CartService cartService)
    {
        _api = api;
        _cartService = cartService;
    }

    // Entry screen — register or login
    public async Task RunAsync()
    {
        while (true)
        {
            Console.Clear();
            ConsoleWriter.WriteHeader("Customer — Entry");

            Console.WriteLine("  1. Register");
            Console.WriteLine("  2. Login");
            Console.WriteLine("  3. Back");

            var choice = ConsoleWriter.ReadInt("\n  Choose: ", 1, 3);

            if (choice == 3) return;

            if (choice == 1)
            {
                await RegisterAsync();
                continue;
            }

            var session = await LoginAsync();
            if (session != null)
                await HomeAsync(session);
        }
    }

    // POST /api/customers
    private async Task RegisterAsync()
    {
        Console.Clear();
        ConsoleWriter.WriteHeader("Customer — Register");

        var request = new CreateCustomerRequest
        {
            Name = ConsoleWriter.ReadRequired("  Full Name     : "),
            Email = ConsoleWriter.ReadRequired("  Email         : "),
            Phone = ConsoleWriter.ReadOptional("  Phone (optional): "),
            Address = ConsoleWriter.ReadRequired("  Address       : ")
        };

        try
        {
            var customer = await _api.CreateCustomerAsync(request);
            ConsoleWriter.WriteSuccess(
                $"Registered! Your Customer ID is {customer.Id}");
            ConsoleWriter.WriteInfo("You can now login with your email.");
        }
        catch (ApiException ex) { ConsoleWriter.WriteError(ex.Message); }

        ConsoleWriter.Pause();
    }

    // Login by email — no auth system, simple lookup
    private async Task<CustomerSession?> LoginAsync()
    {
        Console.Clear();
        ConsoleWriter.WriteHeader("Customer — Login");

        var email = ConsoleWriter.ReadRequired("  Email: ")
                                 .Trim().ToLowerInvariant();

        try
        {
            var customers = await _api.GetCustomersAsync();
            var match = customers.FirstOrDefault(c =>
                c.Email.Trim().ToLowerInvariant() == email);

            if (match == null)
            {
                ConsoleWriter.WriteError(
                    "No customer found. Please register first.");
                ConsoleWriter.Pause();
                return null;
            }

            ConsoleWriter.WriteSuccess($"Welcome back, {match.Name}!");
            ConsoleWriter.Pause();

            return new CustomerSession
            {
                Id = match.Id,
                Name = match.Name,
                Email = match.Email,
                Address = match.Address
            };
        }
        catch (ApiException ex)
        {
            ConsoleWriter.WriteError(ex.Message);
            ConsoleWriter.Pause();
            return null;
        }
    }

    // Customer home dashboard
    private async Task HomeAsync(CustomerSession session)
    {
        _cartService.Clear();

        while (true)
        {
            Console.Clear();
            ConsoleWriter.WriteHeader($"Customer Home — {session.Name}");

            if (!_cartService.IsEmpty)
                ConsoleWriter.WriteInfo(
                    $"Cart: {_cartService.Items.Count} item(s)" +
                    $" | Total: Rs {_cartService.TotalAmount:N2}");

            Console.WriteLine("  1. Browse Products");
            Console.WriteLine("  2. View Cart");
            Console.WriteLine("  3. My Orders");
            Console.WriteLine("  4. Logout");

            var choice = ConsoleWriter.ReadInt("\n  Choose: ", 1, 4);

            switch (choice)
            {
                case 1: await BrowseProductsAsync(session); break;
                case 2: await ViewCartAsync(session); break;
                case 3: await MyOrdersAsync(session); break;
                case 4:
                    _cartService.Clear();
                    ConsoleWriter.WriteInfo("Logged out.");
                    ConsoleWriter.Pause();
                    return;
            }
        }
    }

    // GET /api/products — show list, select to add to cart
    private async Task BrowseProductsAsync(CustomerSession session)
    {
        while (true)
        {
            Console.Clear();
            ConsoleWriter.WriteHeader("Browse Products");

            List<ProductDto> products;
            try
            {
                products = await _api.GetProductsAsync();
            }
            catch (ApiException ex)
            {
                ConsoleWriter.WriteError(ex.Message);
                ConsoleWriter.Pause();
                return;
            }

            if (products.Count == 0)
            {
                ConsoleWriter.WriteInfo("No products available.");
                ConsoleWriter.Pause();
                return;
            }

            Console.WriteLine();
            Console.WriteLine(
                $"  {"ID",-5} {"Name",-28} {"Price",-12} {"Stock",-8} {"Status"}");
            Console.WriteLine(
                $"  {"──",-5} {"────",-28} {"─────",-12} {"─────",-8} {"──────"}");

            foreach (var p in products)
            {
                Console.ForegroundColor = p.IsOutOfStock ? ConsoleColor.DarkRed
                                        : p.IsLowStock ? ConsoleColor.Yellow
                                        : ConsoleColor.White;

                var status = p.IsOutOfStock ? "[OUT OF STOCK]"
                           : p.IsLowStock ? "[LOW STOCK]" : "";

                Console.WriteLine(
                    $"  {p.Id,-5} {p.Name,-28} Rs {p.Price,-9:N2}" +
                    $" {p.StockQuantity,-8} {status}");
                Console.ResetColor();
            }

            Console.WriteLine();
            Console.WriteLine("  Enter Product ID to add to cart");
            Console.WriteLine("  0 = Back");
            Console.Write("\n  Choice: ");

            var input = Console.ReadLine()?.Trim();
            if (!int.TryParse(input, out int productId) || productId < 0)
            {
                ConsoleWriter.WriteError("Invalid input.");
                ConsoleWriter.Pause();
                continue;
            }

            if (productId == 0) return;

            var selected = products.FirstOrDefault(p => p.Id == productId);
            if (selected == null)
            {
                ConsoleWriter.WriteError("Product not found.");
                ConsoleWriter.Pause();
                continue;
            }

            if (selected.IsOutOfStock)
            {
                ConsoleWriter.WriteError(
                    $"'{selected.Name}' is out of stock.");
                ConsoleWriter.Pause();
                continue;
            }

            await SelectProductAsync(selected, session);
        }
    }

    // Show product detail and ask quantity → add to cart
    private async Task SelectProductAsync(
        ProductDto product, CustomerSession session)
    {
        Console.Clear();
        ConsoleWriter.WriteHeader("Product Detail");

        ConsoleWriter.WriteInfo($"Name        : {product.Name}");
        ConsoleWriter.WriteInfo($"Description : {product.Description ?? "—"}");
        ConsoleWriter.WriteInfo($"Price       : Rs {product.Price:N2}");
        ConsoleWriter.WriteInfo($"In Stock    : {product.StockQuantity} units");

        if (product.IsLowStock)
            ConsoleWriter.WriteWarning("Only a few units left!");

        Console.WriteLine();

        int qty = ConsoleWriter.ReadIntInRange(
            $"  Quantity (1 – {product.StockQuantity}): ",
            1, product.StockQuantity);

        _cartService.AddOrUpdateItem(product, qty);

        ConsoleWriter.WriteSuccess($"{product.Name} x{qty} added to cart!");
        ConsoleWriter.WriteInfo(
            $"Cart total: Rs {_cartService.TotalAmount:N2}");

        Console.WriteLine();
        Console.WriteLine("  1. Add another product");
        Console.WriteLine("  2. View Cart");
        Console.WriteLine("  3. Back to Products");

        var choice = ConsoleWriter.ReadInt("\n  Choose: ", 1, 3);

        if (choice == 2)
            await ViewCartAsync(session);
    }

    // Cart screen — view, remove, clear, checkout
    private async Task ViewCartAsync(CustomerSession session)
    {
        while (true)
        {
            Console.Clear();
            ConsoleWriter.WriteHeader("Your Cart");

            if (_cartService.IsEmpty)
            {
                ConsoleWriter.WriteInfo("Your cart is empty.");
                Console.WriteLine("\n  1. Browse Products");
                Console.WriteLine("  2. Back");

                var emptyChoice = ConsoleWriter.ReadInt("\n  Choose: ", 1, 2);
                if (emptyChoice == 1)
                    await BrowseProductsAsync(session);
                return;
            }

            Console.WriteLine();
            Console.WriteLine(
                $"  {"Product",-28} {"Qty",-6} {"Unit Price",-14} {"Subtotal"}");
            Console.WriteLine(
                $"  {"───────",-28} {"───",-6} {"──────────",-14} {"────────"}");

            foreach (var item in _cartService.Items)
            {
                Console.WriteLine(
                    $"  {item.ProductName,-28} {item.Quantity,-6}" +
                    $" Rs {item.UnitPrice,-11:N2} Rs {item.Subtotal:N2}");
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
            Console.WriteLine("  5. Back");

            var choice = ConsoleWriter.ReadInt("\n  Choose: ", 1, 5);

            switch (choice)
            {
                case 1:
                    await BrowseProductsAsync(session);
                    break;

                case 2:
                    Console.Write("\n  Product ID to remove: ");
                    if (int.TryParse(Console.ReadLine(), out int rid))
                    {
                        if (_cartService.RemoveItem(rid))
                            ConsoleWriter.WriteSuccess("Item removed.");
                        else
                            ConsoleWriter.WriteError(
                                "Product ID not in cart.");
                    }
                    else ConsoleWriter.WriteError("Invalid input.");
                    ConsoleWriter.Pause();
                    break;

                case 3:
                    _cartService.Clear();
                    ConsoleWriter.WriteSuccess("Cart cleared.");
                    ConsoleWriter.Pause();
                    break;

                case 4:
                    await CheckoutAsync(session);
                    return;

                case 5:
                    return;
            }
        }
    }

    // POST /api/orders — build from cart and send
    private async Task CheckoutAsync(CustomerSession session)
    {
        Console.Clear();
        ConsoleWriter.WriteHeader("Checkout");

        if (_cartService.IsEmpty)
        {
            ConsoleWriter.WriteError("Cart is empty.");
            ConsoleWriter.Pause();
            return;
        }

        Console.WriteLine("\n  ── Order Summary ──────────────────────────────");
        foreach (var item in _cartService.Items)
        {
            Console.WriteLine(
                $"  {item.ProductName,-28} x{item.Quantity}" +
                $"  Rs {item.Subtotal:N2}");
        }
        Console.WriteLine($"\n  Total: Rs {_cartService.TotalAmount:N2}");
        Console.WriteLine("  ───────────────────────────────────────────────\n");

        Console.WriteLine(
            $"  Registered address: {session.Address ?? "none"}");
        var address = ConsoleWriter.ReadOptional(
            "  Shipping address (Enter for registered): ");
        if (string.IsNullOrWhiteSpace(address))
            address = session.Address;

        var notes = ConsoleWriter.ReadOptional("  Notes (optional): ");

        Console.Write("\n  Confirm order? (y/n): ");
        if (Console.ReadLine()?.Trim().ToLower() != "y")
        {
            ConsoleWriter.WriteInfo("Order cancelled. Cart preserved.");
            ConsoleWriter.Pause();
            return;
        }

        var request = new CreateOrderRequest
        {
            CustomerId = session.Id,
            ShippingAddress = address,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes,
            Items = _cartService.Items
                .Select(i => new OrderItemRequest
                {
                    ProductId = i.ProductId,
                    Quantity = i.Quantity
                }).ToList()
        };

        try
        {
            var order = await _api.CreateOrderAsync(request);
            _cartService.Clear();

            ConsoleWriter.WriteSuccess("Order placed successfully!");
            ConsoleWriter.WriteInfo($"Order ID : {order.OrderId}");
            ConsoleWriter.WriteInfo($"Status   : {order.Status}");
            ConsoleWriter.WriteInfo($"Total    : Rs {order.TotalAmount:N2}");
        }
        catch (ApiException ex)
        {
            ConsoleWriter.WriteError($"Order failed: {ex.Message}");
        }

        ConsoleWriter.Pause();
    }

    // GET /api/customers/{id}/orders
    private async Task MyOrdersAsync(CustomerSession session)
    {
        while (true)
        {
            Console.Clear();
            ConsoleWriter.WriteHeader("My Orders");

            List<OrderDto> orders;
            try
            {
                orders = await _api.GetCustomerOrdersAsync(session.Id);
            }
            catch (ApiException ex)
            {
                ConsoleWriter.WriteError(ex.Message);
                ConsoleWriter.Pause();
                return;
            }

            if (orders.Count == 0)
            {
                ConsoleWriter.WriteInfo("No orders yet.");
                ConsoleWriter.Pause();
                return;
            }

            Console.WriteLine();
            Console.WriteLine(
                $"  {"ID",-6} {"Status",-12} {"Total",-14}" +
                $" {"Items",-8} {"Date"}");
            Console.WriteLine(
                $"  {"──",-6} {"──────",-12} {"─────",-14}" +
                $" {"─────",-8} {"────"}");

            foreach (var o in orders)
            {
                Console.ForegroundColor = o.Status switch
                {
                    "Pending" => ConsoleColor.Yellow,
                    "Confirmed" => ConsoleColor.Cyan,
                    "Shipped" => ConsoleColor.Blue,
                    "Delivered" => ConsoleColor.Green,
                    "Cancelled" => ConsoleColor.DarkRed,
                    _ => ConsoleColor.White
                };

                Console.WriteLine(
                    $"  {o.OrderId,-6} {o.Status,-12}" +
                    $" Rs {o.TotalAmount,-11:N2}" +
                    $" {o.ItemCount,-8} {o.CreatedAt:dd MMM yyyy}");
                Console.ResetColor();
            }

            Console.WriteLine();
            Console.WriteLine("  Enter Order ID for details / cancel");
            Console.WriteLine("  0 = Back");
            Console.Write("\n  Choice: ");

            var input = Console.ReadLine()?.Trim();
            if (!int.TryParse(input, out int oid) || oid < 0)
            {
                ConsoleWriter.WriteError("Invalid input.");
                ConsoleWriter.Pause();
                continue;
            }

            if (oid == 0) return;

            var selected = orders.FirstOrDefault(o => o.OrderId == oid);
            if (selected == null)
            {
                ConsoleWriter.WriteError("Order ID not found.");
                ConsoleWriter.Pause();
                continue;
            }

            await OrderDetailAsync(selected);
        }
    }

    // Order detail + cancel option
    private async Task OrderDetailAsync(OrderDto order)
    {
        Console.Clear();
        ConsoleWriter.WriteHeader($"Order #{order.OrderId}");

        ConsoleWriter.WriteInfo($"Status      : {order.Status}");
        ConsoleWriter.WriteInfo($"Total       : Rs {order.TotalAmount:N2}");
        ConsoleWriter.WriteInfo(
            $"Shipping to : {order.ShippingAddress ?? "—"}");
        ConsoleWriter.WriteInfo($"Notes       : {order.Notes ?? "—"}");
        ConsoleWriter.WriteInfo(
            $"Placed on   : {order.CreatedAt:dd MMM yyyy HH:mm}");

        Console.WriteLine("\n  Items:");
        Console.WriteLine(
            $"  {"Product",-28} {"Qty",-6} {"Unit Price",-14} {"Subtotal"}");
        Console.WriteLine(
            $"  {"───────",-28} {"───",-6} {"──────────",-14} {"────────"}");

        foreach (var item in order.Items)
        {
            Console.WriteLine(
                $"  {item.ProductName,-28} {item.Quantity,-6}" +
                $" Rs {item.UnitPrice,-11:N2} Rs {item.Subtotal:N2}");
        }

        Console.WriteLine();

        bool canCancel =
            order.Status == "Pending" || order.Status == "Confirmed";

        if (canCancel)
        {
            Console.WriteLine("  1. Cancel This Order");
            Console.WriteLine("  2. Back");

            if (ConsoleWriter.ReadInt("\n  Choose: ", 1, 2) == 1)
            {
                Console.Write(
                    "\n  Confirm cancel? Stock will be restored. (y/n): ");
                if (Console.ReadLine()?.Trim().ToLower() == "y")
                {
                    try
                    {
                        await _api.CancelOrderAsync(order.OrderId);
                        ConsoleWriter.WriteSuccess(
                            "Order cancelled. Stock restored.");
                    }
                    catch (ApiException ex)
                    {
                        ConsoleWriter.WriteError(ex.Message);
                    }
                    ConsoleWriter.Pause();
                }
            }
        }
        else
        {
            ConsoleWriter.WriteInfo(
                $"Cannot cancel — Status: {order.Status}");
            Console.WriteLine("\n  Press any key to go back...");
            Console.ReadKey();
        }
    }
}