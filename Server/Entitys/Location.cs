namespace Entitys;

public class Location
{
    public int Id { get; set; }
    public ICollection<Order> Orders { get; set; } = [];
}
