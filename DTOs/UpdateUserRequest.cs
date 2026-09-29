using System.ComponentModel.DataAnnotations;
using NMB_HlabSystem_Backend_.Models;
using NMB_HlabSystem_Backend_.Validation;

namespace NMB_HlabSystem_Backend_.DTOs
{
    public class UpdateUserRequest : IValidatableObject
    {
        [Required, MaxLength(256)] public string Username { get; set; } = string.Empty;
        [Required, EmailAddress, MaxLength(256)] public string Email { get; set; } = string.Empty;
        [Required, MaxLength(100)] public string FirstName { get; set; } = string.Empty;
        [Required, MaxLength(100)] public string Surname { get; set; } = string.Empty;
        [Required, RegularExpression(@"^\d{13}$"), SouthAfricanId] public string SAIdNumber { get; set; } = string.Empty;
        [Required] public DateTime DateOfBirth { get; set; }
        [Required, Phone, MaxLength(30)] public string Phone { get; set; } = string.Empty;
        [Required, MaxLength(250)] public string Address { get; set; } = string.Empty;

        [MaxLength(30)] public string? AdminEmployeeNumber { get; set; }
        public AdminAccessLevel? AccessLevel { get; set; }
        [MaxLength(30)] public string? HPCSANumber { get; set; }
        [MaxLength(150)] public string? Specialization { get; set; }
        [MaxLength(150)] public string? Qualification { get; set; }
        [MaxLength(150)] public string? Department { get; set; }
        [MaxLength(150)] public string? MedicalAidProvider { get; set; }
        [MaxLength(50)] public string? MedicalAidNumber { get; set; }
        [MaxLength(150)] public string? EmergencyContactName { get; set; }
        [MaxLength(30)] public string? EmergencyContactPhone { get; set; }
        [MaxLength(30)] public string? TechnicianEmployeeNumber { get; set; }
        [MaxLength(150)] public string? LabDepartment { get; set; }
        public Shift? Shift { get; set; }
        [MaxLength(30)] public string? ManagerEmployeeNumber { get; set; }
        [MaxLength(150)] public string? ManagedDepartment { get; set; }
        [Range(0, 60)] public int? YearsOfExperience { get; set; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (AccessLevel.HasValue && !Enum.IsDefined(AccessLevel.Value))
                yield return new ValidationResult("Please select a valid access level.", new[] { nameof(AccessLevel) });
            if (Shift.HasValue && !Enum.IsDefined(Shift.Value))
                yield return new ValidationResult("Please select a valid shift.", new[] { nameof(Shift) });
        }
    }
}
