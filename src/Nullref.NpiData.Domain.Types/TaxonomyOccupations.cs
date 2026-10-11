namespace Nullref.NpiData.Domain.Types;

/// <summary>
/// The checked-in map from a NUCC classification to the BLS standard occupational classification (SOC) code its wages are published under
/// (plan W7.3). Only occupations in SOC major groups 29 and 31 that clearly correspond to one NUCC classification are listed; everything else
/// has no wage line. For physicians the base specialty is used. Hand maintained: review it when BLS revises the SOC.
/// </summary>
public static class TaxonomyOccupations
{
    public sealed record Occupation(string Classification, string? Specialization, string SocCode, string Title);

    public static IReadOnlyList<Occupation> All { get; } =
    [
        new("Anesthesiology", "*", "29-1211", "Anesthesiologists"),
        new("Dermatology", "*", "29-1213", "Dermatologists"),
        new("Emergency Medicine", "*", "29-1214", "Emergency Medicine Physicians"),
        new("Family Medicine", null, "29-1215", "Family Medicine Physicians"),
        new("Internal Medicine", null, "29-1216", "General Internal Medicine Physicians"),
        new("Obstetrics & Gynecology", "*", "29-1218", "Obstetricians and Gynecologists"),
        new("Internal Medicine", "Cardiovascular Disease", "29-1212", "Cardiologists"),
        new("Pediatrics", null, "29-1221", "Pediatricians, General"),
        new("Pathology", "*", "29-1222", "Physicians, Pathologists"),
        new("Psychiatry & Neurology", "Psychiatry", "29-1223", "Psychiatrists"),
        new("Psychiatry & Neurology", "Neurology", "29-1217", "Neurologists"),
        new("Radiology", "*", "29-1224", "Radiologists"),
        new("Ophthalmology", "*", "29-1241", "Ophthalmologists, Except Pediatric"),
        new("Orthopaedic Surgery", "*", "29-1242", "Orthopedic Surgeons, Except Pediatric"),
        new("Surgery", null, "29-1249", "Surgeons, All Other"),
        new("General Practice", null, "29-1229", "Physicians, All Other"),
        new("Physician Assistant", "*", "29-1071", "Physician Assistants"),
        new("Nurse Practitioner", "*", "29-1171", "Nurse Practitioners"),
        new("Nurse Anesthetist, Certified Registered", "*", "29-1151", "Nurse Anesthetists"),
        new("Advanced Practice Midwife", "*", "29-1161", "Nurse Midwives"),
        new("Registered Nurse", "*", "29-1141", "Registered Nurses"),
        new("Licensed Practical Nurse", "*", "29-2061", "Licensed Practical and Licensed Vocational Nurses"),
        new("Licensed Vocational Nurse", "*", "29-2061", "Licensed Practical and Licensed Vocational Nurses"),
        new("Physical Therapist", "*", "29-1123", "Physical Therapists"),
        new("Physical Therapy Assistant", "*", "31-2021", "Physical Therapist Assistants"),
        new("Occupational Therapist", "*", "29-1122", "Occupational Therapists"),
        new("Occupational Therapy Assistant", "*", "31-2011", "Occupational Therapy Assistants"),
        new("Speech-Language Pathologist", "*", "29-1127", "Speech-Language Pathologists"),
        new("Audiologist", "*", "29-1181", "Audiologists"),
        new("Respiratory Therapist, Registered", "*", "29-1126", "Respiratory Therapists"),
        new("Respiratory Therapist, Certified", "*", "29-1126", "Respiratory Therapists"),
        new("Dentist", "*", "29-1021", "Dentists, General"),
        new("Dental Hygienist", "*", "29-1292", "Dental Hygienists"),
        new("Pharmacist", "*", "29-1051", "Pharmacists"),
        new("Optometrist", "*", "29-1041", "Optometrists"),
        new("Podiatrist", "*", "29-1081", "Podiatrists"),
        new("Chiropractor", "*", "29-1011", "Chiropractors"),
        new("Dietitian, Registered", "*", "29-1031", "Dietitians and Nutritionists"),
        new("Radiologic Technologist", "*", "29-2034", "Radiologic Technologists and Technicians"),
    ];

    /// <summary>The occupation a NUCC classification is published under, or null when it has none.</summary>
    public static Occupation? Find(string? classification, string? specialization = null)
    {
        if (string.IsNullOrWhiteSpace(classification))
        {
            return null;
        }

        var cls = classification.Trim();
        var spec = string.IsNullOrWhiteSpace(specialization) ? null : specialization.Trim();
        var sameClass = All.Where(x => string.Equals(x.Classification, cls, StringComparison.OrdinalIgnoreCase)).ToList();
        return sameClass.FirstOrDefault(x => x.Specialization != "*" && string.Equals(x.Specialization, spec, StringComparison.OrdinalIgnoreCase))
            ?? sameClass.FirstOrDefault(x => x.Specialization == "*");
    }
}
