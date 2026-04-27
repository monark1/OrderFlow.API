namespace OrderFlow.ConsoleClient.Models;

public sealed class CustomerSession
{
    public int     Id      { get; set; }
    public string  Name    { get; set; } = string.Empty;
    public string  Email   { get; set; } = string.Empty;
    public string? Address { get; set; }
}

public sealed class SellerSession
{
    public string Email { get; set; } = string.Empty;
}

public sealed class CartItem
{
    public int     ProductId   { get; set; }
    public string  ProductName { get; set; } = string.Empty;
    public decimal UnitPrice   { get; set; }
    public int     Quantity    { get; set; }

    // Computed — not stored, calculated on the fly
    public decimal Subtotal => UnitPrice * Quantity;
}
