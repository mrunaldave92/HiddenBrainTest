using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace PropertyShowing.Infrastructure.Persistence.Configurations;

internal static class UtcDateTimeConversion
{
    public static readonly ValueConverter<DateTime, long> ToUtcTicks = new(
        value => value.Kind == DateTimeKind.Local ? value.ToUniversalTime().Ticks : value.Ticks,
        ticks => new DateTime(ticks, DateTimeKind.Utc));
}
