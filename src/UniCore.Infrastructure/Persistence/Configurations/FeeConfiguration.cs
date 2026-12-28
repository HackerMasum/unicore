using Microsoft.EntityFrameworkCore;
using UniCore.Domain.Fees;
using UniCore.Domain.Students;
using UniCore.Infrastructure.Identity;

namespace UniCore.Infrastructure.Persistence.Configurations;

internal static class FeeConfiguration
{
    public static void Configure(ModelBuilder builder)
    {
        var bill = builder.Entity<FeeInvoice>();
        bill.ToTable("fee_invoices", t => t.HasCheckConstraint("CK_fee_balance",
            "\"Amount\" > 0 AND \"Paid\" BETWEEN 0 AND \"Amount\""));
        bill.HasKey(x => x.Id);
        bill.Property(x => x.Reference).HasMaxLength(48).IsRequired();
        bill.Property(x => x.Description).HasMaxLength(160).IsRequired();
        bill.HasIndex(x => new { x.StudentId, x.Reference }).IsUnique();
        bill.Property(x => x.Amount).HasPrecision(12, 2);
        bill.Property(x => x.Paid).HasPrecision(12, 2).IsConcurrencyToken();
        bill.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
        bill.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.CreatedBy).OnDelete(DeleteBehavior.Restrict);

        var payment = builder.Entity<FeePayment>();
        payment.ToTable("fee_payments", t => t.HasCheckConstraint("CK_fee_payment", "\"Amount\" > 0"));
        payment.HasKey(x => x.Id);
        payment.Property(x => x.Amount).HasPrecision(12, 2);
        payment.Property(x => x.Receipt).HasMaxLength(48).IsRequired();
        payment.HasIndex(x => x.Receipt).IsUnique();
        payment.HasOne<FeeInvoice>().WithMany().HasForeignKey(x => x.InvoiceId).OnDelete(DeleteBehavior.Restrict);
        payment.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.RecordedBy).OnDelete(DeleteBehavior.Restrict);
    }
}
