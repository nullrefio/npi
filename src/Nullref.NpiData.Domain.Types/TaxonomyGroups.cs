namespace Nullref.NpiData.Domain.Types;

/// <summary>
/// The checked-in grouping of NUCC taxonomies into the coarse fields the area supply figures use (plan W7.2). A taxonomy belongs to a
/// group by its NUCC <c>Classification</c> and <c>Specialization</c>; an entry with specialization <see cref="AnySpecialization"/> covers all of the
/// classification's specializations, one with <c>null</c> only the base code (empty specialization). A more specific entry wins. A taxonomy
/// that matches nothing is in no group and is not counted in any supply figure. Hand maintained: review it when NUCC publishes a new version.
/// </summary>
public static class TaxonomyGroups
{
    public const string AnySpecialization = "*";

    public const string PrimaryCare = "Primary care";
    public const string Psychiatry = "Psychiatry & mental health";
    public const string NursePractitioners = "Nurse practitioners";
    public const string PhysicianAssistants = "Physician assistants";
    public const string RehabilitationTherapy = "Physical & occupational therapy";
    public const string Dentistry = "Dentistry";
    public const string Pharmacy = "Pharmacy";
    public const string ObstetricsGynecology = "Obstetrics & gynecology";
    public const string EmergencyMedicine = "Emergency medicine";
    public const string Anesthesia = "Anesthesia";
    public const string Surgery = "Surgery";
    public const string RegisteredNurses = "Registered nurses";

    public sealed record Entry(string Classification, string? Specialization, string Group);

    public static IReadOnlyList<Entry> Entries { get; } =
    [
        new("Family Medicine", null, PrimaryCare),
        new("General Practice", null, PrimaryCare),
        new("Internal Medicine", null, PrimaryCare),
        new("Pediatrics", null, PrimaryCare),
        new("Psychiatry & Neurology", "Psychiatry", Psychiatry),
        new("Psychiatry & Neurology", "Child & Adolescent Psychiatry", Psychiatry),
        new("Psychiatry & Neurology", "Addiction Psychiatry", Psychiatry),
        new("Psychiatry & Neurology", "Geriatric Psychiatry", Psychiatry),
        new("Psychologist", AnySpecialization, Psychiatry),
        new("Counselor", AnySpecialization, Psychiatry),
        new("Marriage & Family Therapist", AnySpecialization, Psychiatry),
        new("Social Worker", "Clinical", Psychiatry),
        new("Nurse Practitioner", AnySpecialization, NursePractitioners),
        new("Physician Assistant", AnySpecialization, PhysicianAssistants),
        new("Physical Therapist", AnySpecialization, RehabilitationTherapy),
        new("Occupational Therapist", AnySpecialization, RehabilitationTherapy),
        new("Dentist", AnySpecialization, Dentistry),
        new("Pharmacist", AnySpecialization, Pharmacy),
        new("Obstetrics & Gynecology", null, ObstetricsGynecology),
        new("Emergency Medicine", null, EmergencyMedicine),
        new("Anesthesiology", null, Anesthesia),
        new("Nurse Anesthetist, Certified Registered", AnySpecialization, Anesthesia),
        new("Surgery", null, Surgery),
        new("Orthopaedic Surgery", null, Surgery),
        new("Registered Nurse", null, RegisteredNurses),
    ];

    /// <summary>Every group name, in display order.</summary>
    public static IReadOnlyList<string> All { get; } =
    [
        PrimaryCare, Psychiatry, NursePractitioners, PhysicianAssistants, RehabilitationTherapy, Dentistry, Pharmacy,
        ObstetricsGynecology, EmergencyMedicine, Anesthesia, Surgery, RegisteredNurses,
    ];

    /// <summary>The group of a taxonomy, or null when it is in none.</summary>
    public static string? Find(string? classification, string? specialization)
    {
        if (string.IsNullOrWhiteSpace(classification))
        {
            return null;
        }

        var spec = string.IsNullOrWhiteSpace(specialization) ? null : specialization.Trim();
        var cls = classification.Trim();
        var exact = Entries.FirstOrDefault(x => x.Specialization != AnySpecialization
            && string.Equals(x.Classification, cls, StringComparison.OrdinalIgnoreCase)
            && string.Equals(x.Specialization, spec, StringComparison.OrdinalIgnoreCase));
        if (exact is not null)
        {
            return exact.Group;
        }

        return Entries.FirstOrDefault(x => x.Specialization == AnySpecialization
            && string.Equals(x.Classification, cls, StringComparison.OrdinalIgnoreCase))?.Group;
    }
}
