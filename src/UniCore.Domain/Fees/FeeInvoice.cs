namespace UniCore.Domain.Fees;

public sealed class FeeInvoice
{
    private FeeInvoice() { }
    public Guid Id { get; private set; }
    public Guid StudentId { get; private set; }
    public string Reference { get; private set; } = "";
    public string Description { get; private set; } = "";
    public decimal Amount { get; private set; }
    public decimal Paid { get; private set; }
    public Guid CreatedBy { get; private set; }
    public DateTime CreatedUtc { get; private set; }

    internal static string CheckReference(string? value)
    {
        var code = value?.Trim().ToUpperInvariant() ?? "";
        if (code.Length is < 1 or > 48 || code.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-' && c != '/'))
            throw new ArgumentException("Use 1-48 letters, digits, hyphens or slashes for the reference.");
        return code;
    }

    private static void CheckAmount(decimal amount)
    {
        if (amount <= 0 || amount > 9999999999.99m || decimal.Round(amount, 2) != amount)
            throw new ArgumentException("Enter a positive BDT amount with at most two decimal places.");
    }

    public static FeeInvoice Issue(Guid student, string? reference, string? description, decimal amount, Guid actor)
    {
        CheckAmount(amount);
        if (student == Guid.Empty || actor == Guid.Empty) throw new ArgumentException("Missing student or operator.");
        var label = description?.Trim() ?? "";
        if (label.Length is < 1 or > 160 || label.Any(char.IsControl))
            throw new ArgumentException("Enter a fee description of 1-160 characters.");
        return new FeeInvoice { Id = Guid.NewGuid(), StudentId = student, Reference = CheckReference(reference),
            Description = label, Amount = amount, CreatedBy = actor, CreatedUtc = DateTime.UtcNow };
    }

    public FeePayment Record(decimal amount, decimal expectedPaid, string? receipt, Guid actor)
    {
        CheckAmount(amount);
        if (actor == Guid.Empty) throw new ArgumentException("Missing operator.");
        if (expectedPaid != Paid) throw new InvalidOperationException("Balance changed. Refresh before recording.");
        if (amount > Amount - Paid) throw new ArgumentException("Payment exceeds outstanding balance.");
        var entry = new FeePayment(Id, amount, CheckReference(receipt), actor);
        Paid += amount;
        return entry;
    }
}

public sealed class FeePayment
{
    private FeePayment() { }
    internal FeePayment(Guid invoice, decimal amount, string receipt, Guid actor)
    {
        Id = Guid.NewGuid();
        InvoiceId = invoice;
        Amount = amount;
        Receipt = receipt;
        RecordedBy = actor;
        RecordedUtc = DateTime.UtcNow;
    }
    public Guid Id { get; private set; }
    public Guid InvoiceId { get; private set; }
    public decimal Amount { get; private set; }
    public string Receipt { get; private set; } = "";
    public Guid RecordedBy { get; private set; }
    public DateTime RecordedUtc { get; private set; }
}
