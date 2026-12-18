namespace KenyaPayroll;

/// <summary>What a payslip line is. A reimbursement (expenses paid back) is not pay: it is outside gross pay, tax and
/// levies, but paid out with net pay.</summary>
public enum LineKind
{
    /// <summary>Pay.</summary>
    Earning,
    /// <summary>NSSF, SHIF or the Housing Levy, taken from the employee.</summary>
    StatutoryDeduction,
    /// <summary>Taken from pay and allowed (up to a cap) before tax.</summary>
    PreTaxDeduction,
    /// <summary>PAYE.</summary>
    Tax,
    /// <summary>A relief against tax.</summary>
    Relief,
    /// <summary>Taken from pay after tax.</summary>
    PostTaxDeduction,
    /// <summary>Paid by the employer on top of gross pay.</summary>
    EmployerContribution,
    /// <summary>Shown for explanation; not added to any total.</summary>
    Information,
    /// <summary>Expenses paid back.</summary>
    Reimbursement,
}

/// <summary>A pay element for the period, already prorated, in shillings.</summary>
public sealed record EarningInput(string Code, string Name, decimal Amount, bool Taxable = true, bool Pensionable = true, bool Reimbursement = false);

/// <summary>A deduction. When wages run short, lower <paramref name="Priority"/> numbers are taken first.</summary>
public sealed record DeductionInput(string Code, string Name, decimal Amount, DeductionType Type, int Priority = 100);

/// <summary>How a deduction is treated for tax.</summary>
public enum DeductionType
{
    /// <summary>Registered pension or provident fund: allowed before tax up to the cap.</summary>
    RetirementContribution,
    /// <summary>Post-retirement medical fund: allowed before tax up to its cap.</summary>
    PostRetirementMedical,
    /// <summary>Mortgage interest on an owner-occupied home: allowed up to its cap. Information only; not taken from pay.</summary>
    MortgageInterest,
    /// <summary>Life, education or health insurance premium paid through payroll: earns insurance relief.</summary>
    InsurancePremium,
    /// <summary>Loans, advances, sacco, union dues, HELB, welfare, court orders: after tax, no relief.</summary>
    Other,
}

/// <summary>What about the employee changes their tax.</summary>
public sealed record EmployeeTaxProfile(
    string EmployeeNumber,
    bool Resident = true,
    bool DisabilityExemption = false,
    bool NssfContractedOutTier2 = false);

/// <summary>Everything needed to work out one payslip.</summary>
public sealed record PayslipInput(
    EmployeeTaxProfile Employee,
    DateRange Period,
    DateOnly PayDate,
    IReadOnlyList<EarningInput> Earnings,
    IReadOnlyList<DeductionInput> Deductions);

/// <summary>One line of a payslip. <paramref name="Basis"/> says how it was worked out.</summary>
public sealed record PayslipLine(string Code, string Description, LineKind Kind, decimal Amount, string? Basis = null);

/// <summary>A deduction that could not be taken in full because of the legal limit.</summary>
public sealed record HeldDeduction(string Code, string Name, decimal Requested, decimal Taken, string Reason);

/// <summary>The result: every line, with totals worked out from them.</summary>
public sealed record Payslip(
    string EmployeeNumber,
    DateRange Period,
    DateOnly PayDate,
    DateOnly RulesEffectiveFrom,
    bool RulesVerified,
    IReadOnlyList<PayslipLine> Lines,
    IReadOnlyList<HeldDeduction> Held)
{
    private decimal Sum(params LineKind[] kinds) => Lines.Where(l => kinds.Contains(l.Kind)).Sum(l => l.Amount);

    /// <summary>Gross pay.</summary>
    public decimal Gross => Sum(LineKind.Earning);
    /// <summary>PAYE.</summary>
    public decimal Paye => Sum(LineKind.Tax);
    /// <summary>Everything taken from the employee.</summary>
    public decimal EmployeeDeductions => Sum(LineKind.StatutoryDeduction, LineKind.PreTaxDeduction, LineKind.Tax, LineKind.PostTaxDeduction);
    /// <summary>Expenses paid back.</summary>
    public decimal Reimbursed => Sum(LineKind.Reimbursement);
    /// <summary>What the employee is paid.</summary>
    public decimal NetPay => Gross - EmployeeDeductions + Reimbursed;
    /// <summary>Gross pay plus the employer's contributions.</summary>
    public decimal EmployerCost => Gross + Sum(LineKind.EmployerContribution);
    /// <summary>The total of the lines with this code (0 when there are none).</summary>
    public decimal Line(string code) => Lines.Where(l => l.Code == code).Sum(l => l.Amount);
}
