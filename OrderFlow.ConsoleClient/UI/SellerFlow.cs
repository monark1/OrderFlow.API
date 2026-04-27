using OrderFlow.ConsoleClient.Exceptions;
using OrderFlow.ConsoleClient.Models;
using OrderFlow.ConsoleClient.Services;

namespace OrderFlow.ConsoleClient.UI;

// Handles the entire seller journey:
// Login → Products (CRUD) → Low Stock → All Orders → Update Status
public sealed class SellerFlow
{
    private readonly ApiClient _api;
    private readonly SellerRegistry _sellerRegistry;

    public SellerFlow(ApiClient api, SellerRegistry sellerRegistry)
    {
        _api = api;
        _sellerRegistry = sellerRegistry;
    }

    // Entry — just ask email, register in local registry
    public async Task RunAsync()
    {
        Console.Clear();
        ConsoleWriter.WriteHeader("Seller — Login");

        var email = ConsoleWriter.ReadRequired("  Seller email: ")
                                 .Trim().ToLowerInvariant();

        _sellerRegistry.EnsureSeller(email);

        var session = new SellerSession { Email = email };

        ConsoleWriter.WriteSuccess($"Logged in as: {email}");
        ConsoleWriter.Pause();

        await HomeAsync(session);
    }

    // Seller dashboard
    private async Task HomeAsync(SellerSession session)
    {
        while (true)
        {
            Console.Clear();
            ConsoleWriter.WriteHeader($"Seller Dashboard — {session.Email}");

            Console.WriteLine("  1. View All Products");
            Console.WriteLine("  2. Add Product");
            Console.WriteLine("  3. Update Product");
            Console.WriteLine("  4. Delete Product");
            Console.WriteLine("  5. Low Stock Products");
            Console.WriteLine("  6. View All Orders");
            Console.WriteLine("  7. Update Order Status");
            Console.WriteLine("  8. Logout");

            var choice = ConsoleWriter.ReadInt("\n  Choose: ", 1, 8);

            switch (choice)
            {
                case 1: await ViewProductsAsync(session); break;
                case 2: await AddProductAsync(session); break;
                case 3: await UpdateProductAsync(session); break;
                case 4: await DeleteProductAsync(session); break;
                case 5: await LowStockAsync(); break;
                case 6: await ViewAllOrdersAsync(); break;
                case 7: await UpdateOrderStatusAsync(); break;
                case 8:
                    ConsoleWriter.WriteInfo("Logged out.");
                    ConsoleWriter.Pause();
                    return;
            }
        }
    }

    // GET /api/products — marks seller's own products
    private async Task ViewProductsAsync(SellerSession session)
    {
        Console.Clear();
        ConsoleWriter.WriteHeader("All Products");

        try
        {
            var products = await _api.GetProductsAsync();
            var ownedIds = _sellerRegistry.GetOwnedProductIds(session.Email);

            if (products.Count == 0)
            {
                ConsoleWriter.WriteInfo("No products in catalog.");
                ConsoleWriter.Pause();
                return;
            }

            Console.WriteLine();
            Console.WriteLine(
                $"  {"ID",-5} {"Name",-28} {"Price",-12} {"Stock",-8} {"Owner"}");
            Console.WriteLine(
                $"  {"──",-5} {"────",-28} {"─────",-12} {"─────",-8} {"─────"}");

            foreach (var p in products)
            {
                Console.ForegroundColor = p.IsOutOfStock ? ConsoleColor.DarkRed
                                        : p.IsLowStock ? ConsoleColor.Yellow
                                        : ConsoleColor.White;

                var owner = ownedIds.Contains(p.Id) ? "[YOURS]" : "";
                Console.WriteLine(
                    $"  {p.Id,-5} {p.Name,-28}" +
                    $" Rs {p.Price,-9:N2} {p.StockQuantity,-8} {owner}");
                Console.ResetColor();
            }
        }
        catch (ApiException ex) { ConsoleWriter.WriteError(ex.Message); }

        ConsoleWriter.Pause();
    }

    // POST /api/products + register ownership
    private async Task AddProductAsync(SellerSession session)
    {
        Console.Clear();
        ConsoleWriter.WriteHeader("Add Product");

        var request = new CreateProductRequest
        {
            Name = ConsoleWriter.ReadRequired("  Name        : "),
            Description = ConsoleWriter.ReadOptional("  Description : "),
            Price = ConsoleWriter.ReadDecimal("  Price (Rs)  : "),
            StockQuantity = ConsoleWriter.ReadIntInRange("  Stock Qty   : ", 0, 100000)
        };

        try
        {
            var product = await _api.CreateProductAsync(request);
            _sellerRegistry.AddProduct(session.Email, product.Id);

            ConsoleWriter.WriteSuccess($"Product created! ID: {product.Id}");
            ConsoleWriter.WriteInfo($"Name  : {product.Name}");
            ConsoleWriter.WriteInfo($"Price : Rs {product.Price:N2}");
            ConsoleWriter.WriteInfo($"Stock : {product.StockQuantity}");
        }
        catch (ApiException ex) { ConsoleWriter.WriteError(ex.Message); }

        ConsoleWriter.Pause();
    }

    // GET /api/products/{id} + PUT /api/products/{id}
    private async Task UpdateProductAsync(SellerSession session)
    {
        Console.Clear();
        ConsoleWriter.WriteHeader("Update Product");

        int id = ConsoleWriter.ReadIntInRange("  Product ID: ", 1, int.MaxValue);

        if (!_sellerRegistry.OwnsProduct(session.Email, id))
        {
            ConsoleWriter.WriteError("You do not own this product.");
            ConsoleWriter.Pause();
            return;
        }

        try
        {
            var current = await _api.GetProductByIdAsync(id);

            Console.WriteLine(
                "\n  Current values in [brackets]." +
                " Press Enter to keep them.\n");

            var name = ConsoleWriter.ReadStringWithDefault(
                "  Name", current.Name);
            var desc = ConsoleWriter.ReadStringWithDefault(
                "  Description", current.Description ?? "");
            var price = ConsoleWriter.ReadDecimalWithDefault(
                "  Price (Rs)", current.Price);
            var stock = ConsoleWriter.ReadIntWithDefault(
                "  Stock Qty", current.StockQuantity);

            var request = new CreateProductRequest
            {
                Name = name,
                Description = string.IsNullOrWhiteSpace(desc) ? null : desc,
                Price = price,
                StockQuantity = stock
            };

            var updated = await _api.UpdateProductAsync(id, request);

            ConsoleWriter.WriteSuccess("Product updated!");
            ConsoleWriter.WriteInfo($"Name  : {updated.Name}");
            ConsoleWriter.WriteInfo($"Price : Rs {updated.Price:N2}");
            ConsoleWriter.WriteInfo($"Stock : {updated.StockQuantity}");
        }
        catch (ApiException ex) { ConsoleWriter.WriteError(ex.Message); }

        ConsoleWriter.Pause();
    }

    // DELETE /api/products/{id} + remove from registry
    private async Task DeleteProductAsync(SellerSession session)
    {
        Console.Clear();
        ConsoleWriter.WriteHeader("Delete Product");

        int id = ConsoleWriter.ReadIntInRange("  Product ID: ", 1, int.MaxValue);

        if (!_sellerRegistry.OwnsProduct(session.Email, id))
        {
            ConsoleWriter.WriteError("You do not own this product.");
            ConsoleWriter.Pause();
            return;
        }

        try
        {
            var product = await _api.GetProductByIdAsync(id);
            ConsoleWriter.WriteInfo(
                $"Product: {product.Name}" +
                $" | Rs {product.Price:N2}" +
                $" | Stock: {product.StockQuantity}");

            Console.Write("\n  Confirm soft-delete? (y/n): ");
            if (Console.ReadLine()?.Trim().ToLower() != "y")
            {
                ConsoleWriter.WriteInfo("Cancelled.");
                ConsoleWriter.Pause();
                return;
            }

            await _api.DeleteProductAsync(id);
            _sellerRegistry.RemoveProduct(session.Email, id);

            ConsoleWriter.WriteSuccess("Product deleted.");
        }
        catch (ApiException ex) { ConsoleWriter.WriteError(ex.Message); }

        ConsoleWriter.Pause();
    }

    // GET /api/products/low-stock
    private async Task LowStockAsync()
    {
        Console.Clear();
        ConsoleWriter.WriteHeader("Low Stock Products");

        int threshold = ConsoleWriter.ReadIntWithDefault("  Threshold", 5);

        try
        {
            var products = await _api.GetLowStockProductsAsync(threshold);

            if (products.Count == 0)
            {
                ConsoleWriter.WriteSuccess(
                    $"All products above {threshold} units.");
                ConsoleWriter.Pause();
                return;
            }

            Console.WriteLine();
            Console.WriteLine(
                $"  {"ID",-5} {"Name",-28} {"Price",-12} {"Stock"}");
            Console.WriteLine(
                $"  {"──",-5} {"────",-28} {"─────",-12} {"─────"}");

            foreach (var p in products)
            {
                Console.ForegroundColor = p.StockQuantity == 0
                    ? ConsoleColor.DarkRed : ConsoleColor.Yellow;

                Console.WriteLine(
                    $"  {p.Id,-5} {p.Name,-28}" +
                    $" Rs {p.Price,-9:N2} {p.StockQuantity}");
                Console.ResetColor();
            }
        }
        catch (ApiException ex) { ConsoleWriter.WriteError(ex.Message); }

        ConsoleWriter.Pause();
    }

    // GET /api/orders — all orders for seller view
    private async Task ViewAllOrdersAsync()
    {
        while (true)
        {
            Console.Clear();
            ConsoleWriter.WriteHeader("All Orders");

            List<OrderDto> orders;
            try
            {
                orders = await _api.GetAllOrdersAsync();
            }
            catch (ApiException ex)
            {
                ConsoleWriter.WriteError(ex.Message);
                ConsoleWriter.Pause();
                return;
            }

            if (orders.Count == 0)
            {
                ConsoleWriter.WriteInfo("No orders in the system.");
                ConsoleWriter.Pause();
                return;
            }

            Console.WriteLine();
            Console.WriteLine(
                $"  {"ID",-6} {"Customer",-20} {"Status",-12}" +
                $" {"Total",-14} {"Date"}");
            Console.WriteLine(
                $"  {"──",-6} {"────────",-20} {"──────",-12}" +
                $" {"─────",-14} {"────"}");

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
                    $"  {o.OrderId,-6} {o.CustomerName,-20}" +
                    $" {o.Status,-12}" +
                    $" Rs {o.TotalAmount,-11:N2}" +
                    $" {o.CreatedAt:dd MMM yyyy}");
                Console.ResetColor();
            }

            Console.WriteLine();
            Console.WriteLine("  Enter Order ID to view details");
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

            PrintOrderDetail(selected);
        }
    }

    // Print full order detail — read only for seller
    private static void PrintOrderDetail(OrderDto order)
    {
        Console.Clear();
        ConsoleWriter.WriteHeader($"Order #{order.OrderId}");

        ConsoleWriter.WriteInfo($"Customer    : {order.CustomerName}");
        ConsoleWriter.WriteInfo($"Status      : {order.Status}");
        ConsoleWriter.WriteInfo($"Total       : Rs {order.TotalAmount:N2}");
        ConsoleWriter.WriteInfo(
            $"Shipping to : {order.ShippingAddress ?? "—"}");
        ConsoleWriter.WriteInfo($"Notes       : {order.Notes ?? "—"}");
        ConsoleWriter.WriteInfo(
            $"Placed on   : {order.CreatedAt:dd MMM yyyy HH:mm}");

        if (order.UpdatedAt.HasValue)
            ConsoleWriter.WriteInfo(
                $"Updated     : {order.UpdatedAt:dd MMM yyyy HH:mm}");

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
        ConsoleWriter.Pause();
    }

    // PATCH /api/orders/{id}/status
    private async Task UpdateOrderStatusAsync()
    {
        Console.Clear();
        ConsoleWriter.WriteHeader("Update Order Status");

        int orderId = ConsoleWriter.ReadIntInRange(
            "  Order ID: ", 1, int.MaxValue);

        try
        {
            var order = await _api.GetOrderByIdAsync(orderId);

            ConsoleWriter.WriteInfo($"Customer       : {order.CustomerName}");
            ConsoleWriter.WriteInfo($"Current Status : {order.Status}");
            ConsoleWriter.WriteInfo($"Total          : Rs {order.TotalAmount:N2}");

            Console.WriteLine("\n  New status:");
            Console.WriteLine("  1. Confirmed");
            Console.WriteLine("  2. Shipped");
            Console.WriteLine("  3. Delivered");
            Console.WriteLine("  4. Back");

            var choice = ConsoleWriter.ReadInt("\n  Choose: ", 1, 4);
            if (choice == 4) return;

            // 1=Confirmed, 2=Shipped, 3=Delivered — matches OrderStatus enum
            await _api.UpdateOrderStatusAsync(orderId, choice);

            var statusName = choice switch
            {
                1 => "Confirmed",
                2 => "Shipped",
                3 => "Delivered",
                _ => "Unknown"
            };

            ConsoleWriter.WriteSuccess(
                $"Order #{orderId} updated to {statusName}.");
        }
        catch (ApiException ex) { ConsoleWriter.WriteError(ex.Message); }

        ConsoleWriter.Pause();
    }
}