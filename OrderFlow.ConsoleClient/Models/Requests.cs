namespace OrderFlow.ConsoleClient.Models;

public sealed class CreateCustomerRequest
{
    public string  Name    { get; set; } = string.Empty;
    public string  Email   { get; set; } = string.Empty;
    public string? Phone   { get; set; }
    public string? Address { get; set; }
}

public sealed class CreateProductRequest
{
    public string  Name          { get; set; } = string.Empty;
    public string? Description   { get; set; }
    public decimal Price         { get; set; }
    public int     StockQuantity { get; set; }
}

public sealed class CreateOrderRequest
{
    public int                    CustomerId      { get; set; }
    public List<OrderItemRequest> Items           { get; set; } = new();
    public string?                ShippingAddress { get; set; }
    public string?                Notes           { get; set; }
}

public sealed class OrderItemRequest
{
    public int ProductId { get; set; }
    public int Quantity  { get; set; }
}
