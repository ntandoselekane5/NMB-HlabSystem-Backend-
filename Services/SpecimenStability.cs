using NMB_HlabSystem_Backend_.Models;

namespace NMB_HlabSystem_Backend_.Services;

/// <summary>
/// The due time starts when the specimen is booked in. It is the earlier of the specimen
/// viability window and the refrigerated stability window for that test, falling back to the sample type.
/// </summary>
public static class SpecimenStability
{
    public static (int Viability, int Refrigerated) Windows(TestType? test)
    {
        if (test == null) return (0, 0);
        var viability = test.SpecimenViabilityMinutes ?? test.SampleType?.SpecimenViabilityMinutes ?? 0;
        var refrigerated = test.RefrigeratedStabilityMinutes ?? test.SampleType?.RefrigeratedStabilityMinutes ?? 0;
        return (viability, refrigerated);
    }

    public static DateTime? DueAt(DateTime receivedAt, TestType? test)
    {
        var (viability, refrigerated) = Windows(test);
        var minutes = Earlier(viability, refrigerated);
        return minutes > 0 ? receivedAt.AddMinutes(minutes) : null;
    }

    public static string Describe(int viability, int refrigerated)
    {
        var limit = Earlier(viability, refrigerated);
        if (limit <= 0)
            return "The lab manager has not set a specimen viability or refrigerated stability window for this test.";

        if (viability > 0 && refrigerated > 0)
            return $"Due at the earlier of specimen viability ({Label(viability)}) and refrigerated stability ({Label(refrigerated)}), counted from when the sample is booked in.";

        var which = viability > 0 ? "specimen viability" : "refrigerated stability";
        return $"Due {Label(limit)} after the sample is booked in, from the {which} window set for this test.";
    }

    public static string Label(int minutes)
    {
        if (minutes <= 0) return "not set";
        if (minutes % 1440 == 0 && minutes >= 1440) return minutes == 1440 ? "24 h" : $"{minutes / 1440} d";
        if (minutes % 60 == 0) return $"{minutes / 60} h";
        return $"{minutes} min";
    }

    private static int Earlier(int viability, int refrigerated)
    {
        if (viability > 0 && refrigerated > 0) return Math.Min(viability, refrigerated);
        return Math.Max(viability, refrigerated);
    }
}
