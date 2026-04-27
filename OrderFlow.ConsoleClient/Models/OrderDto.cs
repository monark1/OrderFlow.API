namespace OrderFlow.ConsoleClient.Models;

public sealed class OrderDto
{
    public int              OrderId         { get; set; }
    public int              CustomerId      { get; set; }
    public string           CustomerName    { get; set; } = string.Empty;
    public string           Status          { get; set; } = string.Empty;
    public decimal          TotalAmount     { get; set; }
    public string?          ShippingAddress { get; set; }
    public string?          Notes           { get; set; }
    public DateTime         CreatedAt       { get; set; }
    public DateTime?        UpdatedAt       { get; set; }
    public int              ItemCount       { get; set; }
    public List<OrderItemDto> Items         { get; set; } = new();
}
