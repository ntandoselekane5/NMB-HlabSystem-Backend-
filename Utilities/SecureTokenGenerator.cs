using System.Security.Cryptography;

namespace NMB_HlabSystem_Backend_.Utilities
{
    public static class SecureTokenGenerator
    {
        // Generates a temp password that satisfies the complexity rule
        // (8+ chars, uppercase, number, special char) so staff can log in
        // immediately, then are forced to change it (see User.MustChangePassword).
        public static string GenerateTemporaryPassword()
        {
            const string upper = "ABCDEFGHJKLMNPQRSTUVWXYZ"; // no O/I to avoid confusion
            const string lower = "abcdefghijkmnpqrstuvwxyz";
            const string digits = "23456789";
            const string special = "!@#$%^&*";

            var chars = new[]
            {
                upper[RandomNumberGenerator.GetInt32(upper.Length)],
                digits[RandomNumberGenerator.GetInt32(digits.Length)],
                special[RandomNumberGenerator.GetInt32(special.Length)],
            }.ToList();

            const string all = upper + lower + digits + special;
            for (int i = 0; i < 8; i++)
                chars.Add(all[RandomNumberGenerator.GetInt32(all.Length)]);

            // Shuffle so the guaranteed chars aren't always in the same position
            return new string(chars.OrderBy(_ => RandomNumberGenerator.GetInt32(int.MaxValue)).ToArray());
        }

        // Raw token to email to the user for password reset - only the
        // hash of this ever touches the database
        public static string GenerateResetToken()
        {
            return Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
                .Replace("+", "-").Replace("/", "_").Replace("=", "");
        }

        public static string Hash(string value)
        {
            var bytes = System.Text.Encoding.UTF8.GetBytes(value);
            var hash = SHA256.HashData(bytes);
            return Convert.ToBase64String(hash);
        }
    }
}
