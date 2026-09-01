namespace Entitys;

public class Order
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public int LocationId { get; set; }
    public Customer Customer { get; set; } = null!;
    public Location Location { get; set; } = null!;
    public Delivery? Delivery { get; set; }
}
