using System.Globalization;

namespace KenyaPayroll;

/// <summary>
/// Kenyan gross-to-net for one employee and one period. Pure: no database, no clock, no I/O, so the same inputs and
/// rules always give the same payslip, in every installation and when a past period is reproduced.
///
/// Order: gross → NSSF (tiers) → SHIF → Housing Levy → allowable pre-tax deductions (capped) → disability exemption
/// → taxable pay → tax by bands → personal and insurance relief → PAYE → other deductions within the legal limit
/// → net pay; then employer contributions.
/// </summary>
public static class KenyaPayCalculator
{
    /// <summary>Shillings, rounded to the cent, half away from zero.</summary>
    private static decimal M(decimal amount) => Math.Round(amount, 2, MidpointRounding.AwayFromZero);
    private static string F(decimal amount) => amount.ToString("N2", CultureInfo.InvariantCulture);

    /// <summary>Works out one payslip with the rules in force on the pay date.</summary>
    /// <param name="input">The employee, period and pay elements.</param>
    /// <param name="ruleBook">The rules; <see cref="KenyaRuleBook.Default"/> when not given.</param>
    public static Payslip Calculate(PayslipInput input, KenyaRuleBook? ruleBook = null)
    {
        ruleBook ??= KenyaRuleBook.Default;
        return CalculateWith(input, ruleBook);
    }

    private static Payslip CalculateWith(PayslipInput input, KenyaRuleBook ruleBook)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (!input.Employee.Resident)
            throw new NotSupportedException("Non-resident employees are taxed differently and are not supported by this version.");

        var rules = ruleBook.For(input.PayDate);
        var lines = new List<PayslipLine>();
        var held = new List<HeldDeduction>();

        // 1. Earnings
        foreach (var e in input.Earnings.Where(e => e.Amount != 0))
            lines.Add(new(e.Code, e.Name, e.Reimbursement ? LineKind.Reimbursement : LineKind.Earning, M(e.Amount)));
        var pay = input.Earnings.Where(e => !e.Reimbursement).ToList();   // expenses paid back are not pay
        var gross = pay.Sum(e => e.Amount);
        var taxableEarnings = pay.Where(e => e.Taxable).Sum(e => e.Amount);
        var pensionable = Math.Max(0m, pay.Where(e => e.Pensionable).Sum(e => e.Amount));

        // 2. NSSF in two tiers on pensionable pay up to the upper earnings limit
        var n = rules.Nssf;
        var capped = Math.Min(pensionable, n.UpperEarningsLimit);
        var tier1Base = Math.Min(capped, n.LowerEarningsLimit);
        var tier2Base = Math.Max(0m, capped - n.LowerEarningsLimit);
        var nssfT1 = M(tier1Base * n.Rate);
        var nssfT2 = input.Employee.NssfContractedOutTier2 ? M(0) : M(tier2Base * n.Rate);
        lines.Add(new("NSSF_T1", "NSSF Tier I", LineKind.StatutoryDeduction, nssfT1, $"{n.Rate:P0} of {F(tier1Base)}"));
        if (!input.Employee.NssfContractedOutTier2)
            lines.Add(new("NSSF_T2", "NSSF Tier II", LineKind.StatutoryDeduction, nssfT2, $"{n.Rate:P0} of {F(tier2Base)}"));
        var nssf = nssfT1 + nssfT2;

        // 3. SHIF on gross pay, with a minimum
        var shif = gross > 0 ? M(Math.Max(rules.Shif.Minimum, gross * rules.Shif.Rate)) : M(0);
        lines.Add(new("SHIF", "Social Health Insurance Fund", LineKind.StatutoryDeduction, shif, $"{rules.Shif.Rate:P2} of {F(gross)}, minimum {F(rules.Shif.Minimum)}"));

        // 4. Affordable Housing Levy on gross pay
        var ahl = M(Math.Max(0m, gross) * rules.HousingLevy.Rate);
        lines.Add(new("AHL", "Affordable Housing Levy", LineKind.StatutoryDeduction, ahl, $"{rules.HousingLevy.Rate:P1} of {F(gross)}"));

        // 5. Allowable deductions before tax, each within its cap
        var p = rules.Paye;
        decimal Requested(DeductionType t) => input.Deductions.Where(d => d.Type == t).Sum(d => d.Amount);
        var retirementRequested = Requested(DeductionType.RetirementContribution);
        var retirementAllowable = p.RetirementCapIncludesNssf
            ? Math.Max(0m, Math.Min(nssf + retirementRequested, p.RetirementContributionCap) - nssf)
            : Math.Min(retirementRequested, p.RetirementContributionCap);
        var nssfAllowable = p.RetirementCapIncludesNssf ? Math.Min(nssf, p.RetirementContributionCap) : nssf;
        var prmfAllowable = Math.Min(Requested(DeductionType.PostRetirementMedical), p.PostRetirementMedicalCap);
        var mortgageAllowable = Math.Min(Requested(DeductionType.MortgageInterest), p.MortgageInterestCap);

        foreach (var d in input.Deductions.Where(d => d.Type is DeductionType.RetirementContribution or DeductionType.PostRetirementMedical))
            lines.Add(new(d.Code, d.Name, LineKind.PreTaxDeduction, M(d.Amount)));
        if (mortgageAllowable > 0)
            lines.Add(new("MORTGAGE_INT", "Mortgage interest allowed (information)", LineKind.Information, M(mortgageAllowable)));

        // 6. Taxable pay
        var taxable = taxableEarnings - nssfAllowable
            - (rules.Shif.DeductibleForPaye ? shif : 0m)
            - (rules.HousingLevy.DeductibleForPaye ? ahl : 0m)
            - retirementAllowable - prmfAllowable - mortgageAllowable;
        if (input.Employee.DisabilityExemption)
        {
            var exempt = Math.Min(Math.Max(taxable, 0m), p.DisabilityExemption);
            lines.Add(new("DISABILITY_EXEMPT", "Disability exemption (information)", LineKind.Information, M(exempt)));
            taxable -= exempt;
        }
        taxable = Math.Max(0m, Math.Round(taxable, 2, MidpointRounding.AwayFromZero));
        lines.Add(new("TAXABLE_PAY", "Taxable pay (information)", LineKind.Information, M(taxable)));

        // 7. Tax by bands, then reliefs (never below zero)
        var tax = BandTax(taxable, p.Bands);
        var personalRelief = Math.Min(p.PersonalRelief, tax);
        var insuranceRelief = Math.Min(Math.Min(Requested(DeductionType.InsurancePremium) * p.InsuranceReliefRate, p.InsuranceReliefCap), tax - personalRelief);
        var paye = M(Math.Max(0m, tax - personalRelief - insuranceRelief));
        lines.Add(new("TAX_CHARGED", "Tax on taxable pay (information)", LineKind.Information, M(tax)));
        lines.Add(new("RELIEF_PERSONAL", "Personal relief (information)", LineKind.Information, M(personalRelief)));
        if (insuranceRelief > 0) lines.Add(new("RELIEF_INSURANCE", "Insurance relief (information)", LineKind.Information, M(insuranceRelief)));
        lines.Add(new("PAYE", "PAYE", LineKind.Tax, paye, $"tax {F(tax)} less reliefs {F(personalRelief + insuranceRelief)}"));

        // 8. Other deductions, in priority order, within the legal limit on total deductions
        var limit = Math.Round(Math.Max(0m, gross) * rules.DeductionLimit.MaximumShareOfWages, 2, MidpointRounding.AwayFromZero);
        var committed = lines.Where(l => l.Kind is LineKind.StatutoryDeduction or LineKind.Tax or LineKind.PreTaxDeduction).Sum(l => l.Amount);
        var room = Math.Max(0m, limit - committed);
        foreach (var d in input.Deductions.Where(d => d.Type is DeductionType.InsurancePremium or DeductionType.Other).OrderBy(d => d.Priority).ThenBy(d => d.Code, StringComparer.Ordinal))
        {
            var take = Math.Min(d.Amount, room);
            if (take > 0) lines.Add(new(d.Code, d.Name, LineKind.PostTaxDeduction, M(take)));
            if (take < d.Amount)
                held.Add(new(d.Code, d.Name, M(d.Amount), M(take), "Total deductions would exceed the legal share of wages"));
            room -= take;
        }

        // 9. Employer contributions
        lines.Add(new("NSSF_ER_T1", "NSSF Tier I (employer)", LineKind.EmployerContribution, M(tier1Base * n.EmployerRate)));
        if (!input.Employee.NssfContractedOutTier2)
            lines.Add(new("NSSF_ER_T2", "NSSF Tier II (employer)", LineKind.EmployerContribution, M(tier2Base * n.EmployerRate)));
        lines.Add(new("AHL_ER", "Affordable Housing Levy (employer)", LineKind.EmployerContribution, M(Math.Max(0m, gross) * rules.HousingLevy.EmployerRate)));
        lines.Add(new("NITA", "NITA levy (employer)", LineKind.EmployerContribution, M(rules.Nita.EmployerAmountPerEmployee)));

        return new Payslip(input.Employee.EmployeeNumber, input.Period, input.PayDate, rules.EffectiveFrom, rules.Verified, lines, held);
    }

    /// <summary>Tax on taxable pay before reliefs, band by band.</summary>
    public static decimal BandTax(decimal taxable, IReadOnlyList<TaxBand> bands)
    {
        ArgumentNullException.ThrowIfNull(bands);
        decimal tax = 0, lower = 0;
        foreach (var band in bands)
        {
            if (taxable <= lower) break;
            var upper = band.UpTo ?? decimal.MaxValue;
            tax += (Math.Min(taxable, upper) - lower) * band.Rate;
            lower = upper;
        }
        return Math.Round(tax, 2, MidpointRounding.AwayFromZero);
    }
}
