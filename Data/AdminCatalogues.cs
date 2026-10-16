// ============================================================
//  AdminCatalogues.cs - shared option helpers for doctor patient forms.
//  Catalogue *names* come from DB (MedicalConditions / Allergies / Medications)
//  via IDoctorWorkflowService; this type only provides selection helpers.
// ============================================================
using System;
using System.Collections.Generic;
using System.Linq;

namespace NMB_HlabSystem_Backend_.Doctor
{
    public static class AdminCatalogues
    {
        public const string None = "None";

        public static List<string> OptionsFor(
            IReadOnlyList<string> catalogue,
            string? selected)
        {
            var list = catalogue.ToList();
            if (!string.IsNullOrWhiteSpace(selected) &&
                !selected.Equals(None, StringComparison.OrdinalIgnoreCase) &&
                !list.Any(item => item.Equals(selected, StringComparison.OrdinalIgnoreCase)))
            {
                list.Insert(0, selected.Trim());
            }
            return list;
        }

        public static bool IsAllowed(
            string? value,
            IReadOnlyList<string> catalogue,
            IEnumerable<string>? alreadyOnRecord = null)
        {
            if (string.IsNullOrWhiteSpace(value))
                return false;

            var trimmed = value.Trim();
            if (trimmed.Equals(None, StringComparison.OrdinalIgnoreCase))
                return true;

            if (catalogue.Any(item =>
                    item.Equals(trimmed, StringComparison.OrdinalIgnoreCase)))
                return true;

            return alreadyOnRecord != null &&
                   alreadyOnRecord.Any(item =>
                       item.Equals(trimmed, StringComparison.OrdinalIgnoreCase));
        }
    }
}
