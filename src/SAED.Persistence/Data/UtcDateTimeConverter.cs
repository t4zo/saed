using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using System;

namespace SAED.Persistence.Data
{
    public class UtcDateTimeConverter : ValueConverter<DateTime, DateTime>
    {
        public UtcDateTimeConverter()
            : base(
                value => ToUtc(value),
                value => DateTime.SpecifyKind(value, DateTimeKind.Utc))
        {
        }

        private static DateTime ToUtc(DateTime value)
        {
            return value.Kind switch
            {
                DateTimeKind.Utc => value,
                DateTimeKind.Local => value.ToUniversalTime(),
                // Unspecified (ex.: default(DateTime) em LastLogin) é tratado como UTC.
                _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
            };
        }
    }
}
