using ElectronicsStore.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ElectronicsStore.Api.Data.Configurations;

public sealed class CancelledOrderPaymentReconciliationConfiguration
    : IEntityTypeConfiguration<CancelledOrderPaymentReconciliation>
{
    public void Configure(EntityTypeBuilder<CancelledOrderPaymentReconciliation> b)
    {
        b.Property(item => item.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        b.Property(item => item.ResolutionNote).HasMaxLength(2000);
        b.Property(item => item.ResolvedByUserId).HasMaxLength(450);
        b.HasIndex(item => item.PaymentId).IsUnique();

        b.HasOne(item => item.Order).WithMany()
            .HasForeignKey(item => item.OrderId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(item => item.Payment)
            .WithMany(payment => payment.CancelledOrderPaymentReconciliations)
            .HasForeignKey(item => new { item.OrderId, item.PaymentId })
            .HasPrincipalKey(payment => new { payment.OrderId, payment.Id })
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(item => item.ResolvedByUserId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
