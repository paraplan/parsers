using System.Globalization;
using System.Runtime.CompilerServices;

namespace Paraplan.Parsers.Vstu.Tests;

internal static class ModuleInitializer
{
    [ModuleInitializer]
    public static void Initialize()
    {
        // Verify replaces dates and times with placeholders by default; here they are the data being checked.
        VerifierSettings.DontScrubDateTimes();

        // Write times the same way on every machine and in the same 24-hour format as the JSON output.
        // Inserted first, so it wins over Verify's own handling of TimeOnly.
        VerifierSettings.AddExtraSettings(settings => settings.Converters.Insert(0, new TimeConverter()));
    }

    private sealed class TimeConverter : WriteOnlyJsonConverter<TimeOnly>
    {
        public override void Write(VerifyJsonWriter writer, TimeOnly value) =>
            writer.WriteValue(value.ToString("HH:mm", CultureInfo.InvariantCulture));
    }
}
