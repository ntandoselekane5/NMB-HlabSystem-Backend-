using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;

namespace NMB_HlabSystem_Backend_.Validation
{
    /// <summary>
    /// Shared input rules. Empty values are left to [Required]; these checks
    /// only decide whether a value that was typed is the right kind of value.
    /// </summary>
    public static class FieldRules
    {
        public const int NotesMax = 500;

        private static readonly Regex PersonNamePattern = new(
            @"^[\p{L}]+(?:[ '\-][\p{L}]+)*$",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private static readonly Regex CataloguePattern = new(
            @"^(?=.*\p{L})[\p{L}\p{N}][\p{L}\p{N}\s'./()&,:+%\-]*$",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private static readonly Regex HpcsaPattern = new(
            @"^[A-Za-z]{2}\d{5,8}$",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private static readonly Regex EmployeePattern = new(
            @"^[A-Za-z0-9]+(?:-[A-Za-z0-9]+){0,4}$",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private static readonly Regex BarcodePattern = new(
            @"^[A-Z0-9][A-Z0-9\-]{3,39}$",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private static readonly Regex UnitPattern = new(
            @"^(?=.*[\p{L}%])[\p{L}\p{N}\p{No}\s/%^.µμ*×xX\-]{1,40}$",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private static readonly Regex AidNumberPattern = new(
            @"^[A-Za-z0-9][A-Za-z0-9\-]{0,49}$",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private static readonly Regex IcdPattern = new(
            @"^[A-Za-z][A-Za-z0-9.]{1,9}$",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private static readonly Regex AddressPattern = new(
            @"^(?=.*\p{L})[\p{L}\p{N}\s,.'/#\-]{3,250}$",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        public static bool IsPersonName(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return false;
            var text = value.Trim();
            return text.Length <= 150 && PersonNamePattern.IsMatch(text);
        }

        public static bool IsCatalogueName(string? value, int max = 100)
        {
            if (string.IsNullOrWhiteSpace(value)) return false;
            var text = value.Trim();
            return text.Length <= max && CataloguePattern.IsMatch(text);
        }

        /// <summary>10-digit SA number starting with 0. Accepts spaces, dashes, and a +27 prefix.</summary>
        public static string? PhoneDigits(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            var compact = Regex.Replace(value.Trim(), @"[\s\-()]", "");
            if (compact.StartsWith("+27", StringComparison.Ordinal) && compact.Length == 12)
                compact = "0" + compact[3..];
            else if (compact.StartsWith("27", StringComparison.Ordinal) && compact.Length == 11 && compact.All(char.IsDigit))
                compact = "0" + compact[2..];
            return Regex.IsMatch(compact, @"^0\d{9}$") ? compact : null;
        }

        public static bool IsHpcsa(string? value) =>
            !string.IsNullOrWhiteSpace(value) && HpcsaPattern.IsMatch(value.Trim());

        public static bool IsEmployeeNumber(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return false;
            var text = value.Trim();
            return text.Length <= 30 && text.Any(char.IsLetter) && EmployeePattern.IsMatch(text);
        }

        public static bool IsBarcode(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return false;
            return BarcodePattern.IsMatch(value.Trim().ToUpperInvariant());
        }

        public static bool IsUnit(string? value) =>
            !string.IsNullOrWhiteSpace(value) && UnitPattern.IsMatch(value.Trim());

        public static bool IsAidNumber(string? value) =>
            string.IsNullOrWhiteSpace(value) || AidNumberPattern.IsMatch(value.Trim());

        public static bool IsIcd(string? value) =>
            string.IsNullOrWhiteSpace(value) || IcdPattern.IsMatch(value.Trim());

        public static bool IsAddress(string? value) =>
            !string.IsNullOrWhiteSpace(value) && AddressPattern.IsMatch(value.Trim());

        public static bool Within(string? value, int max) =>
            string.IsNullOrEmpty(value) || value.Trim().Length <= max;
    }

    public class PersonNameAttribute : ValidationAttribute
    {
        public PersonNameAttribute()
        {
            ErrorMessage = "Use letters only. Spaces, hyphens and apostrophes are allowed.";
        }

        public override bool IsValid(object? value)
        {
            if (value is not string text || string.IsNullOrWhiteSpace(text)) return true;
            return FieldRules.IsPersonName(text);
        }
    }

    public class CatalogueNameAttribute : ValidationAttribute
    {
        public int Max { get; set; } = 100;

        public CatalogueNameAttribute()
        {
            ErrorMessage = "Enter a name that includes letters. A number on its own is not accepted.";
        }

        public override bool IsValid(object? value)
        {
            if (value is not string text || string.IsNullOrWhiteSpace(text)) return true;
            return FieldRules.IsCatalogueName(text, Max);
        }
    }

    public class SaPhoneAttribute : ValidationAttribute
    {
        public SaPhoneAttribute()
        {
            ErrorMessage = "Enter a 10-digit South African number, for example 0821234567.";
        }

        public override bool IsValid(object? value)
        {
            if (value is not string text || string.IsNullOrWhiteSpace(text)) return true;
            return FieldRules.PhoneDigits(text) != null;
        }
    }

    public class PostalAddressAttribute : ValidationAttribute
    {
        public PostalAddressAttribute()
        {
            ErrorMessage = "Enter a street address. It can include a number, but it cannot be numbers only.";
        }

        public override bool IsValid(object? value)
        {
            if (value is not string text || string.IsNullOrWhiteSpace(text)) return true;
            return FieldRules.IsAddress(text);
        }
    }

    public class HpcsaNumberAttribute : ValidationAttribute
    {
        public HpcsaNumberAttribute()
        {
            ErrorMessage = "HPCSA number must be two letters followed by 5 to 8 digits, for example MP1234567.";
        }

        public override bool IsValid(object? value)
        {
            if (value is not string text || string.IsNullOrWhiteSpace(text)) return true;
            return FieldRules.IsHpcsa(text);
        }
    }

    public class EmployeeNumberAttribute : ValidationAttribute
    {
        public EmployeeNumberAttribute()
        {
            ErrorMessage = "Employee number must contain letters and may include digits and hyphens, for example LT-2020-014.";
        }

        public override bool IsValid(object? value)
        {
            if (value is not string text || string.IsNullOrWhiteSpace(text)) return true;
            return FieldRules.IsEmployeeNumber(text);
        }
    }

    public class AidNumberAttribute : ValidationAttribute
    {
        public AidNumberAttribute()
        {
            ErrorMessage = "Membership number can contain letters, digits and hyphens only.";
        }

        public override bool IsValid(object? value)
        {
            if (value is not string text || string.IsNullOrWhiteSpace(text)) return true;
            return FieldRules.IsAidNumber(text);
        }
    }

    public class IcdCodeAttribute : ValidationAttribute
    {
        public IcdCodeAttribute()
        {
            ErrorMessage = "Enter an ICD-10 code such as E11.9.";
        }

        public override bool IsValid(object? value)
        {
            if (value is not string text || string.IsNullOrWhiteSpace(text)) return true;
            return FieldRules.IsIcd(text);
        }
    }
}
