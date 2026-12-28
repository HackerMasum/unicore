using UniCore.Domain.Fees;
using Xunit;

namespace UniCore.Domain.Tests;

public sealed class FeeInvoiceTests
{
    private static readonly Guid Actor = Guid.NewGuid();
    private static FeeInvoice NewBill(decimal amount = 100m) =>
        FeeInvoice.Issue(Guid.NewGuid(), " term-7 ", "Tuition", amount, Actor);

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("1.001")]
    [InlineData("10000000000")]
    public void RejectsInvalidAmounts(string input)
    {
        var amount = decimal.Parse(input, System.Globalization.CultureInfo.InvariantCulture);
        Assert.Throws<ArgumentException>(() => NewBill(amount));
        var bill = NewBill();
        Assert.Throws<ArgumentException>(() => bill.Record(amount, 0, "R1", Actor));
        Assert.Equal(0m, bill.Paid);
    }

    [Fact]
    public void PartialThenFullPayment()
    {
        var bill = NewBill();
        Assert.Equal("TERM-7", bill.Reference);
        var entry = bill.Record(40.25m, 0, " r-1 ", Actor);
        Assert.Equal(bill.Id, entry.InvoiceId);
        Assert.Equal("R-1", entry.Receipt);
        Assert.Equal(Actor, entry.RecordedBy);
        Assert.Equal(40.25m, entry.Amount);
        bill.Record(59.75m, 40.25m, "R2", Actor);
        Assert.Equal(100m, bill.Paid);
        Assert.Throws<ArgumentException>(() => bill.Record(0.01m, 100, "R3", Actor));
    }

    [Fact]
    public void RejectsStaleBalanceAndOverpayment()
    {
        var bill = NewBill();
        bill.Record(10, 0, "R1", Actor);
        Assert.Throws<InvalidOperationException>(() => bill.Record(5, 0, "R2", Actor));
        Assert.Throws<ArgumentException>(() => bill.Record(90.01m, 10, "R3", Actor));
        Assert.Equal(10m, bill.Paid);
    }

    [Fact]
    public void InvalidReceiptOrActorLeavesInvoiceUntouched()
    {
        var bill = NewBill();
        Assert.Throws<ArgumentException>(() => bill.Record(10, 0, " ", Actor));
        Assert.Throws<ArgumentException>(() => bill.Record(10, 0, "R1", Guid.Empty));
        Assert.Equal(0m, bill.Paid);
    }
}
