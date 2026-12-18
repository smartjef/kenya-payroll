namespace KenyaPayroll;

/// <summary>How part of a month is paid.</summary>
public enum ProrationMethod
{
    /// <summary>Days employed ÷ days in the period.</summary>
    CalendarDays,
    /// <summary>Working days employed ÷ working days in the period.</summary>
    WorkingDays,
    /// <summary>Days employed (at most 30) ÷ 30.</summary>
    Fixed30Days,
}

/// <summary>Part-period pay for people who join or leave during the period.</summary>
public static class Proration
{
    /// <summary>The share of <paramref name="monthlyAmount"/> earned in <paramref name="period"/> while employed.</summary>
    /// <param name="monthlyAmount">The full amount for the period.</param>
    /// <param name="period">The pay period.</param>
    /// <param name="employed">When the person was employed.</param>
    /// <param name="method">How to count.</param>
    /// <param name="isWorkingDay">For <see cref="ProrationMethod.WorkingDays"/>; Monday to Friday when not given.</param>
    public static decimal Prorate(decimal monthlyAmount, DateRange period, DateRange employed, ProrationMethod method, Func<DateOnly, bool>? isWorkingDay = null)
    {
        var worked = employed.Intersect(period);
        if (worked is null) return 0m;
        if (worked.Value == period) return monthlyAmount;
        var share = method switch
        {
            ProrationMethod.CalendarDays => (decimal)worked.Value.Days / period.Days,
            ProrationMethod.Fixed30Days => Math.Min(30m, worked.Value.Days) / 30m,
            ProrationMethod.WorkingDays => Working(worked.Value) / (decimal)Math.Max(1, Working(period)),
            _ => throw new ArgumentOutOfRangeException(nameof(method)),
        };
        return Math.Round(monthlyAmount * share, 2, MidpointRounding.AwayFromZero);

        int Working(DateRange r) => r.EachDay().Count(d => isWorkingDay?.Invoke(d) ?? d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday));
    }
}
