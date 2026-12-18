# Contributing

Thank you for helping. Payroll is only useful if it is right, so every change comes with its evidence.

## A rate or rule has changed

1. Open a [rate change issue](../../issues/new?template=rate-change.yml) with a link to the official notice (KRA,
   NSSF, SHA, the Finance Act or a gazette notice).
2. Add a new file in `src/KenyaPayroll/Rules/` named by its first pay date (for example `2027-07-01.json`). Set
   `effectiveTo` on the previous version to the day before.
3. Add a worked payslip to `tests/KenyaPayroll.Tests/KenyaStatutoryTestPack.cs` with every figure in the comment.
4. Set `"verified": true` only when every figure has been checked against an official source, and list those sources.

## Code

- The calculator stays pure: no I/O, no clock, no randomness.
- Amounts are `decimal`, rounded to the cent half away from zero.
- Use invented people and companies in tests and examples.
- `dotnet test` must pass on .NET 8 and .NET 10, with no warnings.
