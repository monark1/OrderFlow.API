namespace OrderFlow.ConsoleClient.Models;

public sealed class ProductDto
{
    public int      Id            { get; set; }
    public string   Name          { get; set; } = string.Empty;
    public string?  Description   { get; set; }
    public decimal  Price         { get; set; }
    public int      StockQuantity { get; set; }
    public DateTime CreatedAt     { get; set; }
    public bool     IsLowStock    { get; set; }
    public bool     IsOutOfStock  { get; set; }
}
