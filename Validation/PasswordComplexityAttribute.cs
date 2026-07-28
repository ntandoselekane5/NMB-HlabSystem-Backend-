using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;

namespace NMB_HlabSystem_Backend_.Validation
{
    // Enforces: 8+ chars, 1 uppercase, 1 number, 1 special character.
    // Use this ONE attribute everywhere a password is set, so the rule
    // can never drift between registration / change-password / reset-password.
    public class PasswordComplexityAttribute : ValidationAttribute
    {
        private static readonly Regex Rule = new(
            @"^(?=.*[A-Z])(?=.*\d)(?=.*[^a-zA-Z\d]).{8,}$",
            RegexOptions.Compiled);

        public PasswordComplexityAttribute()
        {
            ErrorMessage = "Password must be at least 8 characters and include an uppercase letter, a number, and a special character.";
        }

        public override bool IsValid(object? value)
        {
            if (value is not string password) return false;
            return Rule.IsMatch(password);
        }
    }
}
