namespace CeVsZen;

// The source object: plain classes, no Code Effects attributes needed.
public class Order
{
	public int Id { get; set; }
	public decimal Total { get; set; }
	public string Country { get; set; }

	// Reference collection: items are objects with their own fields
	public List<OrderLine> Lines { get; set; } = new();

	// Value collection: items are plain values
	public List<string> Tags { get; set; } = new();
}

public class OrderLine
{
	public string Sku { get; set; }
	public int Quantity { get; set; }
	public decimal Price { get; set; }
}
