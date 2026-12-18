using System.Globalization;

namespace KenyaPayroll.Tests;

/// <summary>
/// Statutory test pack: worked Kenyan payslips calculated by hand from the February 2026 rule table.
/// Every expected figure is shown in the comments so a payroll accountant can check it independently.
/// The rule table itself is still marked "to be verified"; when it changes, these cases are recalculated and re-signed.
/// </summary>
public class KenyaStatutoryTestPack
{
    private static readonly KenyaRuleBook Rules = KenyaRuleBook.Default;
    private static readonly DateRange Jan2027 = DateRange.Month(2027, 1);

    private static Payslip Pay(decimal basic, IReadOnlyList<DeductionInput>? deductions = null, bool disability = false) =>
        KenyaPayCalculator.Calculate(new PayslipInput(
            new EmployeeTaxProfile("EMP-001", DisabilityExemption: disability),
            Jan2027, new DateOnly(2027, 1, 28),
            [new EarningInput("BASIC", "Basic pay", basic)],
            deductions ?? []), Rules);

    [Fact]
    public void Shipped_rule_table_loads_and_is_flagged_unverified()
    {
        var r = Rules.For(new DateOnly(2027, 1, 28));
        Assert.Equal(new DateOnly(2026, 2, 1), r.EffectiveFrom);
        Assert.False(r.Verified);
        Assert.Equal(5, r.Paye.Bands.Count);
    }

    [Fact]
    public void Gross_100_000()
    {
        // NSSF 540 + 5,460 = 6,000; SHIF 2,750; AHL 1,500
        // Taxable 100,000 − 6,000 − 2,750 − 1,500 = 89,750
        // Tax 2,400 + 2,083.25 + (89,750 − 32,333) × 30% = 21,708.35; PAYE 21,708.35 − 2,400 = 19,308.35
        var s = Pay(100_000m);
        Assert.Equal(540m, s.Line("NSSF_T1"));
        Assert.Equal(5_460m, s.Line("NSSF_T2"));
        Assert.Equal(2_750m, s.Line("SHIF"));
        Assert.Equal(1_500m, s.Line("AHL"));
        Assert.Equal(89_750m, s.Line("TAXABLE_PAY"));
        Assert.Equal(19_308.35m, s.Paye);
        Assert.Equal(70_441.65m, s.NetPay);
        Assert.Equal(6_000m + 1_500m + 50m, s.EmployerCost- s.Gross);
    }

    [Fact]
    public void Gross_20_000_pays_no_paye_after_relief()
    {
        // NSSF 540 + 660 = 1,200; SHIF 550; AHL 300; taxable 17,950; tax 1,795 < relief 2,400
        var s = Pay(20_000m);
        Assert.Equal(1_200m, s.Line("NSSF_T1") + s.Line("NSSF_T2"));
        Assert.Equal(0m, s.Paye);
        Assert.Equal(17_950m, s.NetPay);
    }

    [Fact]
    public void Gross_8_000_hits_shif_minimum_and_tier_one_only()
    {
        // NSSF 480 (all Tier I); SHIF minimum 300 (2.75% = 220); AHL 120; net 7,100
        var s = Pay(8_000m);
        Assert.Equal(480m, s.Line("NSSF_T1"));
        Assert.Equal(0m, s.Line("NSSF_T2"));
        Assert.Equal(300m, s.Line("SHIF"));
        Assert.Equal(7_100m, s.NetPay);
    }

    [Fact]
    public void Gross_500_000_caps_nssf_at_upper_earnings_limit()
    {
        // NSSF 6% of 108,000 = 6,480; SHIF 13,750; AHL 7,500; taxable 472,270
        // Tax 2,400 + 2,083.25 + 439,937 × 30% = 136,464.35; PAYE 134,064.35
        var s = Pay(500_000m);
        Assert.Equal(6_480m, s.Line("NSSF_T1") + s.Line("NSSF_T2"));
        Assert.Equal(134_064.35m, s.Paye);
        Assert.Equal(338_205.65m, s.NetPay);
    }

    [Fact]
    public void Gross_1_000_000_uses_top_two_bands()
    {
        // Taxable 1,000,000 − 6,480 − 27,500 − 15,000 = 951,020
        // Tax 2,400 + 2,083.25 + 140,300.10 + 97,500 + 52,857 = 295,140.35; PAYE 292,740.35
        var s = Pay(1_000_000m);
        Assert.Equal(951_020m, s.Line("TAXABLE_PAY"));
        Assert.Equal(292_740.35m, s.Paye);
    }

    [Fact]
    public void Pension_and_insurance_premium_reduce_tax()
    {
        // Gross 150,000: NSSF 6,480; SHIF 4,125; AHL 2,250; pension 10,000 allowable (6,480 + 10,000 within the 30,000 cap)
        // Taxable 127,145; tax 32,926.85; reliefs 2,400 + 15% × 4,000 = 3,000; PAYE 29,926.85
        // Net 150,000 − 6,480 − 4,125 − 2,250 − 10,000 − 29,926.85 − 4,000 = 93,218.15
        var s = Pay(150_000m, [
            new DeductionInput("PENSION", "Staff pension scheme", 10_000m, DeductionType.RetirementContribution),
            new DeductionInput("LIFE_COVER", "Life insurance premium", 4_000m, DeductionType.InsurancePremium),
        ]);
        Assert.Equal(127_145m, s.Line("TAXABLE_PAY"));
        Assert.Equal(600m, s.Line("RELIEF_INSURANCE"));
        Assert.Equal(29_926.85m, s.Paye);
        Assert.Equal(93_218.15m, s.NetPay);
    }

    [Fact]
    public void Pension_allowance_is_capped_including_nssf()
    {
        // Pension 40,000 requested: only 30,000 − 6,480 NSSF = 23,520 is allowable before tax; the full 40,000 is still deducted
        var s = Pay(300_000m, [new DeductionInput("PENSION", "Staff pension scheme", 40_000m, DeductionType.RetirementContribution)]);
        var taxable = 300_000m - 6_480m - 8_250m - 4_500m - 23_520m;
        Assert.Equal(taxable, s.Line("TAXABLE_PAY"));
        Assert.Equal(40_000m, s.Line("PENSION"));
    }

    [Fact]
    public void Deductions_are_held_beyond_two_thirds_of_wages()
    {
        // Gross 30,000: statutory and PAYE 1,800 + 825 + 450 + 731.25 = 3,806.25
        // Limit two-thirds = 20,000, so a 25,000 loan repayment is cut to 16,193.75 and the rest is held; net is exactly one-third
        var s = Pay(30_000m, [new DeductionInput("LOAN", "Staff loan repayment", 25_000m, DeductionType.Other)]);
        Assert.Equal(731.25m, s.Paye);
        Assert.Equal(16_193.75m, s.Line("LOAN"));
        var held = Assert.Single(s.Held);
        Assert.Equal(25_000m, held.Requested);
        Assert.Equal(10_000m, s.NetPay);
    }

    [Fact]
    public void Deductions_are_taken_in_priority_order()
    {
        var s = Pay(30_000m, [
            new DeductionInput("SACCO", "Sacco savings", 10_000m, DeductionType.Other, Priority: 200),
            new DeductionInput("HELB", "HELB repayment", 10_000m, DeductionType.Other, Priority: 10),
        ]);
        Assert.Equal(10_000m, s.Line("HELB"));
        Assert.Equal(6_193.75m, s.Line("SACCO"));
    }

    [Fact]
    public void Disability_exemption()
    {
        // Gross 200,000: taxable 185,020 − 150,000 exemption = 35,020; tax 5,289.35; PAYE 2,889.35
        var s = Pay(200_000m, disability: true);
        Assert.Equal(35_020m, s.Line("TAXABLE_PAY"));
        Assert.Equal(2_889.35m, s.Paye);
    }

    [Fact]
    public void Contracted_out_employees_pay_tier_one_only()
    {
        var s = KenyaPayCalculator.Calculate(new PayslipInput(
            new EmployeeTaxProfile("EMP-002", NssfContractedOutTier2: true), Jan2027, new DateOnly(2027, 1, 28),
            [new EarningInput("BASIC", "Basic pay", 100_000m)], []), Rules);
        Assert.Equal(540m, s.Line("NSSF_T1"));
        Assert.Equal(0m, s.Line("NSSF_T2"));
    }

    [Fact]
    public void Non_taxable_earnings_count_for_shif_but_not_paye()
    {
        // A non-taxable reimbursement of 5,000 on 50,000 basic
        var s = KenyaPayCalculator.Calculate(new PayslipInput(
            new EmployeeTaxProfile("EMP-003"), Jan2027, new DateOnly(2027, 1, 28),
            [new EarningInput("BASIC", "Basic pay", 50_000m), new EarningInput("REIMB", "Mileage reimbursement", 5_000m, Taxable: false, Pensionable: false)], []), Rules);
        Assert.Equal(1_512.5m, s.Line("SHIF"));
        Assert.Equal(50_000m - 3_000m - 1_512.5m - 825m, s.Line("TAXABLE_PAY"));
    }

    [Fact]
    public void No_rules_before_the_first_table_is_an_error() =>
        Assert.Throws<InvalidOperationException>(() => KenyaPayCalculator.Calculate(new PayslipInput(
            new EmployeeTaxProfile("EMP-004"), DateRange.Month(2025, 1), new DateOnly(2025, 1, 28),
            [new EarningInput("BASIC", "Basic pay", 50_000m)], []), Rules));

    [Theory]
    [InlineData("1000", "100")]
    [InlineData("24000", "2400")]
    [InlineData("32333", "4483.25")]
    [InlineData("500000", "144783.35")]
    public void Band_tax(string taxable, string expected) =>   // as text: a double literal would not be the exact amount
        Assert.Equal(decimal.Parse(expected, CultureInfo.InvariantCulture),
            KenyaPayCalculator.BandTax(decimal.Parse(taxable, CultureInfo.InvariantCulture), Rules.Versions[0].Paye.Bands));
}

public class ProrationTests
{
    [Fact]
    public void Joiner_on_15_January_is_paid_17_of_31_days() =>
        Assert.Equal(17_000m, Proration.Prorate(31_000m, DateRange.Month(2027, 1), new DateRange(new DateOnly(2027, 1, 15)), ProrationMethod.CalendarDays));

    [Fact]
    public void Fixed_30_day_method() =>
        Assert.Equal(10_000m, Proration.Prorate(30_000m, DateRange.Month(2027, 1), new DateRange(new DateOnly(2026, 6, 1), new DateOnly(2027, 1, 10)), ProrationMethod.Fixed30Days));

    [Fact]
    public void Full_month_is_not_prorated() =>
        Assert.Equal(45_000m, Proration.Prorate(45_000m, DateRange.Month(2027, 2), new DateRange(new DateOnly(2020, 1, 1)), ProrationMethod.WorkingDays));
}
