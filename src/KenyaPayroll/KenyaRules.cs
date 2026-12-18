using System.Text.Json;
using System.Text.Json.Serialization;

namespace KenyaPayroll;

/// <summary>
/// One dated version of Kenya's statutory payroll rules. A change in the law is a new rules file, not a code change,
/// and a past period keeps the version it was paid under.
/// </summary>
public sealed record KenyaRules
{
    /// <summary>Always <c>KE</c>.</summary>
    public required string Country { get; init; }
    /// <summary>The first pay date these rules apply to.</summary>
    public required DateOnly EffectiveFrom { get; init; }
    /// <summary>The last pay date these rules apply to, or <c>null</c> while they are current.</summary>
    public DateOnly? EffectiveTo { get; init; }
    /// <summary>Whether the figures have been checked against the official notices.</summary>
    public bool Verified { get; init; }
    /// <summary>What still needs checking, when <see cref="Verified"/> is false.</summary>
    public string? VerificationNote { get; init; }
    /// <summary>Where the figures come from.</summary>
    public IReadOnlyList<string> Sources { get; init; } = [];
    /// <summary>PAYE bands, reliefs and allowable deductions.</summary>
    public required PayeRules Paye { get; init; }
    /// <summary>National Social Security Fund.</summary>
    public required NssfRules Nssf { get; init; }
    /// <summary>Social Health Insurance Fund.</summary>
    public required ShifRules Shif { get; init; }
    /// <summary>Affordable Housing Levy.</summary>
    public required HousingLevyRules HousingLevy { get; init; }
    /// <summary>National Industrial Training Authority levy.</summary>
    public required NitaRules Nita { get; init; }
    /// <summary>The legal limit on total deductions.</summary>
    public required DeductionLimitRules DeductionLimit { get; init; }

    /// <summary>The pay dates these rules cover.</summary>
    [JsonIgnore]
    public DateRange Validity => new(EffectiveFrom, EffectiveTo);
}

/// <summary>A PAYE band: <paramref name="Rate"/> on taxable pay up to <paramref name="UpTo"/> (the last band has none).</summary>
public sealed record TaxBand(decimal? UpTo, decimal Rate);

/// <summary>PAYE bands, reliefs and the caps on deductions allowed before tax.</summary>
public sealed record PayeRules
{
    /// <summary>Bands in rising order.</summary>
    public required IReadOnlyList<TaxBand> Bands { get; init; }
    /// <summary>Monthly personal relief.</summary>
    public decimal PersonalRelief { get; init; }
    /// <summary>Share of insurance premiums given back as relief.</summary>
    public decimal InsuranceReliefRate { get; init; }
    /// <summary>Monthly cap on insurance relief.</summary>
    public decimal InsuranceReliefCap { get; init; }
    /// <summary>Monthly cap on pension contributions allowed before tax.</summary>
    public decimal RetirementContributionCap { get; init; }
    /// <summary>Whether NSSF counts towards <see cref="RetirementContributionCap"/>.</summary>
    public bool RetirementCapIncludesNssf { get; init; }
    /// <summary>Monthly cap on post-retirement medical fund contributions.</summary>
    public decimal PostRetirementMedicalCap { get; init; }
    /// <summary>Monthly cap on mortgage interest.</summary>
    public decimal MortgageInterestCap { get; init; }
    /// <summary>Monthly income exempt for a person with a disability exemption certificate.</summary>
    public decimal DisabilityExemption { get; init; }
}

/// <summary>NSSF: <paramref name="Rate"/> of pensionable pay, Tier I up to the lower limit, Tier II up to the upper.</summary>
public sealed record NssfRules(decimal Rate, decimal EmployerRate, decimal LowerEarningsLimit, decimal UpperEarningsLimit);

/// <summary>SHIF: <paramref name="Rate"/> of gross pay, never less than <paramref name="Minimum"/>.</summary>
public sealed record ShifRules(decimal Rate, decimal Minimum, bool DeductibleForPaye);

/// <summary>Affordable Housing Levy on gross pay, paid by employee and employer.</summary>
public sealed record HousingLevyRules(decimal Rate, decimal EmployerRate, bool DeductibleForPaye);

/// <summary>NITA levy, paid by the employer per employee per month.</summary>
public sealed record NitaRules(decimal EmployerAmountPerEmployee);

/// <summary>The largest share of wages that all deductions together may take.</summary>
public sealed record DeductionLimitRules(decimal MaximumShareOfWages, string? Note);

/// <summary>Every dated version of the rules; answers "which rules applied on this pay date?".</summary>
public sealed class KenyaRuleBook
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    private readonly List<KenyaRules> _versions;

    /// <summary>A rule book from the given versions; their dates must not overlap.</summary>
    public KenyaRuleBook(IEnumerable<KenyaRules> versions)
    {
        ArgumentNullException.ThrowIfNull(versions);
        _versions = [.. versions.OrderBy(v => v.EffectiveFrom)];
        for (var i = 1; i < _versions.Count; i++)
            if (_versions[i - 1].Validity.Overlaps(_versions[i].Validity))
                throw new ArgumentException($"Rule versions overlap: {_versions[i - 1].Validity} and {_versions[i].Validity}.", nameof(versions));
    }

    /// <summary>The versions, oldest first.</summary>
    public IReadOnlyList<KenyaRules> Versions => _versions;

    /// <summary>The rules in force on <paramref name="payDate"/>.</summary>
    /// <exception cref="InvalidOperationException">No version covers that date.</exception>
    public KenyaRules For(DateOnly payDate) =>
        _versions.LastOrDefault(v => v.Validity.Contains(payDate))
        ?? throw new InvalidOperationException($"No Kenyan statutory rules are in force on {payDate:yyyy-MM-dd}.");

    /// <summary>Reads one rules file.</summary>
    public static KenyaRules Parse(string json) =>
        JsonSerializer.Deserialize<KenyaRules>(json, Json) ?? throw new InvalidDataException("The rules file is empty.");

    /// <summary>Loads every <c>*.json</c> rules file in <paramref name="directory"/>.</summary>
    public static KenyaRuleBook LoadFrom(string directory) =>
        new(Directory.EnumerateFiles(directory, "*.json").Select(f => Parse(File.ReadAllText(f))));

    /// <summary>The rules that ship inside this package.</summary>
    public static KenyaRuleBook Default { get; } = LoadEmbedded();

    private static KenyaRuleBook LoadEmbedded()
    {
        var assembly = typeof(KenyaRuleBook).Assembly;
        return new(assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith("KenyaPayroll.Rules.", StringComparison.Ordinal) && n.EndsWith(".json", StringComparison.Ordinal))
            .Select(n =>
            {
                using var stream = assembly.GetManifestResourceStream(n)!;
                using var reader = new StreamReader(stream);
                return Parse(reader.ReadToEnd());
            }));
    }
}
