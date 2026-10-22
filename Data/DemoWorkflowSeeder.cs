using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NMB_HlabSystem_Backend_.Doctor;
using NMB_HlabSystem_Backend_.DTOs;
using NMB_HlabSystem_Backend_.Models;
using NMB_HlabSystem_Backend_.Models.LabWorkflow;
using NMB_HlabSystem_Backend_.Services;
using NMB_HlabSystem_Backend_.Utilities;

namespace NMB_HlabSystem_Backend_.Data
{
    /// <summary>
    /// Builds a coherent haematology data set. Every request is pushed through the real
    /// doctor / lab-technician services (submit → receive → select → capture → verify/reject →
    /// release/cancel) so users, statuses, results, stock, deliveries and consents all agree,
    /// then the timestamps are spread over realistic dates.
    /// </summary>
    public static class DemoWorkflowSeeder
    {
        private sealed class Ctx
        {
            public required ApplicationDbContext Db { get; init; }
            public required ILogger Logger { get; init; }
            public Dictionary<string, TestType> Tests { get; } = new();
            public Dictionary<string, User> Users { get; } = new();
            public int BarcodeSeq { get; set; } = 240;
            public List<(int RequestId, DateTime T0)> Timeline { get; } = new();
        }

        public static async Task SeedAsync(ApplicationDbContext db, PasswordHasher<User> hasher, string password, ILogger logger)
        {
            if (await db.TestTypes.AnyAsync() || await db.LabTestRequests.AnyAsync())
            {
                logger.LogInformation("Demo catalogue/workflow already present - skipping linked seed (use --reseed-demo to rebuild).");
                return;
            }

            var ctx = new Ctx { Db = db, Logger = logger };
            foreach (var person in DemoPeople.Staff().Concat(DemoPeople.Patients()))
            {
                ctx.Users[person.Email] = await db.Users.FirstOrDefaultAsync(x => x.Email == person.Email)
                    ?? throw new InvalidOperationException($"Demo user {person.Email} is missing.");
            }

            await SeedClinicalAsync(ctx);
            await SeedCatalogueAsync(ctx);
            RegisterWalkInPatient(ctx, password);
            await SeedWorkflowAsync(ctx);
            db.AllowInactiveRequestChanges = true;
            try
            {
                await RetimeAllAsync(ctx);
                await SeedDeliveriesAsync(ctx);
            }
            finally
            {
                db.AllowInactiveRequestChanges = false;
            }
            await SeedOrdersAndStockAsync(ctx);
            await SeedConsentsAsync(ctx);
            await SeedAccountHistoryAsync(ctx);
            await RetireAccountsAsync(ctx);

            logger.LogInformation(
                "Demo data ready: {Users} users, {Tests} test types, {Requests} requests, {Results} lab results, " +
                "{Deliveries} deliveries, {Orders} orders, {Consents} consents.",
                await db.Users.CountAsync(),
                await db.TestTypes.CountAsync(),
                await db.LabTestRequests.CountAsync(),
                await db.LabTestResults.CountAsync(),
                await db.LabResultDeliveries.CountAsync(),
                await db.Orders.CountAsync(),
                await db.ResultConsents.CountAsync());
        }

        private static User U(Ctx c, string email) => c.Users[email];

        // ── Clinical catalogue + patient history ─────────────────────────

        private static async Task SeedClinicalAsync(Ctx c)
        {
            var db = c.Db;

            var condCats = new Dictionary<string, ConditionCategory>
            {
                ["HEM"] = new() { Name = "Haematological", Code = "HEM" },
                ["CVD"] = new() { Name = "Cardiovascular", Code = "CVD" },
                ["MET"] = new() { Name = "Metabolic", Code = "MET" },
                ["END"] = new() { Name = "Endocrine", Code = "END" },
                ["INF"] = new() { Name = "Infectious disease", Code = "INF" },
                ["REN"] = new() { Name = "Renal", Code = "REN" },
                ["GYN"] = new() { Name = "Gynaecological", Code = "GYN" },
                ["RES"] = new() { Name = "Respiratory (legacy)", Code = "RES", IsArchived = true },
            };
            var allCats = new Dictionary<string, AllergyCategory>
            {
                ["DRG"] = new() { Name = "Drug", Code = "DRG" },
                ["FOOD"] = new() { Name = "Food", Code = "FOOD" },
                ["ENV"] = new() { Name = "Environmental", Code = "ENV" },
                ["INS"] = new() { Name = "Insect venom", Code = "INS" },
            };
            var medCats = new Dictionary<string, MedicationCategory>
            {
                ["HAEM"] = new() { Name = "Haematinic", Code = "HAEM" },
                ["ACOG"] = new() { Name = "Anticoagulant", Code = "ACOG" },
                ["AHTN"] = new() { Name = "Antihypertensive", Code = "AHTN" },
                ["ADIA"] = new() { Name = "Antidiabetic", Code = "ADIA" },
                ["THYR"] = new() { Name = "Thyroid hormone", Code = "THYR" },
                ["ARV"] = new() { Name = "Antiretroviral", Code = "ARV" },
                ["CORT"] = new() { Name = "Corticosteroid", Code = "CORT" },
                ["CYTO"] = new() { Name = "Cytoreductive", Code = "CYTO" },
                ["HMST"] = new() { Name = "Haemostatic", Code = "HMST" },
            };
            db.ConditionCategories.AddRange(condCats.Values);
            db.AllergyCategories.AddRange(allCats.Values);
            db.MedicationCategories.AddRange(medCats.Values);
            await db.SaveChangesAsync();

            MedicalCondition Cond(string name, string cat, string icd, string severity, string description, bool archived = false) =>
                new() { Name = name, CategoryId = condCats[cat].Id, ICDCode = icd, Severity = severity, Description = description, IsArchived = archived };

            var conditions = new Dictionary<string, MedicalCondition>
            {
                ["IDA"] = Cond("Iron deficiency anaemia", "HEM", "D50.9", "Moderate", "Microcytic anaemia due to depleted iron stores"),
                ["B12"] = Cond("Vitamin B12 deficiency anaemia", "HEM", "D51.9", "Moderate", "Macrocytic anaemia from cobalamin deficiency"),
                ["CLL"] = Cond("Chronic lymphocytic leukaemia", "HEM", "C91.1", "Severe", "Clonal B-cell lymphoproliferative disorder"),
                ["MDS"] = Cond("Myelodysplastic syndrome", "HEM", "D46.9", "Severe", "Clonal marrow disorder with ineffective haematopoiesis"),
                ["PV"] = Cond("Polycythaemia vera", "HEM", "D45", "Chronic", "JAK2-positive myeloproliferative neoplasm"),
                ["ITP"] = Cond("Immune thrombocytopenia", "HEM", "D69.3", "Moderate", "Autoimmune platelet destruction"),
                ["HAEMA"] = Cond("Haemophilia A", "HEM", "D66", "Severe", "Congenital factor VIII deficiency"),
                ["APS"] = Cond("Antiphospholipid syndrome", "HEM", "D68.61", "Chronic", "Acquired thrombophilia with lupus anticoagulant"),
                ["DVT"] = Cond("Deep vein thrombosis", "HEM", "I82.4", "Moderate", "Left femoral DVT on anticoagulation"),
                ["AF"] = Cond("Atrial fibrillation", "CVD", "I48", "Chronic", "Non-valvular AF on warfarin"),
                ["HTN"] = Cond("Hypertension", "CVD", "I10", "Chronic", "Essential hypertension"),
                ["T2DM"] = Cond("Type 2 diabetes mellitus", "MET", "E11", "Chronic", "Metformin controlled"),
                ["HYPO"] = Cond("Hypothyroidism", "END", "E03.9", "Chronic", "Primary hypothyroidism on replacement"),
                ["HIV"] = Cond("HIV infection", "INF", "B20", "Chronic", "On antiretroviral therapy, virally suppressed"),
                ["CKD"] = Cond("Chronic kidney disease, stage 3", "REN", "N18.3", "Chronic", "eGFR 30–59 mL/min"),
                ["HMB"] = Cond("Heavy menstrual bleeding", "GYN", "N92.0", "Moderate", "Menorrhagia with iron loss"),
                ["ANU"] = Cond("Anaemia, unspecified (legacy code)", "HEM", "D64.9", "Mild", "Replaced by specific anaemia codes", archived: true),
                ["SICKLE"] = Cond("Sickle cell disease", "HEM", "D57.1", "Severe", "Homozygous sickle cell anaemia"),
                ["TRAIT"] = Cond("Sickle cell trait", "HEM", "D57.3", "Mild", "Heterozygous HbS"),
                ["THAL"] = Cond("Beta thalassaemia trait", "HEM", "D56.1", "Mild", "Microcytosis with a raised HbA2"),
                ["G6PD"] = Cond("G6PD deficiency", "HEM", "D55.0", "Moderate", "X-linked enzyme deficiency with haemolytic risk"),
                ["VWD"] = Cond("von Willebrand disease", "HEM", "D68.0", "Moderate", "Inherited mucocutaneous bleeding disorder"),
                ["HEMB"] = Cond("Haemophilia B", "HEM", "D67", "Severe", "Congenital factor IX deficiency"),
                ["TTP"] = Cond("Thrombotic thrombocytopenic purpura", "HEM", "M31.1", "Severe", "Microangiopathic haemolysis with thrombocytopenia"),
                ["ET"] = Cond("Essential thrombocythaemia", "HEM", "D47.3", "Chronic", "Myeloproliferative neoplasm with thrombocytosis"),
                ["MF"] = Cond("Primary myelofibrosis", "HEM", "D47.4", "Severe", "Marrow fibrosis with extramedullary haematopoiesis"),
                ["AML"] = Cond("Acute myeloid leukaemia", "HEM", "C92.0", "Severe", "Acute leukaemia with myeloid blasts"),
                ["ALL"] = Cond("Acute lymphoblastic leukaemia", "HEM", "C91.0", "Severe", "Acute leukaemia of lymphoid lineage"),
                ["MM"] = Cond("Multiple myeloma", "HEM", "C90.0", "Severe", "Clonal plasma-cell neoplasm"),
                ["HL"] = Cond("Hodgkin lymphoma", "HEM", "C81.9", "Moderate", "Lymphoma under oncology follow-up"),
                ["IHD"] = Cond("Ischaemic heart disease", "CVD", "I25.9", "Chronic", "Stable coronary artery disease"),
                ["CCF"] = Cond("Heart failure", "CVD", "I50.9", "Chronic", "Reduced exercise tolerance on treatment"),
                ["OBES"] = Cond("Obesity", "MET", "E66.9", "Chronic", "Body-mass index above 30"),
                ["DYSL"] = Cond("Dyslipidaemia", "MET", "E78.5", "Chronic", "Raised cholesterol on a statin"),
                ["GOUT"] = Cond("Gout", "MET", "M10.9", "Chronic", "Recurrent crystal arthritis"),
                ["HYPER"] = Cond("Hyperthyroidism", "END", "E05.9", "Moderate", "Over-replacement under review"),
                ["TB"] = Cond("Pulmonary tuberculosis", "INF", "A15.0", "Moderate", "On a standard six-month regimen"),
                ["CKD4"] = Cond("Chronic kidney disease, stage 4", "REN", "N18.4", "Severe", "eGFR 15–29 mL/min"),
                ["PREG"] = Cond("Pregnancy, third trimester", "GYN", "Z34.8", "Mild", "Antenatal booking, iron stores being watched"),
                ["COPD"] = Cond("Chronic obstructive pulmonary disease", "RES", "J44.9", "Chronic", "Ex-smoker on an inhaler"),
                ["ASTH"] = Cond("Asthma", "RES", "J45.9", "Moderate", "Well controlled on an inhaled corticosteroid"),
                ["SPHER"] = Cond("Hereditary spherocytosis", "HEM", "D58.0", "Moderate", "Red-cell membrane disorder with haemolysis"),
                ["PNH"] = Cond("Paroxysmal nocturnal haemoglobinuria", "HEM", "D59.5", "Severe", "Complement-mediated haemolysis"),
            };
            var allergies = new Dictionary<string, Allergy>
            {
                ["PEN"] = new() { Name = "Penicillin", CategoryId = allCats["DRG"].Id, Severity = "High", CommonReaction = "Anaphylaxis / urticaria" },
                ["SULF"] = new() { Name = "Sulphonamides", CategoryId = allCats["DRG"].Id, Severity = "Moderate", CommonReaction = "Maculopapular rash" },
                ["NSAID"] = new() { Name = "Aspirin / NSAIDs", CategoryId = allCats["DRG"].Id, Severity = "Moderate", CommonReaction = "Bronchospasm" },
                ["HEP"] = new() { Name = "Heparin", CategoryId = allCats["DRG"].Id, Severity = "High", CommonReaction = "Heparin-induced thrombocytopenia" },
                ["COD"] = new() { Name = "Codeine", CategoryId = allCats["DRG"].Id, Severity = "Low", CommonReaction = "Nausea and pruritus" },
                ["IOD"] = new() { Name = "Iodinated contrast", CategoryId = allCats["DRG"].Id, Severity = "High", CommonReaction = "Anaphylactoid reaction" },
                ["NUT"] = new() { Name = "Peanuts", CategoryId = allCats["FOOD"].Id, Severity = "High", CommonReaction = "Anaphylaxis" },
                ["SHELL"] = new() { Name = "Shellfish", CategoryId = allCats["FOOD"].Id, Severity = "Moderate", CommonReaction = "Urticaria" },
                ["EGG"] = new() { Name = "Egg", CategoryId = allCats["FOOD"].Id, Severity = "Low", CommonReaction = "Eczema flare" },
                ["LATEX"] = new() { Name = "Latex", CategoryId = allCats["ENV"].Id, Severity = "Moderate", CommonReaction = "Contact dermatitis" },
                ["DUST"] = new() { Name = "House dust mite", CategoryId = allCats["ENV"].Id, Severity = "Low", CommonReaction = "Rhinitis" },
                ["BEE"] = new() { Name = "Bee sting", CategoryId = allCats["INS"].Id, Severity = "High", CommonReaction = "Anaphylaxis" },
            };
            Medication Med(string name, string generic, string cat, string form, string strength, bool archived = false) =>
                new() { Name = name, GenericName = generic, CategoryId = medCats[cat].Id, DosageForm = form, Strength = strength, IsArchived = archived };
            var medications = new Dictionary<string, Medication>
            {
                ["FE"] = Med("Ferrous sulphate", "Ferrous sulphate", "HAEM", "Tablet", "200 mg"),
                ["FOL"] = Med("Folic acid", "Folic acid", "HAEM", "Tablet", "5 mg"),
                ["B12"] = Med("Vitamin B12 injection", "Cyanocobalamin", "HAEM", "Injection", "1000 mcg/mL"),
                ["FCM"] = Med("Ferinject", "Ferric carboxymaltose", "HAEM", "Infusion", "500 mg/10 mL"),
                ["WARF"] = Med("Warfarin", "Warfarin sodium", "ACOG", "Tablet", "5 mg"),
                ["RIVA"] = Med("Xarelto", "Rivaroxaban", "ACOG", "Tablet", "20 mg"),
                ["ENOX"] = Med("Clexane", "Enoxaparin", "ACOG", "Injection", "40 mg"),
                ["AML"] = Med("Amlodipine", "Amlodipine", "AHTN", "Tablet", "5 mg"),
                ["ENAL"] = Med("Enalapril", "Enalapril", "AHTN", "Tablet", "10 mg"),
                ["MET"] = Med("Metformin", "Metformin", "ADIA", "Tablet", "850 mg"),
                ["LEVO"] = Med("Eltroxin", "Levothyroxine", "THYR", "Tablet", "100 mcg"),
                ["TLD"] = Med("TLD", "Tenofovir / lamivudine / dolutegravir", "ARV", "Tablet", "300/300/50 mg"),
                ["PRED"] = Med("Prednisone", "Prednisone", "CORT", "Tablet", "5 mg"),
                ["HU"] = Med("Hydrea", "Hydroxyurea", "CYTO", "Capsule", "500 mg"),
                ["F8"] = Med("Factor VIII concentrate", "Octocog alfa", "HMST", "Injection", "1000 IU"),
                ["TXA"] = Med("Cyklokapron", "Tranexamic acid", "HMST", "Tablet", "500 mg"),
                ["ASP"] = Med("Aspirin (legacy entry)", "Acetylsalicylic acid", "ACOG", "Tablet", "300 mg", archived: true),
                ["ATV"] = Med("Atorvastatin", "Atorvastatin", "AHTN", "Tablet", "20 mg"),
                ["HCTZ"] = Med("Ridaq", "Hydrochlorothiazide", "AHTN", "Tablet", "12.5 mg"),
                ["BIS"] = Med("Bisoprolol", "Bisoprolol", "AHTN", "Tablet", "5 mg"),
                ["GLIC"] = Med("Diamicron", "Gliclazide", "ADIA", "Tablet", "60 mg"),
                ["INS"] = Med("Actrapid", "Soluble insulin", "ADIA", "Injection", "100 IU/mL"),
                ["F9"] = Med("Factor IX concentrate", "Nonacog alfa", "HMST", "Injection", "1000 IU"),
                ["DDAVP"] = Med("DDAVP", "Desmopressin", "HMST", "Nasal spray", "10 mcg"),
                ["EPO"] = Med("Eprex", "Epoetin alfa", "HAEM", "Injection", "4000 IU"),
                ["DEFER"] = Med("Exjade", "Deferasirox", "HAEM", "Tablet", "360 mg"),
                ["ALLO"] = Med("Allopurinol", "Allopurinol", "CYTO", "Tablet", "100 mg"),
                ["RIF"] = Med("Rifafour", "Rifampicin / isoniazid / pyrazinamide / ethambutol", "ARV", "Tablet", "fixed dose"),
                ["SALB"] = Med("Asthavent", "Salbutamol", "CORT", "Inhaler", "100 mcg"),
                ["BUDE"] = Med("Budeflam", "Budesonide", "CORT", "Inhaler", "200 mcg"),
                ["CARB"] = Med("Neomercazole", "Carbimazole", "THYR", "Tablet", "5 mg"),
            };
            db.MedicalConditions.AddRange(conditions.Values);
            db.Allergies.AddRange(allergies.Values);
            db.Medications.AddRange(medications.Values);
            await db.SaveChangesAsync();

            var history = new (int Patient, string[] Cond, string[] All, string[] Med)[]
            {
                (1, new[] { "IDA", "HTN", "HMB" }, new[] { "PEN", "NUT" }, new[] { "FE", "FOL", "B12", "FCM", "TXA", "PRED", "AML", "ENAL", "MET", "LEVO" }),
                (2, new[] { "AF", "HTN" }, new[] { "NSAID", "SHELL" }, new[] { "WARF", "AML", "BIS" }),
                (3, new[] { "HIV", "IDA" }, new[] { "SULF" }, new[] { "TLD", "FE" }),
                (4, new[] { "CLL", "T2DM" }, new[] { "SHELL" }, new[] { "MET" }),
                (5, new[] { "DVT", "HYPO" }, new[] { "HEP", "LATEX" }, new[] { "RIVA", "LEVO" }),
                (6, new[] { "ITP" }, new[] { "EGG" }, new[] { "PRED" }),
                (7, new[] { "B12", "CKD", "HTN" }, new[] { "IOD" }, new[] { "B12", "ENAL" }),
                (8, new[] { "PV" }, new[] { "BEE" }, new[] { "HU" }),
                (9, new[] { "HMB", "IDA" }, new[] { "DUST" }, new[] { "FCM", "TXA" }),
                (10, new[] { "MDS", "HTN" }, new[] { "COD" }, new[] { "FOL", "AML" }),
                (11, new[] { "APS" }, new[] { "PEN" }, new[] { "WARF" }),
            };
            foreach (var h in history)
            {
                var uid = U(c, DemoPeople.Patient(h.Patient)).Id;
                foreach (var k in h.Cond) db.PatientConditions.Add(new PatientCondition { UserId = uid, ConditionId = conditions[k].Id });
                foreach (var k in h.All) db.PatientAllergies.Add(new PatientAllergy { UserId = uid, AllergyId = allergies[k].Id });
                foreach (var k in h.Med) db.PatientMedications.Add(new PatientMedication { UserId = uid, MedicationId = medications[k].Id });
            }
            await db.SaveChangesAsync();
        }

        // ── Lab catalogue: haematology only, per the NMBHDL brief ────────

        private static async Task SeedCatalogueAsync(Ctx c)
        {
            var db = c.Db;

            var edta = new SampleType { Name = "Whole Blood (EDTA)", Description = "K2-EDTA anticoagulated venous blood, 4 mL", TubeColour = "Purple", SpecimenViabilityMinutes = 1440, RefrigeratedStabilityMinutes = 2880, IsActive = true };
            var citrate = new SampleType { Name = "Citrated Plasma", Description = "3.2% sodium citrate, 9:1 fill, processed within 4 h", TubeColour = "Blue", SpecimenViabilityMinutes = 240, RefrigeratedStabilityMinutes = 240, IsActive = true };
            var marrow = new SampleType { Name = "Bone Marrow Aspirate", Description = "EDTA-anticoagulated marrow aspirate with spicules", TubeColour = "Green", SpecimenViabilityMinutes = 180, RefrigeratedStabilityMinutes = 240, IsActive = true };
            var esrTube = new SampleType { Name = "Whole Blood (ESR)", Description = "Sodium citrate 3.8% Westergren tube, 4:1 fill", TubeColour = "Black", SpecimenViabilityMinutes = 240, RefrigeratedStabilityMinutes = 1440, IsActive = true };
            db.SampleTypes.AddRange(edta, citrate, marrow, esrTube);

            var fbc = new TestCategory { CategoryName = "Full Blood Count", Description = "Automated analyser red cell, white cell and platelet indices", IsActive = true };
            var diff = new TestCategory { CategoryName = "Differential Count", Description = "White cell differential (absolute counts)", IsActive = true };
            var film = new TestCategory { CategoryName = "Peripheral Blood Film", Description = "Stained smear morphology and manual counts", IsActive = true };
            var coag = new TestCategory { CategoryName = "Coagulation Studies", Description = "Clotting-time, factor and haemostasis assays", IsActive = true };
            var bm = new TestCategory { CategoryName = "Bone Marrow Studies", Description = "Marrow aspirate morphology", IsActive = true };
            var special = new TestCategory { CategoryName = "Special Haematology", Description = "Inflammatory and ancillary haematology tests", IsActive = true };
            db.TestCategories.AddRange(fbc, diff, film, coag, bm, special);

            var supA = new Supplier { SupplierName = "Bay Medical Supplies CC", ContactPerson = "Anelisa Botha", EmailAddress = "orders@baymedsupplies.co.za", IsActive = true };
            var supB = new Supplier { SupplierName = "Sysmex Diagnostics SA", ContactPerson = "Gerald Naidoo", EmailAddress = "orders@sysmex-diag.co.za", IsActive = true };
            var supC = new Supplier { SupplierName = "MediStain Africa", ContactPerson = "Lindiwe Molefe", EmailAddress = "sales@medistain.africa", IsActive = true };
            var supD = new Supplier { SupplierName = "LabServ Distributors", ContactPerson = "Chris Olivier", EmailAddress = "accounts@labserv.co.za", IsActive = true };
            var supE = new Supplier { SupplierName = "Nelson Mandela Bay Scientific", ContactPerson = "Ayanda Jali", EmailAddress = "orders@nmbscientific.co.za", IsActive = true };
            db.Suppliers.AddRange(supA, supB, supC, supD, supE);
            await db.SaveChangesAsync();

            Consumable Con(string name, Supplier s, int reorder) =>
                new() { ConsumableName = name, SupplierId = s.Id, ReorderLevel = reorder, QuantityOnHand = 500, IsActive = true };

            var edtaTube = Con("EDTA Vacutainer Tube 4 mL", supA, 100);
            var citTube = Con("Sodium Citrate Tube 3.2% 2.7 mL", supA, 60);
            var westergren = Con("ESR Westergren Tube 3.8%", supA, 50);
            var slide = Con("Glass Microscope Slide", supA, 200);
            var analyser = Con("Haematology Analyser Reagent Pack", supB, 40);
            var ptReagent = Con("PT/INR Thromboplastin Reagent", supB, 20);
            var apttReagent = Con("aPTT Reagent", supB, 20);
            var fibReagent = Con("Fibrinogen (Clauss) Reagent", supB, 15);
            var ddReagent = Con("D-Dimer Latex Reagent", supB, 10);
            var f8Plasma = Con("Factor VIII Deficient Plasma", supB, 4);
            var wright = Con("Wright-Giemsa Stain", supC, 20);
            var nmb = Con("New Methylene Blue Stain", supC, 10);
            var needle = Con("Bone Marrow Aspiration Needle", supC, 5);
            var ivy = Con("Ivy Bleeding Time Device", supD, 10);
            var capillary = Con("Capillary Blood Collection Tube", supD, 40);
            var pipette = Con("Transfer Pipette 3 mL", supA, 80);
            var lancet = Con("Safety Lancet", supE, 100);
            var control = Con("Haematology Control Blood", supB, 12);
            var cover = Con("Microscope Cover Slip", supC, 150);
            var swab = Con("Alcohol Swab", supE, 200);
            db.Consumables.AddRange(edtaTube, citTube, westergren, slide, analyser, ptReagent, apttReagent, fibReagent,
                ddReagent, f8Plasma, wright, nmb, needle, ivy, capillary, pipette, lancet, control, cover, swab);
            await db.SaveChangesAsync();

            TestType T(string name, TestCategory cat, SampleType st, string unit, decimal min, decimal max, int tat, params Consumable[] cons)
            {
                var t = new TestType
                {
                    TestName = name, CategoryId = cat.Id, SampleTypeId = st.Id, UnitOfMeasurement = unit,
                    NormalRangeMin = min, NormalRangeMax = max, TurnaroundTimeMinutes = tat, IsActive = true
                };
                foreach (var x in cons) t.Consumables.Add(x);
                c.Tests[name] = t;
                return t;
            }

            db.TestTypes.AddRange(
                T("Haemoglobin", fbc, edta, "g/dL", 12m, 16m, 60, edtaTube, analyser),
                T("White Cell Count", fbc, edta, "x10³/µL", 4m, 11m, 60, edtaTube, analyser),
                T("Red Cell Count", fbc, edta, "x10⁶/µL", 4.2m, 5.4m, 60, edtaTube, analyser),
                T("Platelet Count", fbc, edta, "x10³/µL", 150m, 400m, 60, edtaTube, analyser),
                T("Mean Cell Volume", fbc, edta, "fL", 80m, 100m, 60, edtaTube, analyser),
                T("Haematocrit", fbc, edta, "%", 36m, 48m, 60, edtaTube, analyser),
                T("Neutrophils", diff, edta, "x10³/µL", 2m, 7.5m, 90, analyser, slide, wright),
                T("Lymphocytes", diff, edta, "x10³/µL", 1m, 4m, 90, analyser, slide, wright),
                T("Eosinophils", diff, edta, "x10³/µL", 0m, 0.5m, 90, analyser, slide, wright),
                T("Reticulocyte Count", film, edta, "%", 0.5m, 2.5m, 120, slide, nmb),
                T("Blast Cells (Film)", film, edta, "%", 0m, 1m, 120, slide, wright),
                T("Prothrombin Time", coag, citrate, "s", 11m, 13.5m, 60, citTube, ptReagent),
                T("INR", coag, citrate, "ratio", 0.8m, 1.2m, 60, citTube, ptReagent),
                T("aPTT", coag, citrate, "s", 25m, 35m, 60, citTube, apttReagent),
                T("Fibrinogen", coag, citrate, "g/L", 2m, 4m, 90, citTube, fibReagent),
                T("D-Dimer", coag, citrate, "µg/mL FEU", 0m, 0.5m, 90, citTube, ddReagent),
                T("Factor VIII Activity", coag, citrate, "%", 50m, 150m, 1440, citTube, apttReagent, f8Plasma),
                T("Marrow Blast Percentage", bm, marrow, "%", 0m, 5m, 1440, needle, slide, wright),
                T("Myeloid:Erythroid Ratio", bm, marrow, "ratio", 2m, 4m, 1440, needle, slide, wright),
                T("ESR", special, esrTube, "mm/h", 0m, 20m, 60, westergren),
                T("Delayed CBC", fbc, edta, "x10³/µL", 4m, 11m, 240, edtaTube, analyser),
                T("Sample Retention Archive", special, edta, "archive", 0m, 1m, 1440, edtaTube),
                T("Cold Agglutinin", special, edta, "titre", 0m, 64m, 180, edtaTube),
                T("Cryoglobulin", special, edta, "qual", 0m, 0m, 180, edtaTube),
                T("Mean Cell Haemoglobin", fbc, edta, "pg", 27m, 32m, 60, edtaTube, analyser),
                T("MCHC", fbc, edta, "g/dL", 32m, 36m, 60, edtaTube, analyser),
                T("Red Cell Distribution Width", fbc, edta, "%", 11m, 15m, 60, edtaTube, analyser),
                T("Monocytes", diff, edta, "x10³/µL", 0.2m, 1m, 90, analyser, slide, wright),
                T("Basophils", diff, edta, "x10³/µL", 0m, 0.2m, 90, analyser, slide, wright),
                T("Sickle Cell Screen", special, edta, "qual", 0m, 0m, 180, edtaTube));
            var bleedingTime = T("Bleeding Time (Ivy)", coag, citrate, "min", 2m, 7m, 30, ivy);
            bleedingTime.IsActive = false;
            db.TestTypes.Add(bleedingTime);
            await db.SaveChangesAsync();

            // Scopes overlap so every live test type has at least two qualified technicians (capture + peer verify).
            var scopes = new Dictionary<string, TestCategory[]>
            {
                [DemoPeople.Tech1] = new[] { fbc, diff, film, bm, special, coag },
                [DemoPeople.Tech2] = new[] { fbc, diff, coag, film, special },
                [DemoPeople.Tech3] = new[] { coag, film, bm, special },
                [DemoPeople.Tech4] = new[] { fbc, diff, coag, special },
                [DemoPeople.Tech5] = new[] { fbc, diff },
            };
            var profiles = await db.LabTechnicianProfiles.Include(p => p.User).ToListAsync();
            foreach (var (email, cats) in scopes)
            {
                var profile = profiles.First(p => p.User.Email == email);
                var catIds = cats.Select(x => x.Id).ToHashSet();
                var types = c.Tests.Values.Where(t => t.IsActive && catIds.Contains(t.CategoryId)).ToList();
                profile.TestTypeId = types[0].Id;
                foreach (var t in types)
                    db.LabTechnicianTestAssignments.Add(new LabTechnicianTestAssignment { LabTechnicianUserId = profile.UserId, TestTypeId = t.Id });
            }
            await db.SaveChangesAsync();

            var bench = new[] { DemoPeople.Tech1, DemoPeople.Tech2, DemoPeople.Tech3, DemoPeople.Tech4, DemoPeople.TechEmail(6), DemoPeople.TechEmail(7), DemoPeople.TechEmail(8), DemoPeople.TechEmail(9) }
                .Select(email => U(c, email).Id).ToList();
            foreach (var test in c.Tests.Values.Where(t => t.IsActive))
            {
                var holders = db.LabTechnicianTestAssignments.Where(a => a.TestTypeId == test.Id).Select(a => a.LabTechnicianUserId).ToList();
                foreach (var techId in bench)
                {
                    if (holders.Count >= 2) break;
                    if (holders.Contains(techId)) continue;
                    db.LabTechnicianTestAssignments.Add(new LabTechnicianTestAssignment { LabTechnicianUserId = techId, TestTypeId = test.Id });
                    holders.Add(techId);
                }
            }
            await db.SaveChangesAsync();
        }

        // ── Workflow, driven through the real services ───────────────────

        private static DoctorWorkflowService DoctorService(Ctx c, string doctorEmail)
        {
            var user = U(c, doctorEmail);
            var principal = new ClaimsPrincipal(new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, $"{user.FirstName} {user.Surname}"),
                new Claim(ClaimTypes.Role, nameof(UserRole.Doctor)),
            }, "Seed"));
            var http = new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = principal } };
            return new DoctorWorkflowService(c.Db, http);
        }

        /// <summary>A walk-in patient the haematologist registers through the portal (no email is sent while seeding).</summary>
        private static void RegisterWalkInPatient(Ctx c, string password)
        {
            var p = DemoPeople.NewPatient;
            var email = DemoPeople.Patient(DemoPeople.NewlyRegisteredPatient);
            var previous = c.Db.Users.FirstOrDefault(u => u.Email == email);
            if (previous != null)
            {
                c.Db.Users.Remove(previous);
                c.Db.SaveChanges();
            }
            DoctorService(c, DemoPeople.Doctor1).SavePatient(new DocPatient
            {
                Name = p.Name,
                Surname = p.Surname,
                DateOfBirth = p.Dob,
                SaIdNumber = DemoPeople.SaId(p.Dob, p.Male, 4127),
                Cellphone = p.Phone,
                Email = email,
                TempPassword = password,
                Conditions = new() { "Haemophilia A" },
                Allergies = new() { "Codeine" },
                Medications = new() { "Factor VIII concentrate" },
            });
            c.Users[email] = c.Db.Users.First(u => u.Email == email);
        }

        private static string Key(Ctx c, string techEmail) => U(c, techEmail).Id.ToString();

        private static void Ensure(SelectTestResultDto r, string step)
        {
            if (!r.Success) throw new InvalidOperationException($"Demo seed step '{step}' failed: {r.Message}");
        }

        /// <summary>Doctor submits a request with one barcode per required container.</summary>
        private static LabTestRequest Submit(Ctx c, string doctorEmail, int patient, string urgency, string notes, DateTime t0, params string[] tests)
        {
            var svc = DoctorService(c, doctorEmail);
            var ids = tests.Select(n => c.Tests[n].Id).ToList();
            var containers = svc.RequiredSamples(ids).Count;
            var barcodes = Enumerable.Range(0, containers).Select(_ => $"NMB{++c.BarcodeSeq:D6}").ToList();

            var doc = svc.RegisterRequest(new SubmitRequestDto
            {
                PatientId = U(c, DemoPeople.Patient(patient)).Id,
                Urgency = urgency,
                Notes = notes,
                TestTypeIds = ids,
                SampleBarcodes = barcodes,
            });
            c.Timeline.Add((doc.RequestId, t0));
            return c.Db.LabTestRequests
                .Include(r => r.RequestItems).ThenInclude(i => i.TestType)
                .Include(r => r.Samples)
                .First(r => r.TestRequestId == doc.RequestId);
        }

        private static void Receive(Ctx c, LabTestRequest req, string techEmail)
        {
            var lab = new LabTechnicianWorkflowService(c.Db);
            var tech = U(c, techEmail);
            var groups = req.RequestItems
                .GroupBy(i => i.SampleId)
                .Select(g => new { Ids = string.Join(",", g.Select(i => i.RequestItemId)), Barcode = req.Samples.FirstOrDefault(s => s.SampleId == g.Key)?.Barcode ?? "" })
                .ToList();
            Ensure(lab.ConfirmReceiveSamples(new ConfirmReceiveDto
            {
                RequestNumber = req.RequestNumber,
                IdGroups = groups.Select(g => g.Ids).ToArray(),
                Barcodes = groups.Select(g => g.Barcode).ToArray(),
                TechnicianName = $"{tech.FirstName} {tech.Surname}",
            }), $"receive {req.RequestNumber}");

            foreach (var s in c.Db.LabSamples.Include(x => x.RequestItems).ThenInclude(i => i.TestType).ThenInclude(t => t.Category).Where(s => s.TestRequestId == req.TestRequestId))
            {
                if (SpecimenStorage.IsKnown(s.StorageLocation))
                    continue;
                var item = s.RequestItems.FirstOrDefault();
                s.StorageLocation = SpecimenStorage.ZoneFor(item?.TestType?.TestName, item?.TestType?.Category?.CategoryName);
            }
            c.Db.SaveChanges();
        }

        private static LabRequestItem Item(LabTestRequest req, string test) =>
            req.RequestItems.First(i => i.TestType.TestName == test);

        private static void Select(Ctx c, LabTestRequest req, string test, string techEmail) =>
            Ensure(new LabTechnicianWorkflowService(c.Db).SelectTest(Item(req, test).RequestItemId, Key(c, techEmail)), $"select {test}");

        private static int Capture(Ctx c, LabTestRequest req, string test, string techEmail, string value, string? notes = null)
        {
            var item = Item(req, test);
            Ensure(new LabTechnicianWorkflowService(c.Db).CaptureResult(new CaptureResultDto
            {
                RequestItemId = item.RequestItemId,
                ResultData = value,
                Notes = notes,
                TechnicianExternalKey = Key(c, techEmail),
            }), $"capture {test}");
            return c.Db.LabTestResults.Where(r => r.RequestItemId == item.RequestItemId).Max(r => r.TestResultId);
        }

        private static void Approve(Ctx c, int resultId, string techEmail) =>
            Ensure(new LabTechnicianWorkflowService(c.Db).ApproveResult(new VerifyResultDto
            {
                TestResultId = resultId,
                TechnicianExternalKey = Key(c, techEmail),
            }), $"approve {resultId}");

        private static void Reject(Ctx c, int resultId, string techEmail, string notes) =>
            Ensure(new LabTechnicianWorkflowService(c.Db).RejectResult(new VerifyResultDto
            {
                TestResultId = resultId,
                TechnicianExternalKey = Key(c, techEmail),
                ValidationNotes = notes,
            }), $"reject {resultId}");

        private static void Recapture(Ctx c, int resultId, string techEmail, string value, string notes) =>
            Ensure(new LabTechnicianWorkflowService(c.Db).SubmitRecapture(new RecaptureDto
            {
                TestResultId = resultId,
                NewResultData = value,
                NewNotes = notes,
                TechnicianExternalKey = Key(c, techEmail),
            }), $"recapture {resultId}");

        private static void LabCancel(Ctx c, LabTestRequest req, string techEmail, string reason) =>
            Ensure(new LabTechnicianWorkflowService(c.Db).CancelRequest(req.RequestNumber, reason, Key(c, techEmail)), $"lab cancel {req.RequestNumber}");

        /// <summary>Select + capture + peer-approve one test.</summary>
        private static void Run(Ctx c, LabTestRequest req, string test, string value, string capturer, string verifier, string? notes = null)
        {
            Select(c, req, test, capturer);
            var id = Capture(c, req, test, capturer, value, notes);
            Approve(c, id, verifier);
        }

        private static void Release(Ctx c, string doctorEmail, LabTestRequest req, string? note, bool appointment = false)
        {
            // Check if there are any abnormal results that need appointment mode
            var abnormalExists = c.Db.LabRequestItems
                .Where(i => i.TestRequestId == req.TestRequestId 
                         && i.IsAbnormal 
                         && i.ProgressStatusId == StatusMapper.ProgressVerified
                         && i.ReleasedToPatientAt == null)
                .Any();

            // Force appointment mode if abnormal results exist and not already in appointment mode
            var releaseMode = (abnormalExists && !appointment) ? "appointment" : (appointment ? "appointment" : "results");
            var consultationConfirmed = abnormalExists && releaseMode == "appointment";

            var doc = DoctorService(c, doctorEmail).ReleaseResults(new ReleaseResultsDto
            {
                RequestId = req.TestRequestId,
                ReleaseMode = releaseMode,
                Note = note,
                ConsultationConfirmed = consultationConfirmed,
            });
            if (doc == null || c.Db.LabTestRequests.AsNoTracking().First(r => r.TestRequestId == req.TestRequestId).RequestStatusId != StatusMapper.RequestReleased)
                throw new InvalidOperationException($"Demo seed could not release {req.RequestNumber}.");
        }

        private static async Task SeedWorkflowAsync(Ctx c)
        {
            var now = DateTime.Now;
            DateTime Day(int daysAgo, double hour) => now.AddDays(-daysAgo).Date.AddHours(hour);
            const string d1 = DemoPeople.Doctor1, d2 = DemoPeople.Doctor2, d3 = DemoPeople.Doctor3, d4 = DemoPeople.Doctor4, d5 = DemoPeople.Doctor5;
            const string lebo = DemoPeople.Tech1, aisha = DemoPeople.Tech2, sizwe = DemoPeople.Tech3, charmaine = DemoPeople.Tech4, themba = DemoPeople.Tech5;
            LabTestRequest r;

            // 1 Thandi Ndlovu - iron deficiency anaemia, Hb recovering on oral iron.
            r = Submit(c, d2, 1, "Routine", "Tired all the time with heavy periods. Query anaemia.", Day(150, 9), "Haemoglobin", "Mean Cell Volume", "Platelet Count");
            Receive(c, r, themba);
            Run(c, r, "Haemoglobin", "9.1", themba, lebo);
            Run(c, r, "Mean Cell Volume", "71", themba, lebo);
            Run(c, r, "Platelet Count", "412", themba, lebo);
            Release(c, d2, r, "Microcytic anaemia. Referred to Dr Mthembu (haematology) for work-up.");

            r = Submit(c, d1, 1, "Routine", "Fatigue, pallor and pica. Iron deficiency - baseline before oral iron.", Day(120, 8.5), "Haemoglobin");
            Receive(c, r, lebo);
            Select(c, r, "Haemoglobin", lebo);
            var hb = Capture(c, r, "Haemoglobin", lebo, "9.8");
            Reject(c, hb, aisha, "Analyser QC level 2 out of range this morning - rerun after recalibration.");
            Recapture(c, hb, lebo, "8.9", "Rerun after QC recalibration.");
            Approve(c, hb, aisha);
            Release(c, d1, r, "Low haemoglobin confirmed. Start ferrous sulphate 200 mg daily.");

            r = Submit(c, d1, 1, "Routine", "Six-week review on oral iron.", Day(60, 9), "Haemoglobin", "Reticulocyte Count");
            Receive(c, r, lebo);
            Run(c, r, "Haemoglobin", "10.4", lebo, aisha);
            Run(c, r, "Reticulocyte Count", "3.1", sizwe, lebo, "Reticulocytosis consistent with iron response.");
            Release(c, d1, r, "Good response to iron - continue treatment.");

            r = Submit(c, d1, 1, "Routine", "Three-month follow-up on iron therapy.", Day(20, 10), "Haemoglobin");
            Receive(c, r, aisha);
            Run(c, r, "Haemoglobin", "11.8", lebo, aisha);
            Release(c, d1, r, "Almost back in range. Repeat full blood count in three months.");

            Submit(c, d1, 1, "Routine", "Routine FBC at end of iron course.", now.AddHours(-2), "Haemoglobin", "White Cell Count", "Platelet Count");

            // 2 Johan van Wyk - warfarin for atrial fibrillation.
            r = Submit(c, d1, 2, "Routine", "Warfarin 5 mg daily. Target INR 2–3.", Day(45, 8), "INR");
            Receive(c, r, sizwe);
            Run(c, r, "INR", "2.6", aisha, sizwe);
            Release(c, d1, r, "INR in therapeutic range. Continue current dose.");

            r = Submit(c, d1, 2, "Urgent", "Gum bleeding after dental visit. Check INR.", Day(30, 11), "INR");
            Receive(c, r, sizwe);
            LabCancel(c, r, sizwe, "Sample clotted and under-filled citrate tube - please recollect.");

            r = Submit(c, d1, 2, "Routine", "Repeat INR after recollection.", Day(14, 9), "INR");
            Receive(c, r, aisha);
            Run(c, r, "INR", "3.8", aisha, sizwe);
            Release(c, d1, r, "INR above target. Reduce warfarin to 4 mg and recheck in one week.");

            r = Submit(c, d1, 2, "Urgent", "Dose reduced to 4 mg. Easy bruising - check INR and PT today.", now.AddMinutes(-50), "INR", "Prothrombin Time");
            Receive(c, r, sizwe);

            // 3 Nomsa Khumalo - HIV on TLD with iron deficiency.
            r = Submit(c, d2, 3, "Routine", "On TLD for four years, viral load suppressed. Annual FBC.", Day(75, 10), "Haemoglobin", "White Cell Count", "Platelet Count");
            Receive(c, r, charmaine);
            Run(c, r, "Haemoglobin", "10.2", charmaine, aisha);
            Run(c, r, "White Cell Count", "3.6", charmaine, aisha);
            Run(c, r, "Platelet Count", "180", charmaine, aisha);
            Release(c, d2, r, "Mild anaemia and low white cells - repeat FBC in three months.");

            r = Submit(c, d1, 3, "Routine", "Duplicate - ordered twice in error.", Day(3, 14), "Haemoglobin");
            DoctorService(c, d1).CancelRequest(new CancelRequestDto { RequestId = r.TestRequestId, CancellationReason = "Duplicate request - ordered twice in error." });

            r = Submit(c, d1, 3, "Routine", "HIV on TLD, known iron deficiency. Fatigue and recurrent infections.", now.AddHours(-3), "Haemoglobin", "White Cell Count", "Platelet Count", "Neutrophils");
            Receive(c, r, lebo);
            Select(c, r, "Haemoglobin", lebo);
            Capture(c, r, "Haemoglobin", lebo, "10.9");
            Select(c, r, "White Cell Count", lebo);
            Select(c, r, "Neutrophils", aisha);
            Capture(c, r, "Neutrophils", aisha, "1.2", "Mild neutropenia on film review.");

            // 4 Peter Botha - chronic lymphocytic leukaemia.
            r = Submit(c, d5, 4, "Routine", "Weight loss and cervical lymphadenopathy. Query lymphoproliferative disorder.", Day(170, 9.5), "White Cell Count", "Lymphocytes", "ESR");
            Receive(c, r, themba);
            Run(c, r, "White Cell Count", "18.2", themba, lebo);
            Run(c, r, "Lymphocytes", "13.9", themba, aisha, "Mature small lymphocytes with smudge cells.");
            Run(c, r, "ESR", "42", lebo, sizwe);
            Release(c, d5, r, "Lymphocytosis - referred to Dr Mthembu for haematology opinion.");

            r = Submit(c, d1, 4, "Routine", "Referral from oncology: lymphocytosis on insurance medical.", Day(90, 9), "White Cell Count", "Lymphocytes");
            Receive(c, r, lebo);
            Run(c, r, "White Cell Count", "32.0", lebo, aisha);
            Run(c, r, "Lymphocytes", "27.4", aisha, lebo, "Smudge cells present.");
            Release(c, d1, r, "Raised lymphocytes - please book an appointment to discuss further tests.", appointment: true);

            r = Submit(c, d1, 4, "Stat", "Known CLL, fever 39 °C and night sweats. Rule out progression / infection.", now.AddHours(-6), "White Cell Count", "Lymphocytes", "Haemoglobin", "Platelet Count");
            Receive(c, r, lebo);
            Run(c, r, "White Cell Count", "48.5", lebo, aisha, "Critical value phoned to Dr Mthembu.");
            Run(c, r, "Lymphocytes", "41.2", aisha, lebo);
            Run(c, r, "Haemoglobin", "10.1", lebo, aisha);
            Run(c, r, "Platelet Count", "98", lebo, aisha);

            r = Submit(c, d1, 4, "Urgent", "Staging marrow for CLL.", now.AddHours(-20), "Marrow Blast Percentage");
            Receive(c, r, sizwe);
            Select(c, r, "Marrow Blast Percentage", lebo);
            var marrow = Capture(c, r, "Marrow Blast Percentage", lebo, "12");
            Reject(c, marrow, sizwe, "Differential based on only 200 cells and particles are sparse - repeat a 500-cell count on a second slide.");

            // 5 Fatima Ismail - DVT on rivaroxaban.
            r = Submit(c, d1, 5, "Urgent", "Left calf swelling, on rivaroxaban. Baseline coagulation screen.", Day(10, 13), "Prothrombin Time", "INR", "aPTT", "Fibrinogen", "D-Dimer");
            Receive(c, r, aisha);
            Run(c, r, "Prothrombin Time", "14.2", aisha, sizwe);
            Run(c, r, "INR", "1.3", aisha, sizwe);
            Run(c, r, "aPTT", "33", charmaine, sizwe);
            Run(c, r, "Fibrinogen", "4.6", sizwe, aisha);
            Run(c, r, "D-Dimer", "1.8", sizwe, charmaine, "Raised D-dimer.");
            Release(c, d1, r, "D-dimer is raised. Please book a follow-up consultation this week.", appointment: true);

            Submit(c, d2, 5, "Routine", "Pre-operative FBC before thyroid surgery.", now.AddMinutes(-35), "Haemoglobin", "White Cell Count", "Platelet Count");

            // 6 Lwazi Tshabalala (child) - immune thrombocytopenia.
            r = Submit(c, d4, 6, "Stat", "Seven-year-old with petechiae and gum bleeding after a viral illness.", Day(40, 7.5), "Platelet Count", "Haemoglobin", "White Cell Count");
            Receive(c, r, charmaine);
            Run(c, r, "Platelet Count", "12", charmaine, lebo, "Critical value phoned to Dr Mahlangu. No platelet clumping on film.");
            Run(c, r, "Haemoglobin", "12.1", charmaine, lebo);
            Run(c, r, "White Cell Count", "7.8", charmaine, lebo);
            Release(c, d4, r, "Severe thrombocytopenia consistent with ITP - admitted for IV immunoglobulin.");

            r = Submit(c, d4, 6, "Urgent", "Day 14 after IVIG.", Day(26, 9), "Platelet Count");
            Receive(c, r, themba);
            Run(c, r, "Platelet Count", "45", themba, charmaine);
            Release(c, d4, r, "Platelets recovering. Continue prednisone taper.");

            r = Submit(c, d4, 6, "Routine", "Clinic review, no bleeding.", Day(5, 10), "Platelet Count");
            Receive(c, r, lebo);
            Run(c, r, "Platelet Count", "118", lebo, charmaine);
            Release(c, d4, r, "Recovering well - stop prednisone.");

            r = Submit(c, d4, 6, "Routine", "Four weeks off steroids.", now.AddHours(-1), "Platelet Count");
            Receive(c, r, charmaine);
            Select(c, r, "Platelet Count", charmaine);

            // 7 Grace Adams - vitamin B12 deficiency with CKD stage 3.
            r = Submit(c, d3, 7, "Routine", "Paraesthesia in both feet, glossitis. CKD 3 on enalapril.", Day(100, 8), "Haemoglobin", "Mean Cell Volume", "Reticulocyte Count", "ESR");
            Receive(c, r, lebo);
            Run(c, r, "Haemoglobin", "8.4", lebo, aisha);
            Run(c, r, "Mean Cell Volume", "112", lebo, aisha, "Oval macrocytes and hypersegmented neutrophils.");
            Run(c, r, "Reticulocyte Count", "0.8", sizwe, lebo);
            Run(c, r, "ESR", "38", charmaine, sizwe);
            Release(c, d3, r, "Macrocytic anaemia - vitamin B12 1000 mcg IM loading course started.");

            r = Submit(c, d3, 7, "Routine", "Four weeks into B12 replacement.", Day(55, 9), "Haemoglobin", "Mean Cell Volume");
            Receive(c, r, lebo);
            LabCancel(c, r, lebo, "Grossly haemolysed sample - please recollect.");

            r = Submit(c, d3, 7, "Routine", "Recollection after haemolysed sample.", Day(30, 9), "Haemoglobin", "Mean Cell Volume");
            Receive(c, r, charmaine);
            Run(c, r, "Haemoglobin", "10.9", charmaine, aisha);
            Run(c, r, "Mean Cell Volume", "101", charmaine, aisha);
            Release(c, d3, r, "Improving. Continue monthly B12 injections.");

            r = Submit(c, d3, 7, "Routine", "Three-month review on B12.", Day(2, 10), "Haemoglobin", "Mean Cell Volume");
            Receive(c, r, aisha);
            Run(c, r, "Haemoglobin", "11.6", aisha, charmaine);
            Select(c, r, "Mean Cell Volume", charmaine);
            Capture(c, r, "Mean Cell Volume", charmaine, "96");

            // 8 Sibusiso Zulu - polycythaemia vera.
            r = Submit(c, d1, 8, "Urgent", "Plethora, headaches and pruritus after hot showers.", Day(80, 8.5), "Haemoglobin", "Haematocrit", "Platelet Count");
            Receive(c, r, lebo);
            Run(c, r, "Haemoglobin", "19.8", lebo, charmaine);
            Run(c, r, "Haematocrit", "58", lebo, charmaine);
            Run(c, r, "Platelet Count", "520", lebo, charmaine);
            Release(c, d1, r, "Raised haemoglobin and haematocrit - book venesection and JAK2 testing.", appointment: true);

            r = Submit(c, d1, 8, "Routine", "After three venesections.", Day(40, 9), "Haemoglobin", "Haematocrit");
            Receive(c, r, charmaine);
            Run(c, r, "Haemoglobin", "17.2", charmaine, lebo);
            Run(c, r, "Haematocrit", "51", charmaine, lebo);
            Release(c, d1, r, "Improving - starting hydroxyurea 500 mg daily.");

            r = Submit(c, d1, 8, "Routine", "Four weeks on hydroxyurea.", Day(12, 9.5), "Haemoglobin", "Haematocrit");
            Receive(c, r, aisha);
            Run(c, r, "Haemoglobin", "15.9", aisha, charmaine);
            Run(c, r, "Haematocrit", "47", aisha, charmaine);
            Release(c, d1, r, "Target haematocrit below 45% - continue hydroxyurea.");

            r = Submit(c, d1, 8, "Routine", "Monthly monitoring on hydroxyurea.", now.AddHours(-4), "Haemoglobin", "Haematocrit");
            Receive(c, r, lebo);

            // 9 Anele Mabuza - heavy menstrual bleeding with iron deficiency.
            r = Submit(c, d2, 9, "Urgent", "Heavy periods, dizziness on standing. Pale.", Day(25, 11), "Haemoglobin", "Mean Cell Volume", "Platelet Count");
            Receive(c, r, lebo);
            Run(c, r, "Haemoglobin", "7.9", lebo, aisha, "Critical value phoned to Dr Naidoo.");
            Run(c, r, "Mean Cell Volume", "68", lebo, aisha);
            Run(c, r, "Platelet Count", "410", lebo, aisha);
            Release(c, d2, r, "Haemoglobin 7.9 - please come in today; iron infusion to be arranged.", appointment: true);

            r = Submit(c, d2, 9, "Routine", "Three weeks after Ferinject infusion.", Day(1, 9), "Haemoglobin", "Mean Cell Volume");
            Receive(c, r, charmaine);
            Run(c, r, "Haemoglobin", "9.6", charmaine, lebo);
            Run(c, r, "Mean Cell Volume", "72", charmaine, lebo);

            // 10 Hendrik Pretorius - myelodysplastic syndrome.
            r = Submit(c, d3, 10, "Routine", "Progressive tiredness, bruising and two chest infections this winter.", Day(140, 9), "Haemoglobin", "White Cell Count", "Platelet Count");
            Receive(c, r, themba);
            Run(c, r, "Haemoglobin", "8.9", themba, aisha);
            Run(c, r, "White Cell Count", "2.1", themba, aisha);
            Run(c, r, "Platelet Count", "88", themba, aisha);
            Release(c, d3, r, "Pancytopenia - referred to Dr Mthembu for bone marrow examination.");

            r = Submit(c, d1, 10, "Urgent", "Pancytopenia under investigation. Bone marrow aspirate from right posterior iliac crest.", Day(130, 10), "Marrow Blast Percentage", "Myeloid:Erythroid Ratio");
            Receive(c, r, sizwe);
            Run(c, r, "Marrow Blast Percentage", "8", lebo, sizwe, "Dysplasia in erythroid and megakaryocyte lineages.");
            Run(c, r, "Myeloid:Erythroid Ratio", "1.2", lebo, sizwe);
            Release(c, d1, r, "Findings consistent with MDS with excess blasts - to discuss at the haematology MDT.", appointment: true);

            r = Submit(c, d1, 10, "Routine", "Two months on supportive care.", Day(60, 9), "Haemoglobin", "Blast Cells (Film)");
            Receive(c, r, lebo);
            Run(c, r, "Haemoglobin", "8.2", lebo, aisha);
            Run(c, r, "Blast Cells (Film)", "3", sizwe, lebo);
            Release(c, d1, r, "Stable. Continue folic acid and monthly monitoring.");

            r = Submit(c, d1, 10, "Urgent", "Breathless on exertion. Pre-transfusion count.", Day(8, 8), "Haemoglobin", "White Cell Count", "Platelet Count", "Neutrophils");
            Receive(c, r, aisha);
            Run(c, r, "Haemoglobin", "7.6", aisha, charmaine);
            Run(c, r, "White Cell Count", "1.8", aisha, charmaine);
            Run(c, r, "Platelet Count", "61", aisha, charmaine);
            Run(c, r, "Neutrophils", "0.7", aisha, charmaine, "Severe neutropenia.");
            Release(c, d1, r, "Two units of red cells booked for Thursday.");

            Submit(c, d1, 10, "Stat", "Post-transfusion check - feeling faint.", now.AddMinutes(-30), "Haemoglobin");

            // 11 Priya Govender - antiphospholipid syndrome on warfarin.
            r = Submit(c, d3, 11, "Routine", "APS with previous pregnancy loss. Warfarin 5 mg, target INR 2–3.", Day(70, 8), "INR", "aPTT");
            Receive(c, r, sizwe);
            Run(c, r, "INR", "2.4", sizwe, aisha);
            Run(c, r, "aPTT", "48", sizwe, aisha, "Prolonged aPTT in keeping with lupus anticoagulant.");
            Release(c, d3, r, "INR therapeutic. aPTT prolonged as expected with lupus anticoagulant.");

            r = Submit(c, d3, 11, "Routine", "Missed two doses last week.", Day(21, 9), "INR");
            Receive(c, r, charmaine);
            Run(c, r, "INR", "1.6", charmaine, sizwe);
            Release(c, d3, r, "Sub-therapeutic INR - take warfarin 6 mg for three days, then 5 mg.");

            r = Submit(c, d3, 11, "Routine", "Recheck after dose adjustment.", Day(7, 9), "INR");
            Receive(c, r, aisha);
            Run(c, r, "INR", "2.9", aisha, charmaine);
            Release(c, d3, r, "INR back in range.");

            r = Submit(c, d3, 11, "Urgent", "Calf pain on warfarin - check INR and D-dimer.", now.AddHours(-3), "INR", "D-Dimer");
            Receive(c, r, aisha);
            Select(c, r, "INR", aisha);
            var inr = Capture(c, r, "INR", aisha, "31");
            Reject(c, inr, charmaine, "Transcription error - analyser printout reads 3.1.");
            Recapture(c, inr, aisha, "3.1", "Corrected from analyser printout.");
            Approve(c, inr, charmaine);
            Select(c, r, "D-Dimer", sizwe);

            // 12 Kagiso Molefe - haemophilia A, registered by Dr Mthembu three days ago.
            r = Submit(c, d1, 12, "Urgent", "Swollen right knee after soccer, brother has haemophilia. Coagulation work-up.", Day(3, 10), "aPTT", "Prothrombin Time", "Factor VIII Activity");
            Receive(c, r, sizwe);
            Run(c, r, "aPTT", "58", sizwe, charmaine);
            Run(c, r, "Prothrombin Time", "12.4", sizwe, charmaine);
            Run(c, r, "Factor VIII Activity", "4", charmaine, sizwe, "Mixing study corrects - factor deficiency.");
            Release(c, d1, r, "Severe haemophilia A (factor VIII 4%) - referred to the haemophilia treatment centre.");

            SeedJudgingCoverage(c, now, Day);
            await c.Db.SaveChangesAsync();
        }

        /// <summary>
        /// Extra recent work so the named doctor, technician and patient meet the judging minimums
        /// and each of those reports fills more than one page.
        /// </summary>
        private static void SeedJudgingCoverage(Ctx c, DateTime now, Func<int, double, DateTime> day)
        {
            const string doctor = DemoPeople.Doctor1;
            const string peer = DemoPeople.Tech2;
            const string bench = DemoPeople.Tech1;

            // Four requests still waiting for the laboratory to receive more than one sample.
            Submit(c, doctor, 1, "Routine", "Antenatal-style full count and ESR before iron review.", day(2, 8), "Haemoglobin", "ESR");
            Submit(c, doctor, 3, "Urgent", "Fever and a sore throat. Full count and ESR today.", day(1, 9), "White Cell Count", "ESR");
            Submit(c, doctor, 4, "STAT", "Bleeding gums. Count and inflammatory marker before theatre.", day(1, 11), "Platelet Count", "ESR");
            Submit(c, doctor, 8, "Routine", "Monthly hydroxyurea check with an ESR.", now.AddHours(-5), "Haemoglobin", "ESR");

            // Six requests whose samples are in, and none of the tests have been picked up yet.
            SubmitThen(c, doctor, 5, "STAT", "Pre-operative count, samples just booked in.", day(4, 8), bench, select: false, "Haemoglobin", "Mean Cell Volume");
            SubmitThen(c, doctor, 6, "Urgent", "Petechiae returning. Samples received, not yet selected.", day(4, 10), bench, select: false, "Platelet Count", "Reticulocyte Count");
            SubmitThen(c, doctor, 7, "Routine", "B12 follow-up. Queued for selection.", day(5, 9), bench, select: false, "Lymphocytes");
            SubmitThen(c, doctor, 2, "Urgent", "Warfarin bruise check. Count queued.", day(3, 14), bench, select: false, "Haemoglobin", "Platelet Count");
            SubmitThen(c, doctor, 9, "STAT", "Dizzy, pale. Samples in the rack.", day(3, 16), bench, select: false, "Haemoglobin", "White Cell Count");
            SubmitThen(c, doctor, 10, "Routine", "Supportive-care month. Awaiting selection.", day(6, 9), bench, select: false, "Neutrophils", "Haemoglobin");

            // Five tests on this technician's bench, selected but not yet captured.
            SubmitThen(c, doctor, 1, "Routine", "Iron-course count in progress on the analyser.", day(2, 11), bench, select: true, "Haemoglobin", "White Cell Count");
            SubmitThen(c, doctor, 3, "Urgent", "Neutrophil count started, not captured.", day(2, 13), bench, select: true, "Platelet Count", "Neutrophils");
            SubmitThen(c, doctor, 11, "Routine", "Lymphocyte count open on the bench.", now.AddHours(-6), bench, select: true, "Lymphocytes");

            // Five completed requests. Several results sit outside the reference range.
            Finish(c, doctor, 2, "Routine", "Warfarin review, count only.", day(18, 9), "Haemoglobin", "8.4", "White Cell Count", "6.2");
            Finish(c, doctor, 4, "Urgent", "CLL progression check.", day(16, 10), "White Cell Count", "46", "Lymphocytes", "39");
            Finish(c, doctor, 5, "Routine", "Post-operative count.", day(14, 8), "Haemoglobin", "11.2", "Platelet Count", "90");
            Finish(c, doctor, 7, "Routine", "Macrocytosis still present.", day(12, 9), "Haemoglobin", "9.4", "Mean Cell Volume", "108");
            Finish(c, doctor, 8, "STAT", "Hydroxyurea hold. Count before the next dose.", day(9, 7.5), "Haemoglobin", "13.1", "Platelet Count", "510");

            // Three further released requests, two of them from other doctors so patient 1's graph and consents span several doctors.
            ReleasePair(c, DemoPeople.Doctor3, 1, "Shared-care haemoglobin, six-week iron check.", day(11, 9), "Haemoglobin", "11.1", "Haematocrit", "34");
            ReleasePair(c, DemoPeople.Doctor4, 1, "Family-clinic review of the blood count.", day(7, 10), "Haemoglobin", "12.4", "Platelet Count", "240");
            ReleasePair(c, "doctor6.demo@nmblab.local", 1, "Second opinion on the recovering haemoglobin.", day(4, 15), "Haemoglobin", "12.8", "White Cell Count", "5.4");

            var cancelA = Submit(c, doctor, 3, "Routine", "Ordered in error before the notes were read.", day(8, 11), "Haemoglobin", "Platelet Count");
            DoctorService(c, doctor).CancelRequest(new CancelRequestDto { RequestId = cancelA.TestRequestId, CancellationReason = "Duplicate of the request already on the bench." });
            var cancelB = Submit(c, doctor, 9, "Urgent", "Patient postponed the visit.", day(5, 12), "Haemoglobin", "Mean Cell Volume");
            DoctorService(c, doctor).CancelRequest(new CancelRequestDto { RequestId = cancelB.TestRequestId, CancellationReason = "Patient postponed the appointment." });

            // Two results waiting for this technician to verify. One has already been sent back twice.
            var verify = Submit(c, doctor, 2, "Routine", "Peer review queue for the afternoon shift.", day(1, 8), "Haemoglobin", "White Cell Count");
            Receive(c, verify, peer);
            Select(c, verify, "Haemoglobin", peer);
            var hb = Capture(c, verify, "Haemoglobin", peer, "10.2");
            Reject(c, hb, bench, "Query platelet clumps on the film - please rerun.");
            Recapture(c, hb, peer, "10.4", "Rerun. No clumps seen.");
            Reject(c, hb, bench, "QC level 2 drifted. Repeat after recalibration.");
            Recapture(c, hb, peer, "10.1", "Third run after the QC passed.");
            Select(c, verify, "White Cell Count", peer);
            Capture(c, verify, "White Cell Count", peer, "7.4");

            // Two results back with this technician for recapture. One is about to be captured for the third time.
            var recapture = Submit(c, doctor, 5, "Urgent", "Results returned by the peer reviewer.", now.AddHours(-8), "Haemoglobin", "Platelet Count");
            Receive(c, recapture, bench);
            Select(c, recapture, "Haemoglobin", bench);
            var ownHb = Capture(c, recapture, "Haemoglobin", bench, "9.0");
            Reject(c, ownHb, peer, "Value does not match the analyser printout.");
            Recapture(c, ownHb, bench, "9.2", "Read again off the printout.");
            Reject(c, ownHb, peer, "Still one decimal out. Please recapture from the stored run.");
            Select(c, recapture, "Platelet Count", bench);
            var ownPlt = Capture(c, recapture, "Platelet Count", bench, "80");
            Reject(c, ownPlt, peer, "Film shows clumping. Recollect a count from the EDTA tube.");

            // Enough captured rows in the last month for a two-page technician report and a two-page doctor report.
            for (var i = 0; i < 14; i++)
            {
                var patient = 2 + (i % 8);
                ReleasePair(c, doctor, patient, "Routine monitoring blood count.", day(20 - i, 9),
                    "Haemoglobin", (12.2 + (i % 3) * 0.4).ToString("0.0"),
                    "White Cell Count", (5.1 + i * 0.2).ToString("0.0"));
            }
        }

        private static LabTestRequest SubmitThen(Ctx c, string doctor, int patient, string urgency, string notes, DateTime when, string tech, bool select, params string[] tests)
        {
            var req = Submit(c, doctor, patient, urgency, notes, when, tests);
            Receive(c, req, tech);
            if (select)
                foreach (var test in tests) Select(c, req, test, tech);
            return req;
        }

        private static void Finish(Ctx c, string doctor, int patient, string urgency, string notes, DateTime when, params string[] testThenValue)
        {
            var tests = new string[testThenValue.Length / 2];
            for (var i = 0; i < tests.Length; i++) tests[i] = testThenValue[i * 2];
            var req = Submit(c, doctor, patient, urgency, notes, when, tests);
            Receive(c, req, DemoPeople.Tech1);
            for (var i = 0; i < tests.Length; i++)
                Run(c, req, tests[i], testThenValue[i * 2 + 1], DemoPeople.Tech1, DemoPeople.Tech2);
        }

        private static void ReleasePair(Ctx c, string doctor, int patient, string notes, DateTime when, string testA, string valueA, string testB, string valueB)
        {
            var req = Submit(c, doctor, patient, "Routine", notes, when, testA, testB);
            Receive(c, req, DemoPeople.Tech1);
            Run(c, req, testA, valueA, DemoPeople.Tech1, DemoPeople.Tech2);
            Run(c, req, testB, valueB, DemoPeople.Tech1, DemoPeople.Tech2);
            Release(c, doctor, req, notes);
        }

        // ── Spread timestamps realistically around each request's submit time ──

        private static async Task RetimeAllAsync(Ctx c)
        {
            var db = c.Db;
            var now = DateTime.Now;
            foreach (var (requestId, t0) in c.Timeline)
            {
                var req = await db.LabTestRequests
                    .Include(r => r.Samples)
                    .Include(r => r.TimelineEvents)
                    .Include(r => r.RequestItems).ThenInclude(i => i.TestType).ThenInclude(t => t.SampleType)
                    .Include(r => r.RequestItems).ThenInclude(i => i.TestResults).ThenInclude(t => t.RejectionLogs)
                    .FirstAsync(r => r.TestRequestId == requestId);

                DateTime Cap(DateTime d) => d > now ? now.AddMinutes(-1) : d;

                req.RequestDate = t0;
                var received = Cap(t0.AddMinutes(Math.Min(40, Math.Max(5, (now - t0).TotalMinutes / 4))));
                foreach (var s in req.Samples.Where(s => s.ReceivedAt.HasValue))
                    s.ReceivedAt = received;

                var last = req.Samples.Any(s => s.ReceivedAt.HasValue) ? received : t0;
                var idx = 0;
                foreach (var item in req.RequestItems.OrderBy(i => i.RequestItemId))
                {
                    var tat = item.TestType.TurnaroundTimeMinutes;
                    item.DueDate = req.Samples.Any(s => s.ReceivedAt.HasValue)
                        ? SpecimenStability.DueAt(received, item.TestType)
                        : null;
                    if (item.SelectedAt.HasValue)
                    {
                        var selected = Cap(received.AddMinutes(10 + 5 * idx++));
                        item.SelectedAt = selected;
                        var bench = Math.Min(Math.Max(10, tat * 0.5), 360);
                        foreach (var res in item.TestResults)
                        {
                            var firstCapture = Cap(selected.AddMinutes(bench));
                            var rejected = Cap(firstCapture.AddMinutes(20));
                            foreach (var log in res.RejectionLogs) log.RejectedAt = rejected;
                            res.CapturedAt = res.AttemptNumber > 1 ? Cap(rejected.AddMinutes(30)) : firstCapture;
                            if (res.ResultStatusId == StatusMapper.ResultToBeReviewed)
                                res.VerifiedAt = rejected;
                            else if (res.VerifiedAt.HasValue)
                                res.VerifiedAt = Cap(res.CapturedAt.AddMinutes(25));
                            last = new[] { last, res.CapturedAt, res.VerifiedAt ?? last }.Max();

                            if (item.CompletedAt.HasValue) item.CompletedAt = res.CapturedAt;
                            if (item.VerifiedAt.HasValue) item.VerifiedAt = res.VerifiedAt;
                        }
                        if (item.TestResults.Count == 0) last = new[] { last, selected }.Max();
                    }
                }

                if (req.CancelledAt.HasValue) { req.CancelledAt = Cap(last.AddMinutes(30)); last = req.CancelledAt.Value; }
                if (req.ReleasedAt.HasValue) { req.ReleasedAt = Cap(last.AddHours(3)); last = req.ReleasedAt.Value; }
                req.UpdatedAt = last;

                foreach (var e in req.TimelineEvents)
                {
                    e.At = e.Label switch
                    {
                        "Request submitted" => t0,
                        "Request cancelled" or "Cancelled by laboratory" => req.CancelledAt ?? last,
                        _ when e.Label.StartsWith("Patient notified") => req.ReleasedAt ?? last,
                        _ => last,
                    };
                }
            }
            await db.SaveChangesAsync();

            // Request numbers follow the (retimed) chronological order. Two passes avoid unique-index clashes.
            var ordered = await db.LabTestRequests.OrderBy(r => r.RequestDate).ToListAsync();
            foreach (var r in ordered) r.RequestNumber = "TMP" + r.TestRequestId;
            await db.SaveChangesAsync();
            for (var i = 0; i < ordered.Count; i++) ordered[i].RequestNumber = $"REQ{1001 + i:D5}";
            await db.SaveChangesAsync();

            // Published portal rows carry the latest release date for that test; unpublished ones the verification date.
            var verified = await db.LabRequestItems
                .Where(i => i.VerifiedAt != null)
                .Select(i => new { i.TestRequest.PatientUserId, i.TestType.TestName, i.TestRequest.ReleasedAt, i.VerifiedAt })
                .ToListAsync();
            var lastRelease = verified.Where(x => x.ReleasedAt != null)
                .GroupBy(x => (x.PatientUserId, x.TestName))
                .ToDictionary(g => g.Key, g => g.Max(x => x.ReleasedAt!.Value));
            var lastVerify = verified
                .GroupBy(x => (x.PatientUserId, x.TestName))
                .ToDictionary(g => g.Key, g => g.Max(x => x.VerifiedAt!.Value));
            foreach (var ptr in await db.PatientTestResults.ToListAsync())
            {
                var key = (ptr.PatientUserId, ptr.Name);
                if (ptr.IsPublished && lastRelease.TryGetValue(key, out var released))
                    ptr.ResultDateUtc = released.ToUniversalTime();
                else if (lastVerify.TryGetValue(key, out var verifiedAt))
                    ptr.ResultDateUtc = verifiedAt.ToUniversalTime();
            }

            // Care links date from the first request between doctor and patient.
            var firstRequests = await db.LabTestRequests
                .GroupBy(r => new { r.DoctorUserId, r.PatientUserId })
                .Select(g => new { g.Key.DoctorUserId, g.Key.PatientUserId, First = g.Min(r => r.RequestDate) })
                .ToListAsync();
            foreach (var care in await db.DoctorPatientCares.ToListAsync())
            {
                var f = firstRequests.FirstOrDefault(x => x.DoctorUserId == care.DoctorUserId && x.PatientUserId == care.PatientUserId);
                if (f != null) care.AssignedAtUtc = f.First.ToUniversalTime();
            }

            // Rejection notifications are dated when the result was sent back; older ones have been read.
            var rejectedAt = await db.LabRejectionLogs
                .GroupBy(l => l.TestResultId)
                .Select(g => new { g.Key, At = g.Min(l => l.RejectedAt) })
                .ToDictionaryAsync(x => x.Key, x => x.At);
            foreach (var n in await db.LabTechnicianNotifications.ToListAsync())
            {
                if (n.RelatedTestResultId is int rid && rejectedAt.TryGetValue(rid, out var at)) n.CreatedAt = at;
                n.IsRead = n.CreatedAt < now.AddDays(-2);
            }

            // The walk-in patient's account was created just before their first request.
            var walkIn = c.Users[DemoPeople.Patient(DemoPeople.NewlyRegisteredPatient)];
            var firstVisit = await db.LabTestRequests.Where(r => r.PatientUserId == walkIn.Id).MinAsync(r => r.RequestDate);
            var walkInUser = await db.Users.FirstAsync(u => u.Id == walkIn.Id);
            walkInUser.CreatedAt = firstVisit.AddMinutes(-20).ToUniversalTime();
            walkInUser.Address = "14 Ntshekisa Road, New Brighton, Gqeberha, 6200";
            var walkInProfile = await db.PatientProfiles.FirstAsync(p => p.UserId == walkIn.Id);
            walkInProfile.EmergencyContactName = "Dineo Molefe (mother)";
            walkInProfile.EmergencyContactPhone = "0714428862";

            await db.SaveChangesAsync();
        }

        // ── Results emailed to the requesting doctor once every test is verified ──

        private static async Task SeedDeliveriesAsync(Ctx c)
        {
            var db = c.Db;
            var lab = new LabTechnicianWorkflowService(db);
            var complete = await db.LabTestRequests
                .Include(r => r.DoctorUser)
                .Include(r => r.PatientUser)
                .Include(r => r.RequestItems)
                .Where(r => r.RequestStatusId == StatusMapper.RequestCompleted || r.RequestStatusId == StatusMapper.RequestReleased)
                .ToListAsync();

            foreach (var req in complete.Where(r => r.RequestItems.Count > 0 && r.RequestItems.All(i => i.VerifiedAt != null)))
            {
                var lastItem = req.RequestItems.OrderBy(i => i.VerifiedAt).Last();
                var sentAt = lastItem.VerifiedAt!.Value.AddMinutes(2);
                var lines = lab.LinesForRequest(req.RequestNumber);
                var patientName = $"{req.PatientUser.FirstName} {req.PatientUser.Surname}";
                db.LabResultDeliveries.Add(new LabResultDelivery
                {
                    TestRequestId = req.TestRequestId,
                    RequestNumber = req.RequestNumber,
                    PatientName = patientName,
                    Recipient = req.DoctorUser.Email,
                    Subject = $"Verified laboratory results - {patientName} ({req.RequestNumber})",
                    Body = $"All {lines.Count} test(s) on request {req.RequestNumber} for {patientName} " +
                           "have been captured and independently verified. The full report is attached as a PDF.",
                    AttachmentName = $"{req.RequestNumber}-results.pdf",
                    Attachment = ResultReportPdf.Build(req.RequestNumber, lines, sentAt),
                    SentAt = sentAt,
                    SentBy = lastItem.VerifiedBy ?? "Laboratory",
                    TestCount = lines.Count,
                });
            }
            await db.SaveChangesAsync();
        }

        // ── Stock orders in every status + final stock levels ────────────

        private static async Task SeedOrdersAndStockAsync(Ctx c)
        {
            var db = c.Db;
            var cons = await db.Consumables.ToDictionaryAsync(x => x.ConsumableName);
            var sup = await db.Suppliers.ToDictionaryAsync(x => x.SupplierName);
            var today = DateTime.Today;

            var finalStock = new Dictionary<string, int>
            {
                ["EDTA Vacutainer Tube 4 mL"] = 640,
                ["Sodium Citrate Tube 3.2% 2.7 mL"] = 185,
                ["ESR Westergren Tube 3.8%"] = 10,       // below reorder (50)
                ["Glass Microscope Slide"] = 950,
                ["Haematology Analyser Reagent Pack"] = 120,
                ["PT/INR Thromboplastin Reagent"] = 48,
                ["aPTT Reagent"] = 36,
                ["Fibrinogen (Clauss) Reagent"] = 16,     // within 10% of reorder (15)
                ["D-Dimer Latex Reagent"] = 3,             // below reorder (10)
                ["Factor VIII Deficient Plasma"] = 2,      // below reorder (4)
                ["Wright-Giemsa Stain"] = 21,              // within 10% of reorder (20)
                ["New Methylene Blue Stain"] = 18,
                ["Bone Marrow Aspiration Needle"] = 4,     // below reorder (5)
                ["Ivy Bleeding Time Device"] = 0,           // below reorder (10)
                ["Capillary Blood Collection Tube"] = 8,   // below reorder (40)
                ["Transfer Pipette 3 mL"] = 12,            // below reorder (80)
                ["Safety Lancet"] = 20,                    // below reorder (100)
                ["Haematology Control Blood"] = 2,         // below reorder (12)
                ["Microscope Cover Slip"] = 30,            // below reorder (150)
                ["Alcohol Swab"] = 40,                     // below reorder (200)
            };
            foreach (var (name, qty) in finalStock) cons[name].QuantityOnHand = qty;

            OrderItem Line(string name, int qty, string status, DateTime? received = null, DateTime? cancelled = null, string? reason = null) =>
                new() { ConsumableId = cons[name].Id, QuantityOrdered = qty, Status = status, DateReceived = received, DateCancelled = cancelled, CancellationReason = reason };

            Order O(int daysAgo, int seq, string supplier, string status, params OrderItem[] items)
            {
                var o = new Order
                {
                    OrderNumber = $"ORD-{today.AddDays(-daysAgo):yyyyMMdd}-{seq}",
                    SupplierId = sup[supplier].Id,
                    OrderDate = today.AddDays(-daysAgo),
                    Status = status,
                };
                foreach (var i in items) o.Items.Add(i);
                return o;
            }

            var complete1 = O(150, 1001, "LabServ Distributors", "Complete", Line("Ivy Bleeding Time Device", 50, "Received", today.AddDays(-146)));
            complete1.DateCompleted = today.AddDays(-146);
            var complete2 = O(85, 1002, "Bay Medical Supplies CC", "Complete",
                Line("EDTA Vacutainer Tube 4 mL", 1000, "Received", today.AddDays(-80)),
                Line("Sodium Citrate Tube 3.2% 2.7 mL", 300, "Received", today.AddDays(-80)));
            complete2.DateCompleted = today.AddDays(-80);
            var complete3 = O(60, 1003, "Sysmex Diagnostics SA", "Complete",
                Line("Haematology Analyser Reagent Pack", 60, "Received", today.AddDays(-55)),
                Line("PT/INR Thromboplastin Reagent", 30, "Received", today.AddDays(-55)));
            complete3.DateCompleted = today.AddDays(-55);
            var complete4 = O(20, 1004, "MediStain Africa", "Complete",
                Line("Wright-Giemsa Stain", 30, "Received", today.AddDays(-15)),
                Line("New Methylene Blue Stain", 10, "Received", today.AddDays(-15)));
            complete4.DateCompleted = today.AddDays(-15);

            var cancelled1 = O(12, 1005, "MediStain Africa", "Cancelled",
                Line("Bone Marrow Aspiration Needle", 10, "Cancelled", cancelled: today.AddDays(-9), reason: "Supplier out of stock"));
            cancelled1.DateCancelled = today.AddDays(-9);
            cancelled1.CancellationReason = "Supplier out of stock for six weeks - reordering from an alternative supplier.";
            var cancelled2 = O(9, 1006, "Sysmex Diagnostics SA", "Cancelled",
                Line("Factor VIII Deficient Plasma", 5, "Cancelled", cancelled: today.AddDays(-8), reason: "Duplicate order"));
            cancelled2.DateCancelled = today.AddDays(-8);
            cancelled2.CancellationReason = "Duplicate order raised in error.";

            var partial1 = O(6, 1007, "Bay Medical Supplies CC", "Partially complete",
                Line("EDTA Vacutainer Tube 4 mL", 500, "Received", today.AddDays(-2)),
                Line("Glass Microscope Slide", 1000, "Ordered"));
            var partial2 = O(3, 1008, "Sysmex Diagnostics SA", "Partially complete",
                Line("aPTT Reagent", 20, "Received", today.AddDays(-1)),
                Line("Fibrinogen (Clauss) Reagent", 10, "Ordered"));
            var open1 = O(1, 1009, "Sysmex Diagnostics SA", "Ordered",
                Line("D-Dimer Latex Reagent", 20, "Ordered"),
                Line("Factor VIII Deficient Plasma", 5, "Ordered"));
            var open2 = O(0, 1010, "Bay Medical Supplies CC", "Ordered",
                Line("ESR Westergren Tube 3.8%", 200, "Ordered"));
            var open3 = O(0, 1011, "Nelson Mandela Bay Scientific", "Ordered",
                Line("Safety Lancet", 500, "Ordered"),
                Line("Alcohol Swab", 1000, "Ordered"));

            db.Orders.AddRange(complete1, complete2, complete3, complete4, cancelled1, cancelled2, partial1, partial2, open1, open2, open3);

            await db.SaveChangesAsync();
        }

        // ── Result consents: patient controls which doctor sees which result ──

        private static async Task SeedConsentsAsync(Ctx c)
        {
            var db = c.Db;
            int Doc(string email) => U(c, email).Id;
            int Pat(int n) => U(c, DemoPeople.Patient(n)).Id;
            var published = await db.PatientTestResults.Where(p => p.IsPublished).ToListAsync();

            void Grant(int patient, string doctorEmail, Func<PatientTestResult, bool>? filter = null)
            {
                var pid = Pat(patient);
                var doctorId = Doc(doctorEmail);
                foreach (var r in published.Where(p => p.PatientUserId == pid && (filter == null || filter(p))))
                {
                    var already = db.ResultConsents.Local.Any(x =>
                        x.PatientUserId == pid && x.DoctorUserId == doctorId && x.ResultId == r.Id);
                    if (already) continue;
                    db.ResultConsents.Add(new ResultConsent
                    {
                        PatientUserId = pid,
                        DoctorUserId = doctorId,
                        ResultId = r.Id,
                        GrantedAtUtc = r.ResultDateUtc.AddHours(2)
                    });
                }
            }

            Grant(1, DemoPeople.Doctor1);
            Grant(1, DemoPeople.Doctor2, p => p.Name == "Haemoglobin");
            Grant(1, DemoPeople.Doctor3);
            Grant(1, DemoPeople.Doctor4);
            Grant(2, DemoPeople.Doctor1);
            Grant(3, DemoPeople.Doctor2);
            Grant(4, DemoPeople.Doctor1);
            Grant(5, DemoPeople.Doctor1);
            Grant(6, DemoPeople.Doctor4);
            Grant(7, DemoPeople.Doctor3);
            Grant(8, DemoPeople.Doctor1);
            Grant(9, DemoPeople.Doctor2);
            Grant(10, DemoPeople.Doctor1);
            Grant(10, DemoPeople.Doctor3);
            Grant(11, DemoPeople.Doctor3);

            var now = DateTime.UtcNow;
            ConsentAccessRequest Ask(string doctorEmail, int patient, int minutesAgo, string status, string message) => new()
            {
                DoctorUserId = Doc(doctorEmail),
                PatientUserId = Pat(patient),
                RequestedAtUtc = now.AddMinutes(-minutesAgo),
                Message = message,
                Status = status,
            };
            db.ConsentAccessRequests.AddRange(
                Ask(DemoPeople.Doctor2, 5, 30, "Pending", "Pre-operative assessment - please share your recent coagulation results."),
                Ask(DemoPeople.Doctor1, 9, 60 * 20, "Pending", "Haematology referral from Dr Naidoo - please share your blood count results."),
                Ask(DemoPeople.Doctor2, 2, 60 * 24 * 5, "Declined", "Second opinion on anticoagulation."),
                Ask(DemoPeople.Doctor3, 10, 60 * 24 * 125, "Granted", "Shared care with haematology - please share your marrow results."),
                Ask(DemoPeople.Doctor4, 6, 60 * 24 * 39, "Granted", "Ward team needs your platelet counts."),
                Ask(DemoPeople.Doctor3, 8, 60 * 24 * 30, "Cancelled", "Pre-operative review (surgery postponed)."));
            await db.SaveChangesAsync();
        }

        // ── Account history: password resets, sign-ins and backdated audit rows ──

        private static async Task SeedAccountHistoryAsync(Ctx c)
        {
            var db = c.Db;
            var now = DateTime.UtcNow;

            PasswordResetToken Token(string email, int daysAgo, bool used) => new()
            {
                UserId = U(c, email).Id,
                TokenHash = SecureTokenGenerator.Hash(Guid.NewGuid().ToString("N")),
                CreatedAt = now.AddDays(-daysAgo),
                ExpiresAt = now.AddDays(-daysAgo).AddHours(1),
                IsUsed = used,
            };
            db.PasswordResetTokens.AddRange(
                Token(DemoPeople.Patient(7), 30, used: true),
                Token(DemoPeople.Doctor3, 60, used: true),
                Token(DemoPeople.Tech4, 3, used: false));
            await db.SaveChangesAsync();

            var users = await db.Users.Where(u => u.Role != UserRole.Admin).ToListAsync();
            foreach (var u in users.Where(u => u.Email == DemoPeople.Patient(7) || u.Email == DemoPeople.Doctor3))
                u.LastPasswordChangeAt = now.AddDays(u.Email == DemoPeople.Doctor3 ? -60 : -30).AddMinutes(12);

            var createAudits = await db.AuditEntries.Where(a => a.Description == "Create User").ToListAsync();
            foreach (var a in createAudits)
            {
                var u = users.FirstOrDefault(x => x.Email == a.Actor);
                if (u != null) a.OccurredAtUtc = u.CreatedAt;
            }

            // A few weeks of sign-ins from the lab and practice networks.
            var rng = new Random(20260929);
            foreach (var u in users.Where(u => !u.MustChangePassword))
            {
                var days = u.Role == UserRole.Patient ? 3 : 12;
                for (var i = 0; i < days; i++)
                {
                    var at = now.Date.AddDays(-rng.Next(1, 30)).AddHours(7 + rng.Next(0, 10)).AddMinutes(rng.Next(0, 60));
                    var ip = u.Role == UserRole.Patient ? $"105.{rng.Next(224, 250)}.{rng.Next(1, 255)}.{rng.Next(1, 255)}" : $"10.20.{rng.Next(1, 9)}.{rng.Next(10, 250)}";
                    db.AuditEntries.Add(new AuditEntry { OccurredAtUtc = at, UserId = u.Id, Actor = u.Email, Role = u.Role.ToString(), Action = "Login", Description = "User logged in", IpAddress = ip });
                    db.AuditEntries.Add(new AuditEntry { OccurredAtUtc = at.AddMinutes(rng.Next(8, 90)), UserId = u.Id, Actor = u.Email, Role = u.Role.ToString(), Action = "Logout", Description = "User logged out", IpAddress = ip });
                }
            }
            await db.SaveChangesAsync();
        }

        private static async Task RetireAccountsAsync(Ctx c)
        {
            foreach (var email in DemoPeople.Retired)
            {
                var user = await c.Db.Users.FirstAsync(u => u.Email == email);
                user.IsActive = false;
            }
            await c.Db.SaveChangesAsync();
        }
    }
}
