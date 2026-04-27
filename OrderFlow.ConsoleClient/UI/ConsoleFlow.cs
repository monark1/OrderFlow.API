using OrderFlow.ConsoleClient.Services;
using OrderFlow.ConsoleClient.UI;

namespace OrderFlow.ConsoleClient.UI;

// Entry point of the console UI.
// Only responsibility: show main menu and route to
// CustomerFlow or SellerFlow based on user choice.
public sealed class ConsoleFlow
{
    private readonly CustomerFlow _customerFlow;
    private readonly SellerFlow _sellerFlow;

    public ConsoleFlow(
        ApiClient apiClient,
        SellerRegistry sellerRegistry,
        CartService cartService)
    {
        // Pass shared dependencies down to each flow
        _customerFlow = new CustomerFlow(apiClient, cartService);
        _sellerFlow = new SellerFlow(apiClient, sellerRegistry);
    }

    public async Task RunAsync()
    {
        while (true)
        {
            Console.Clear();
            ConsoleWriter.WriteHeader("OrderFlow — E-Commerce Order Management");

            Console.WriteLine("  1. Customer");
            Console.WriteLine("  2. Seller");
            Console.WriteLine("  3. Exit");

            var choice = ConsoleWriter.ReadInt("\n  Choose: ", 1, 3);

            switch (choice)
            {
                case 1: await _customerFlow.RunAsync(); break;
                case 2: await _sellerFlow.RunAsync(); break;
                case 3:
                    Console.WriteLine("\n  Goodbye!\n");
                    return;
            }
        }
    }
}