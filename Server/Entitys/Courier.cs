namespace Entitys;

public class Courier
{
    public int Id { get; set; }
    public ICollection<Delivery> Deliveries { get; set; } = [];
}
