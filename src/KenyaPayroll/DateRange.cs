namespace KenyaPayroll;

/// <summary>A run of whole days. <see cref="End"/> is inclusive; <c>null</c> means "still open".</summary>
public readonly record struct DateRange
{
    /// <summary>The first day.</summary>
    public DateOnly Start { get; }

    /// <summary>The last day, inclusive, or <c>null</c> when the range has no end yet.</summary>
    public DateOnly? End { get; }

    /// <summary>A range from <paramref name="start"/> to <paramref name="end"/> inclusive.</summary>
    public DateRange(DateOnly start, DateOnly? end = null)
    {
        if (end is { } e && e < start)
            throw new ArgumentException($"The range ends ({e:yyyy-MM-dd}) before it starts ({start:yyyy-MM-dd}).", nameof(end));
        Start = start;
        End = end;
    }

    /// <summary>One calendar month.</summary>
    public static DateRange Month(int year, int month)
    {
        var first = new DateOnly(year, month, 1);
        return new DateRange(first, first.AddMonths(1).AddDays(-1));
    }

    /// <summary>Whether <paramref name="day"/> falls inside the range.</summary>
    public bool Contains(DateOnly day) => day >= Start && (End is null || day <= End);

    /// <summary>Whether the two ranges share at least one day.</summary>
    public bool Overlaps(DateRange other) =>
        (End is null || other.Start <= End) && (other.End is null || Start <= other.End);

    /// <summary>The days both ranges share, or <c>null</c> when they share none.</summary>
    public DateRange? Intersect(DateRange other)
    {
        if (!Overlaps(other)) return null;
        var start = Start > other.Start ? Start : other.Start;
        DateOnly? end = (End, other.End) switch
        {
            (null, null) => null,
            (null, var e) => e,
            (var e, null) => e,
            var (a, b) => a < b ? a : b,
        };
        return new DateRange(start, end);
    }

    /// <summary>The number of days, counting both ends.</summary>
    public int Days => End is { } e ? e.DayNumber - Start.DayNumber + 1
        : throw new InvalidOperationException("An open-ended range has no length.");

    /// <summary>Every day in the range, in order.</summary>
    public IEnumerable<DateOnly> EachDay()
    {
        for (var d = Start; d <= (End ?? throw new InvalidOperationException("An open-ended range has no end.")); d = d.AddDays(1))
            yield return d;
    }

    /// <inheritdoc />
    public override string ToString() => End is { } e ? $"{Start:yyyy-MM-dd}..{e:yyyy-MM-dd}" : $"{Start:yyyy-MM-dd}..";
}
