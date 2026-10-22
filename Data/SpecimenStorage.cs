using System;
using System.Collections.Generic;

namespace NMB_HlabSystem_Backend_.Doctor
{
    /// <summary>
    /// One physical specimen on an order. Each selected test gets its own line,
    /// even when other tests share its category, tube, or storage zone.
    /// </summary>
    public class SpecimenAllocation
    {
        public string StorageZone { get; set; } = SpecimenStorage.Ambient;
        public string SampleType { get; set; } = "";
        public string TubeColour { get; set; } = "";
        public List<int> TestTypeIds { get; set; } = new();
        public List<string> TestNames { get; set; } = new();

        /// <summary>Unique per test so barcodes are not collapsed across a shared tube.</summary>
        public string Key =>
            (TestTypeIds.Count == 1 ? TestTypeIds[0] + "||" : "")
            + SpecimenStorage.Key(StorageZone, SampleType, TubeColour);
    }

    /// <summary>
    /// Storage zones for haematology specimens.
    /// Ambient: coagulation, platelet studies, fresh routine counts, blood smears.
    /// Refrigerated: delayed CBCs and sample retention archives.
    /// Warm: cold agglutinins and cryoglobulins.
    /// </summary>
    public static class SpecimenStorage
    {
        public const string Ambient = "Ambient (18°C–25°C)";
        public const string Refrigerated = "Refrigerated (2°C–8°C)";
        public const string Warm = "Warm / Incubator (37°C)";

        public static bool IsKnown(string? value) =>
            value == Ambient || value == Refrigerated || value == Warm;

        public static string Key(string? zone, string? sampleType, string? tube) =>
            $"{zone}||{sampleType}||{tube}";

        public static string ZoneFor(string? testName, string? categoryName)
        {
            var blob = $"{testName} {categoryName}".ToLowerInvariant();

            if (blob.Contains("cold agglutinin") || blob.Contains("cryoglobulin"))
                return Warm;

            if (blob.Contains("retention") || blob.Contains("archive") || blob.Contains("delayed"))
                return Refrigerated;

            return Ambient;
        }

        /// <summary>Prefer a zone already stored on the specimen. Otherwise classify the test.</summary>
        public static string Resolve(string? stored, string? testName, string? categoryName) =>
            IsKnown(stored) ? stored! : ZoneFor(testName, categoryName);

        public static string Tone(string? zone) => zone switch
        {
            Refrigerated => "info",
            Warm => "warn",
            _ => "ready"
        };
    }
}
