using NMB_HlabSystem_Backend_.Models;

namespace NMB_HlabSystem_Backend_.Data
{
    /// <summary>
    /// The demo cast: staff of a Gqeberha haematology laboratory, its referring doctors and their patients.
    /// Every SA ID number is generated from the date of birth and gender with a valid Luhn check digit.
    /// </summary>
    public static class DemoPeople
    {
        public const string Doctor1 = "doctor.demo@nmblab.local";
        public const string Doctor2 = "doctor2.demo@nmblab.local";
        public const string Doctor3 = "doctor3.demo@nmblab.local";
        public const string Doctor4 = "doctor4.demo@nmblab.local";
        public const string Doctor5 = "doctor5.demo@nmblab.local";

        public const string Tech1 = "tech.demo@nmblab.local";
        public const string Tech2 = "tech2.demo@nmblab.local";
        public const string Tech3 = "tech3.demo@nmblab.local";
        public const string Tech4 = "tech4.demo@nmblab.local";
        public const string Tech5 = "tech5.demo@nmblab.local";

        public const string Manager = "manager.demo@nmblab.local";

        /// <summary>Accounts that are deactivated once their historic work has been seeded.</summary>
        public static readonly string[] Retired = { Doctor5, Tech5 };

        public static string Patient(int n) => n == 1 ? "patient.demo@nmblab.local" : $"patient{n}.demo@nmblab.local";

        public const int PatientCount = 12;

        /// <summary>Registered by a doctor through the portal and has not signed in yet.</summary>
        public const int NewlyRegisteredPatient = 12;

        public static IEnumerable<User> Staff()
        {
            yield return Doctor(Doctor1, "Sipho", "Mthembu", new DateTime(1976, 4, 18), true, "0824419032",
                "Suite 4, Netcare Greenacres Hospital, Cape Road, Gqeberha", 1400,
                "MP0621847", "Clinical Haematologist", "MBChB (UKZN), FCP(SA), Cert Clinical Haematology", "Haematology", "Gqeberha", "6045");
            yield return Doctor(Doctor2, "Ayesha", "Naidoo", new DateTime(1985, 6, 12), false, "0413651200",
                "Walmer Park Medical Centre, Main Road, Walmer, Gqeberha", 1100,
                "MP0734512", "General Practitioner", "MBChB (UCT)", "General Practice", "Gqeberha", "6070");
            yield return Doctor(Doctor3, "Pieter", "Venter", new DateTime(1971, 9, 3), true, "0413927700",
                "Life St George's Hospital, 40 Park Drive, Central, Gqeberha", 900,
                "MP0512290", "Specialist Physician", "MBChB (Stell), FCP(SA), MMed (Int Med)", "Internal Medicine", "Gqeberha", "6001");
            yield return Doctor(Doctor4, "Zanele", "Mahlangu", new DateTime(1983, 2, 27), false, "0414064000",
                "Dora Nginza Regional Hospital, Spondo Street, Zwide, Gqeberha", 700,
                "MP0689934", "Paediatrician", "MBChB (Wits), FC Paed(SA), DCH(SA)", "Paediatrics", "Gqeberha", "6201");
            yield return Doctor(Doctor5, "Rashid", "Patel", new DateTime(1958, 11, 9), true, "0413632211",
                "Provincial Hospital Oncology Unit, Buckingham Road, Mount Croix, Gqeberha", 2100,
                "MP0398741", "Medical Oncologist", "MBChB (UKZN), FCP(SA), Cert Medical Oncology", "Oncology", "Gqeberha", "6001");

            yield return Technician(Tech1, "Lebo", "Khumalo", new DateTime(1985, 3, 14), false, "0738821456", 1600, "LT-2019-084", Shift.Morning);
            yield return Technician(Tech2, "Aisha", "Petersen", new DateTime(1988, 8, 8), false, "0820000099", 1200, "LT-2021-033", Shift.Afternoon);
            yield return Technician(Tech3, "Sizwe", "Mokoena", new DateTime(1990, 3, 3), true, "0791234580", 1000, "LT-2022-117", Shift.Night);
            yield return Technician(Tech4, "Charmaine", "Jacobs", new DateTime(1993, 10, 21), false, "0725518834", 420, "LT-2024-006", Shift.Morning);
            yield return Technician(Tech5, "Themba", "Ngcobo", new DateTime(1987, 12, 5), true, "0836640217", 1800, "LT-2018-051", Shift.Afternoon);

            yield return Person(Manager, "Naledi", "Dlamini", new DateTime(1978, 7, 22), false, "0413928801",
                "NMB Haematology Diagnostic Laboratory, Livingstone Hospital, Standford Road, Korsten, Gqeberha", 2400,
                UserRole.LabManager, u => u.LabManagerProfile = new LabManagerProfile
                {
                    EmployeeNumber = "LM-2015-012",
                    ManagedDepartment = "Haematology",
                    YearsOfExperience = 19
                });
        }

        public static IEnumerable<User> Patients()
        {
            yield return PatientUser(1, "Thandi", "Ndlovu", new DateTime(1990, 1, 14), false, "0821234567",
                "18 Cuyler Crescent, Central, Gqeberha, 6001", "Busisiwe Ndlovu", "0835562190", "Discovery Health", "DH-448120937");
            yield return PatientUser(2, "Johan", "van Wyk", new DateTime(1955, 3, 15), true, "0822001001",
                "12 Bird Street, Central, Gqeberha, 6001", "Annelie van Wyk", "0822001002", "Discovery Health", "DH-884421650");
            yield return PatientUser(3, "Nomsa", "Khumalo", new DateTime(1992, 7, 20), false, "0733002002",
                "45 Cape Road, Mill Park, Gqeberha, 6045", "Thabo Khumalo", "0733002003", "Bonitas", "BN-55219004");
            yield return PatientUser(4, "Peter", "Botha", new DateTime(1961, 5, 12), true, "0844003003",
                "8 Albany Road, North End, Gqeberha, 6056", "Susan Botha", "0844003004", null, null);
            yield return PatientUser(5, "Fatima", "Ismail", new DateTime(1995, 9, 1), false, "0815004004",
                "22 Walmer Boulevard, Walmer, Gqeberha, 6070", "Yusuf Ismail", "0815004005", "Momentum Health", "MM-99120388");
            yield return PatientUser(6, "Lwazi", "Tshabalala", new DateTime(2016, 4, 9), true, "0786105522",
                "91 Njoli Street, KwaZakhele, Gqeberha, 6205", "Nokuthula Tshabalala (mother)", "0786105522", "GEMS", "GEMS-3301749");
            yield return PatientUser(7, "Grace", "Adams", new DateTime(1952, 11, 23), false, "0413604418",
                "5 Heugh Road, Walmer, Gqeberha, 6070", "Desmond Adams", "0829904417", "Medshield", "MS-7712046");
            yield return PatientUser(8, "Sibusiso", "Zulu", new DateTime(1969, 2, 14), true, "0798813360",
                "27 Stanford Road, Korsten, Gqeberha, 6020", "Zanele Zulu", "0798813361", "Fedhealth", "FH-2230991");
            yield return PatientUser(9, "Anele", "Mabuza", new DateTime(1999, 6, 30), false, "0661237784",
                "Flat 12, Humewood Heights, Beach Road, Humewood, Gqeberha, 6013", "Sipho Mabuza", "0661237785", null, null);
            yield return PatientUser(10, "Hendrik", "Pretorius", new DateTime(1947, 8, 5), true, "0413683390",
                "3 Kragga Kamma Road, Framesby, Gqeberha, 6025", "Marietjie Pretorius", "0823347710", "Discovery Health", "DH-102938475");
            yield return PatientUser(11, "Priya", "Govender", new DateTime(1987, 12, 2), false, "0837715509",
                "64 Buffelsfontein Road, Walmer Downs, Gqeberha, 6065", "Kevin Govender", "0837715510", "Bonitas", "BN-60177321");
        }

        /// <summary>The walk-in patient a doctor registers through the portal during the seed.</summary>
        public static (string Name, string Surname, DateTime Dob, bool Male, string Phone) NewPatient =>
            ("Kagiso", "Molefe", new DateTime(2003, 1, 19), true, "0714428861");

        public static string SaId(DateTime dob, bool male, int sequence)
        {
            var gender = (male ? 5000 : 0) + (sequence % 5000);
            var body = $"{dob:yyMMdd}{gender:D4}08";
            return body + LuhnDigit(body);
        }

        private static int LuhnDigit(string twelve)
        {
            var odd = 0;
            for (var i = 0; i < 12; i += 2) odd += twelve[i] - '0';
            var even = long.Parse(string.Concat(Enumerable.Range(0, 6).Select(i => twelve[i * 2 + 1]))) * 2;
            var total = odd + even.ToString().Sum(c => c - '0');
            return (10 - total % 10) % 10;
        }

        private static User Doctor(string email, string first, string surname, DateTime dob, bool male, string phone,
            string address, int accountAgeDays, string hpcsa, string specialisation, string qualification,
            string department, string city, string postal) =>
            Person(email, first, surname, dob, male, phone, address, accountAgeDays, UserRole.Doctor,
                u => u.DoctorProfile = new DoctorProfile
                {
                    HPCSANumber = hpcsa,
                    Specialization = specialisation,
                    Qualification = qualification,
                    Department = department,
                    City = city,
                    PostalCode = postal
                });

        private static User Technician(string email, string first, string surname, DateTime dob, bool male, string phone,
            int accountAgeDays, string employeeNumber, Shift shift) =>
            Person(email, first, surname, dob, male, phone,
                "NMB Haematology Diagnostic Laboratory, Livingstone Hospital, Standford Road, Korsten, Gqeberha",
                accountAgeDays, UserRole.LabTechnician,
                u => u.LabTechnicianProfile = new LabTechnicianProfile
                {
                    EmployeeNumber = employeeNumber,
                    LabDepartment = "Haematology",
                    Shift = shift
                });

        private static User PatientUser(int n, string first, string surname, DateTime dob, bool male, string phone,
            string address, string emergencyName, string emergencyPhone, string? aid, string? aidNumber) =>
            Person(Patient(n), first, surname, dob, male, phone, address, 200 - n * 7, UserRole.Patient,
                u => u.PatientProfile = new PatientProfile
                {
                    EmergencyContactName = emergencyName,
                    EmergencyContactPhone = emergencyPhone,
                    MedicalAidProvider = aid,
                    MedicalAidNumber = aidNumber
                });

        private static int StableSequence(string email) =>
            email.Select((c, i) => c * (i + 7)).Sum() % 5000;

        private static User Person(string email, string first, string surname, DateTime dob, bool male, string phone,
            string address, int accountAgeDays, UserRole role, Action<User> profile)
        {
            var created = DateTime.UtcNow.Date.AddDays(-accountAgeDays).AddHours(7 + accountAgeDays % 9);
            var user = new User
            {
                Username = email,
                Email = email,
                FirstName = first,
                Surname = surname,
                DateOfBirth = dob,
                SAIdNumber = SaId(dob, male, StableSequence(email)),
                Phone = phone,
                Address = address,
                Role = role,
                IsActive = true,
                MustChangePassword = false,
                CreatedAt = created,
                LastPasswordChangeAt = created.AddDays(1)
            };
            profile(user);
            return user;
        }
    }
}
