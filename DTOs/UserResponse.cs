namespace NMB_HlabSystem_Backend_.DTOs
{
    public class UserResponse
    {
        public int Id { get; set; }
        public string Username { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string FirstName { get; set; } = string.Empty;
        public string Surname { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;
        public bool IsActive { get; set; }
        public bool MustChangePassword { get; set; }
        public DateTime CreatedAt { get; set; }
        public bool CredentialsEmailed { get; set; }
        // Only returned when the welcome e-mail could not be sent, so the admin can hand it over.
        public string? TemporaryPassword { get; set; }
    }
}