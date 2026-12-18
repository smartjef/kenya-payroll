
namespace KenyaPayroll.Tests;

public sealed class ReimbursementTests
{
    private static readonly KenyaRuleBook Rules = KenyaRuleBook.Default;

    private static Payslip Pay(params EarningInput[] earnings) => KenyaPayCalculator.Calculate(new PayslipInput(
        new EmployeeTaxProfile("EMP-001"), DateRange.Month(2027, 1), new DateOnly(2027, 1, 28), earnings, []), Rules);

    [Fact]
    public void Expenses_repaid_are_outside_gross_tax_and_levies_but_paid_with_net_pay()
    {
        var plain = Pay(new EarningInput("BASIC", "Basic pay", 50_000m));
        var with = Pay(new EarningInput("BASIC", "Basic pay", 50_000m), new EarningInput("EXP-00001", "Expenses: taxi", 1_250m, Taxable: false, Reimbursement: true));
        Assert.Equal(plain.Gross, with.Gross);
        Assert.Equal(plain.Line("SHIF"), with.Line("SHIF"));
        Assert.Equal(plain.Line("AHL"), with.Line("AHL"));
        Assert.Equal(plain.Paye, with.Paye);
        Assert.Equal(plain.NetPay + 1_250m, with.NetPay);
        Assert.Equal(LineKind.Reimbursement, with.Lines.Single(l => l.Code == "EXP-00001").Kind);
    }
}
