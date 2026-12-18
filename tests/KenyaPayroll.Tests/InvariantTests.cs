namespace KenyaPayroll.Tests;

/// <summary>Rules that hold for any pay, checked over a spread of amounts.</summary>
public class InvariantTests
{
    private static readonly DateOnly PayDate = new(2027, 1, 28);

    public static TheoryData<int> Amounts()
    {
        var data = new TheoryData<int>();
        foreach (var a in new[] { 0, 1, 5_000, 9_000, 9_001, 24_000, 32_333, 50_000, 108_000, 108_001, 250_000, 800_000, 2_500_000 })
            data.Add(a);
        return data;
    }

    private static Payslip Pay(decimal basic) => KenyaPayCalculator.Calculate(new PayslipInput(
        new EmployeeTaxProfile("EMP-100"), DateRange.Month(2027, 1), PayDate,
        [new EarningInput("BASIC", "Basic pay", basic)], []));

    [Theory, MemberData(nameof(Amounts))]
    public void Net_pay_is_gross_less_what_is_taken(int basic)
    {
        var s = Pay(basic);
        Assert.Equal(s.Gross - s.EmployeeDeductions, s.NetPay);
        Assert.True(s.NetPay <= s.Gross);
        Assert.True(s.Paye >= 0);
    }

    [Theory, MemberData(nameof(Amounts))]
    public void Every_amount_is_in_whole_cents(int basic) =>
        Assert.All(Pay(basic).Lines, l => Assert.Equal(Math.Round(l.Amount, 2), l.Amount));

    [Fact]
    public void More_pay_never_means_less_take_home()
    {
        decimal previous = -1;
        for (var basic = 0m; basic <= 1_000_000m; basic += 2_500m)
        {
            var net = Pay(basic).NetPay;
            Assert.True(net >= previous, $"net pay fell at {basic}");
            previous = net;
        }
    }

    [Fact]
    public void Default_rule_book_ships_with_the_package() =>
        Assert.NotEmpty(KenyaRuleBook.Default.Versions);

    [Fact]
    public void A_payslip_says_whether_its_rules_are_verified() =>
        Assert.Equal(KenyaRuleBook.Default.For(PayDate).Verified, Pay(50_000m).RulesVerified);

    [Fact]
    public void Non_residents_are_refused_rather_than_taxed_wrongly() =>
        Assert.Throws<NotSupportedException>(() => KenyaPayCalculator.Calculate(new PayslipInput(
            new EmployeeTaxProfile("EMP-101", Resident: false), DateRange.Month(2027, 1), PayDate,
            [new EarningInput("BASIC", "Basic pay", 50_000m)], [])));
}

public class RuleBookTests
{
    private static KenyaRules With(DateOnly from, DateOnly? to) => KenyaRuleBook.Default.Versions[0] with { EffectiveFrom = from, EffectiveTo = to };

    [Fact]
    public void Picks_the_version_in_force_on_the_pay_date()
    {
        var old = With(new(2025, 1, 1), new(2025, 12, 31)) with { Paye = KenyaRuleBook.Default.Versions[0].Paye with { PersonalRelief = 1_000m } };
        var book = new KenyaRuleBook([With(new(2026, 1, 1), null), old]);
        Assert.Equal(1_000m, book.For(new(2025, 6, 30)).Paye.PersonalRelief);
        Assert.Equal(new DateOnly(2026, 1, 1), book.For(new(2026, 6, 30)).EffectiveFrom);
    }

    [Fact]
    public void Overlapping_versions_are_refused() =>
        Assert.Throws<ArgumentException>(() => new KenyaRuleBook([With(new(2025, 1, 1), new(2025, 12, 31)), With(new(2025, 6, 1), null)]));

    [Fact]
    public void A_rules_file_round_trips_from_json()
    {
        var json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "KenyaPayroll", "Rules", "2026-02-01.json"));
        Assert.Equal(KenyaRuleBook.Default.Versions[0].Paye.Bands, KenyaRuleBook.Parse(json).Paye.Bands);
    }
}

public class DateRangeTests
{
    [Fact]
    public void Month_covers_every_day() => Assert.Equal(28, DateRange.Month(2027, 2).Days);

    [Fact]
    public void An_end_before_the_start_is_refused() =>
        Assert.Throws<ArgumentException>(() => new DateRange(new(2027, 1, 2), new(2027, 1, 1)));

    [Fact]
    public void Ranges_that_do_not_meet_have_no_intersection() =>
        Assert.Null(DateRange.Month(2027, 1).Intersect(DateRange.Month(2027, 3)));

    [Fact]
    public void An_open_range_intersects_up_to_the_other_end() =>
        Assert.Equal(new DateRange(new(2027, 1, 15), new(2027, 1, 31)), new DateRange(new(2027, 1, 15)).Intersect(DateRange.Month(2027, 1)));
}
