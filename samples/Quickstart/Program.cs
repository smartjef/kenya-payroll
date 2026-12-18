using System.Globalization;
using KenyaPayroll;

// One month's pay for an invented employee: KES 150,000 basic, a staff pension and a life cover premium.
var payslip = KenyaPayCalculator.Calculate(new PayslipInput(
    new EmployeeTaxProfile("EMP-001"),
    DateRange.Month(2027, 1),
    PayDate: new DateOnly(2027, 1, 28),
    Earnings: [new EarningInput("BASIC", "Basic pay", 150_000m)],
    Deductions:
    [
        new DeductionInput("PENSION", "Staff pension scheme", 10_000m, DeductionType.RetirementContribution),
        new DeductionInput("LIFE", "Life insurance premium", 4_000m, DeductionType.InsurancePremium),
    ]));

static string Kes(decimal amount) => amount.ToString("N2", CultureInfo.InvariantCulture).PadLeft(12);

foreach (var line in payslip.Lines)
    Console.WriteLine($"{line.Description,-42}{Kes(line.Amount)}  {line.Basis}");
Console.WriteLine();
Console.WriteLine($"{"Gross pay",-42}{Kes(payslip.Gross)}");
Console.WriteLine($"{"PAYE",-42}{Kes(payslip.Paye)}");
Console.WriteLine($"{"Net pay",-42}{Kes(payslip.NetPay)}");
Console.WriteLine($"{"Cost to employer",-42}{Kes(payslip.EmployerCost)}");
if (!payslip.RulesVerified)
    Console.WriteLine($"\nNote: the rates in force from {payslip.RulesEffectiveFrom:d MMMM yyyy} are not yet verified against official notices.");
