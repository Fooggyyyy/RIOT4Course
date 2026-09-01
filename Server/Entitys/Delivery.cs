namespace Entitys;

public class Delivery
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public int? CourierId { get; set; }
    public DeliveryStatus Status { get; set; }
    public Order Order { get; set; } = null!;
    public Courier? Courier { get; set; }
}
