using Entitys;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infastructure.Config;

public sealed class DeliveryConfiguration : IEntityTypeConfiguration<Delivery>
{
    public void Configure(EntityTypeBuilder<Delivery> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Status).HasConversion<string>();
        builder.HasOne(x => x.Courier).WithMany(x => x.Deliveries).HasForeignKey(x => x.CourierId);
        builder.HasOne(x => x.Order).WithOne(x => x.Delivery).HasForeignKey<Delivery>(x => x.OrderId);
        builder.HasIndex(x => x.OrderId).IsUnique();
    }
}
