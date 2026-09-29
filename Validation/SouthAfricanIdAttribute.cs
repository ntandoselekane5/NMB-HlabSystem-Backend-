using System.ComponentModel.DataAnnotations;

namespace NMB_HlabSystem_Backend_.Validation
{
    // Validates a 13-digit SA ID number: format + Luhn checksum digit.
    // (Does not verify it belongs to the person - just that it's a
    // structurally valid number.)
    public class SouthAfricanIdAttribute : ValidationAttribute
    {
        public SouthAfricanIdAttribute()
        {
            ErrorMessage = "Please enter a valid 13-digit South African ID number.";
        }

        public override bool IsValid(object? value)
        {
            if (value is not string id || id.Length != 13 || !id.All(char.IsDigit))
                return false;

            return HasValidChecksum(id);
        }

        /// <summary>
        /// Returns an error message when the date of birth is implausible or does not match the
        /// YYMMDD prefix of the ID number; otherwise null.
        /// </summary>
        public static string? DateOfBirthError(string? id, DateTime dateOfBirth)
        {
            if (dateOfBirth.Date > DateTime.Today)
                return "Date of birth cannot be in the future.";
            if (dateOfBirth.Year < 1900)
                return "Please enter a valid date of birth.";
            if (id is { Length: 13 } && id[..6] != dateOfBirth.ToString("yyMMdd"))
                return "The first six digits of the SA ID number must match the date of birth (YYMMDD).";
            return null;
        }

        private static bool HasValidChecksum(string id)
        {
            int sumOdd = 0;
            for (int i = 0; i < 12; i += 2)
                sumOdd += id[i] - '0';

            string evenDigits = string.Concat(
                Enumerable.Range(0, 6).Select(i => id[i * 2 + 1]));
            long evenNumber = long.Parse(evenDigits) * 2;

            int sumEvenDigits = evenNumber.ToString()
                .Select(c => c - '0')
                .Sum();

            int total = sumOdd + sumEvenDigits;
            int checkDigit = (10 - (total % 10)) % 10;

            return checkDigit == (id[12] - '0');
        }
    }
}
