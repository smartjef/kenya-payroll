# KenyaPayroll

[![CI](https://github.com/smartjef/kenya-payroll/actions/workflows/ci.yml/badge.svg)](https://github.com/smartjef/kenya-payroll/actions/workflows/ci.yml)
[![Licence: MIT](https://img.shields.io/badge/licence-MIT-blue.svg)](LICENSE)
![.NET 8 | 10](https://img.shields.io/badge/.NET-8%20%7C%2010-512BD4)

Kenyan gross-to-net payroll for .NET: **PAYE, NSSF, SHIF, the Affordable Housing Levy and NITA**, on one payslip.

- **Rates are data, not code.** Each version of the law is a dated JSON file. A payslip uses the version in force on
  its pay date, so past periods still give the same answer after the law changes.
- **Pure functions.** No database, no clock, no I/O. The same input always gives the same payslip.
- **Every line explains itself.** Each payslip line carries its basis, for example `2.75% of 150,000.00, minimum 300.00`.
- **Checked by hand.** The tests are worked payslips with every figure shown in the comments, so a payroll accountant
  can check them without reading C#.

> **The rates are not yet verified.** The shipped table (in force from 1 February 2026) was compiled from secondary
> sources and is marked `"verified": false`. Every payslip carries `RulesVerified`. Check the figures against KRA,
> NSSF and SHA notices before you pay anyone with them, and please
> [open an issue](../../issues/new?template=rate-change.yml) with a source if you find a difference.

## Install

It isn't on NuGet yet. Until it is, add the project to your solution:

```bash
git clone https://github.com/smartjef/kenya-payroll.git
dotnet add reference kenya-payroll/src/KenyaPayroll/KenyaPayroll.csproj
```

or download the `.nupkg` from the latest [CI run](https://github.com/smartjef/kenya-payroll/actions/workflows/ci.yml).
It targets .NET 8 and .NET 10 and has no dependencies.

## Use

```csharp
using KenyaPayroll;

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

payslip.Gross;        // 150,000.00
payslip.Paye;         //  29,926.85
payslip.NetPay;       //  93,218.15
payslip.EmployerCost; // 158,780.00
```

Run the full example with `dotnet run --project samples/Quickstart`:

```
Basic pay                                   150,000.00
NSSF Tier I                                     540.00  6% of 9,000.00
NSSF Tier II                                  5,940.00  6% of 99,000.00
Social Health Insurance Fund                  4,125.00  2.75% of 150,000.00, minimum 300.00
Affordable Housing Levy                       2,250.00  1.5% of 150,000.00
Staff pension scheme                         10,000.00
Taxable pay (information)                   127,145.00
Tax on taxable pay (information)             32,926.85
Personal relief (information)                 2,400.00
Insurance relief (information)                  600.00
PAYE                                         29,926.85  tax 32,926.85 less reliefs 3,000.00
Life insurance premium                        4,000.00
NSSF Tier I (employer)                          540.00
NSSF Tier II (employer)                       5,940.00
Affordable Housing Levy (employer)            2,250.00
NITA levy (employer)                             50.00
```

## What it covers

The order follows the law:

1. Gross pay. Reimbursed expenses are paid with net pay but are not pay.
2. NSSF in two tiers on pensionable pay, up to the upper earnings limit. Tier II can be contracted out.
3. SHIF on gross pay, with its minimum.
4. The Affordable Housing Levy on gross pay.
5. Deductions allowed before tax, each within its cap: pension (with NSSF counted towards the cap), post-retirement
   medical fund and mortgage interest.
6. The disability exemption.
7. PAYE by bands, less personal relief and insurance relief.
8. Other deductions in priority order, within the legal limit of two-thirds of wages. Anything that doesn't fit is
   reported in `Held`, not taken.
9. Employer contributions: NSSF, the Housing Levy and NITA.

`Proration.Prorate` pays joiners and leavers for part of a month, by calendar days, working days or a fixed 30 days.

**Not covered yet:** non-resident employees (refused with `NotSupportedException` rather than taxed wrongly),
benefits in kind, low-interest loan fringe benefit tax, and P9/P10 returns. Contributions are welcome.

## Your own rates

```csharp
var rules = KenyaRuleBook.LoadFrom("path/to/rules");   // every *.json file there
var payslip = KenyaPayCalculator.Calculate(input, rules);
```

Copy [`src/KenyaPayroll/Rules/2026-02-01.json`](src/KenyaPayroll/Rules/2026-02-01.json), give it new dates, and
close the old version with `effectiveTo`. Versions may not overlap.

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md). Rate changes need a link to the official source and a worked payslip test.

## Licence

[MIT](LICENSE). This library is not tax advice; you remain responsible for what you pay and file.
