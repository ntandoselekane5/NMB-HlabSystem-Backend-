using System.ComponentModel.DataAnnotations;
using NMB_HlabSystem_Backend_.Models;
using NMB_HlabSystem_Backend_.Validation;

namespace NMB_HlabSystem_Backend_.DTOs
{
    public class CreateUserRequest : IValidatableObject
    {
        // ---------- Common fields ----------
        [Required, MaxLength(256)]
        public string Username { get; set; } = string.Empty;

        [Required, EmailAddress, MaxLength(256)]
        public string Email { get; set; } = string.Empty;

        [Required, PasswordComplexity]
        public string Password { get; set; } = string.Empty;

        [Required]
        public string ConfirmPassword { get; set; } = string.Empty;

        [Required, MaxLength(100)]
        public string FirstName { get; set; } = string.Empty;

        [Required, MaxLength(100)]
        public string Surname { get; set; } = string.Empty;

        [Required, MaxLength(13), MinLength(13)]
        [RegularExpression(@"^\d{13}$", ErrorMessage = "SA ID Number must be exactly 13 digits.")]
        [SouthAfricanId]
        public string SAIdNumber { get; set; } = string.Empty;

        [Required]
        public DateTime DateOfBirth { get; set; }

        [Required, Phone, MaxLength(30)]
        public string Phone { get; set; } = string.Empty;

        [Required, MaxLength(250)]
        public string Address { get; set; } = string.Empty;

        [Required]
        public UserRole Role { get; set; }

        // ---------- Admin ----------
        [MaxLength(30)]
        public string? EmployeeNumber { get; set; }
        public AdminAccessLevel? AccessLevel { get; set; }

        // ---------- Doctor ----------
        [MaxLength(30)]
        public string? HPCSANumber { get; set; }
        [MaxLength(150)]
        public string? Specialization { get; set; }
        [MaxLength(150)]
        public string? Qualification { get; set; }
        [MaxLength(150)]
        public string? Department { get; set; }

        // ---------- Patient ----------
        [MaxLength(150)]
        public string? MedicalAidProvider { get; set; }
        [MaxLength(50)]
        public string? MedicalAidNumber { get; set; }
        [MaxLength(150)]
        public string? EmergencyContactName { get; set; }
        [MaxLength(30)]
        public string? EmergencyContactPhone { get; set; }

        // ---------- Lab Technician ----------
        [MaxLength(150)]
        public string? LabDepartment { get; set; }
        public Shift? Shift { get; set; }

        // ---------- Lab Manager ----------
        [MaxLength(150)]
        public string? ManagedDepartment { get; set; }
        [Range(0, 60)]
        public int? YearsOfExperience { get; set; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            var dobError = SouthAfricanIdAttribute.DateOfBirthError(SAIdNumber, DateOfBirth);
            if (dobError != null)
                yield return new ValidationResult(dobError, new[] { nameof(DateOfBirth) });

            if (!Enum.IsDefined(Role))
                yield return new ValidationResult("Please select a valid role.", new[] { nameof(Role) });
            if (AccessLevel.HasValue && !Enum.IsDefined(AccessLevel.Value))
                yield return new ValidationResult("Please select a valid access level.", new[] { nameof(AccessLevel) });
            if (Shift.HasValue && !Enum.IsDefined(Shift.Value))
                yield return new ValidationResult("Please select a valid shift.", new[] { nameof(Shift) });

            if (Password != ConfirmPassword)
            {
                yield return new ValidationResult(
                    "Password and Confirm Password do not match.",
                    new[] { nameof(ConfirmPassword) });
            }

            switch (Role)
            {
                case UserRole.Admin:
                    if (string.IsNullOrWhiteSpace(EmployeeNumber))
                        yield return new ValidationResult("Employee Number is required for Admin users.", new[] { nameof(EmployeeNumber) });
                    if (AccessLevel == null)
                        yield return new ValidationResult("Access Level is required for Admin users.", new[] { nameof(AccessLevel) });
                    break;

                case UserRole.Doctor:
                    if (string.IsNullOrWhiteSpace(HPCSANumber))
                        yield return new ValidationResult("HPCSA Number is required for Doctor users.", new[] { nameof(HPCSANumber) });
                    if (string.IsNullOrWhiteSpace(Specialization))
                        yield return new ValidationResult("Specialization is required for Doctor users.", new[] { nameof(Specialization) });
                    if (string.IsNullOrWhiteSpace(Qualification))
                        yield return new ValidationResult("Qualification is required for Doctor users.", new[] { nameof(Qualification) });
                    if (string.IsNullOrWhiteSpace(Department))
                        yield return new ValidationResult("Department is required for Doctor users.", new[] { nameof(Department) });
                    break;

                case UserRole.Patient:
                    if (string.IsNullOrWhiteSpace(EmergencyContactName))
                        yield return new ValidationResult("Emergency Contact Name is required for Patient users.", new[] { nameof(EmergencyContactName) });
                    if (string.IsNullOrWhiteSpace(EmergencyContactPhone))
                        yield return new ValidationResult("Emergency Contact Phone is required for Patient users.", new[] { nameof(EmergencyContactPhone) });
                    // Medical aid fields are intentionally optional.
                    break;

                case UserRole.LabTechnician:
                    if (string.IsNullOrWhiteSpace(EmployeeNumber))
                        yield return new ValidationResult("Employee Number is required for Lab Technician users.", new[] { nameof(EmployeeNumber) });
                    if (string.IsNullOrWhiteSpace(LabDepartment))
                        yield return new ValidationResult("Lab Department is required for Lab Technician users.", new[] { nameof(LabDepartment) });
                    if (Shift == null)
                        yield return new ValidationResult("Shift is required for Lab Technician users.", new[] { nameof(Shift) });
                    break;

                case UserRole.LabManager:
                    if (string.IsNullOrWhiteSpace(EmployeeNumber))
                        yield return new ValidationResult("Employee Number is required for Lab Manager users.", new[] { nameof(EmployeeNumber) });
                    if (string.IsNullOrWhiteSpace(ManagedDepartment))
                        yield return new ValidationResult("Managed Department is required for Lab Manager users.", new[] { nameof(ManagedDepartment) });
                    if (YearsOfExperience == null)
                        yield return new ValidationResult("Years of Experience is required for Lab Manager users.", new[] { nameof(YearsOfExperience) });
                    else if (YearsOfExperience < 0)
                        yield return new ValidationResult("Years of Experience cannot be negative.", new[] { nameof(YearsOfExperience) });
                    break;
            }
        }
    }
}
