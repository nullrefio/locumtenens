namespace Nullref.LocumTenens.Infrastructure;

/// <summary>
/// Which BLS occupation (SOC code) a posting's credential and specialty is paid as, or null where none fits.
/// </summary>
/// <remarks>
/// <para>
/// One definition for everything that needs it: the demo seeder (which scales seeded pay by the occupation's state wage
/// ratio) and the market data service (which shows the occupation's staff wage beside the advertised range). It lives
/// here, with no dependency on either, so the two cannot drift. <c>MarketProfessionMap</c> in <c>Services.Core</c>
/// exposes it next to the HRSA profession mapping, and a coverage test lists every specialty that has no occupation.
/// </para>
/// <para>
/// A physician specialty maps to its own occupation where the BLS has one (anesthesiologists, emergency, family,
/// internal medicine, OB-GYN, pediatrics, psychiatry, radiology, ophthalmology, orthopedics, cardiology, neurology),
/// to "Surgeons, All Other" (29-1249) for the other surgical specialties, and otherwise to "Physicians, All Other"
/// (29-1229). Matching is by slug, so a loose match is visible here and nowhere else. A credential with no
/// matching occupation (behavior analysts, medical physicists, dosimetrists, anesthesiologist assistants, counselors)
/// returns null: no panel, never a guess.
/// </para>
/// </remarks>
public static class OccupationMap
{
    /// <summary>"Healthcare Practitioners and Technical Occupations", the fallback for a wage the BLS does not publish for a state.</summary>
    public const string AllHealthcarePractitioners = "29-0000";

    public const string AnesthesiologistsSoc = "29-1211";
    public const string PhysiciansAllOtherSoc = "29-1229";
    public const string SurgeonsAllOtherSoc = "29-1249";

    /// <summary>Every SOC code this map can return. The build script must carry a wage row for each, and a test checks that it does.</summary>
    public static readonly IReadOnlyList<string> AllSocCodes =
    [
        "29-1211", "29-1212", "29-1214", "29-1215", "29-1216", "29-1217", "29-1218", "29-1221", "29-1223", "29-1224",
        "29-1241", "29-1242", "29-1249", "29-1229",
        "29-1151", "29-1161", "29-1171", "29-1071", "29-1141", "19-3033", "21-1022", "29-1181", "29-1021", "29-1081",
    ];

    public static string? SocFor(string? disciplineCode, string? specialtySlug)
    {
        if (string.IsNullOrWhiteSpace(disciplineCode)) return null;

        return disciplineCode switch
        {
            "Physician" => PhysicianSoc(specialtySlug),
            "PA" => "29-1071",
            "NP" or "DNP" => "29-1171",
            "CRNA" or "DNAP" => "29-1151",
            "CNM" => "29-1161",
            "RN" => "29-1141",
            "PsyD" or "PhD" => "19-3033",
            "LCSW" or "LMSW" => "21-1022",
            "AuD" => "29-1181",
            "DDS" or "DMD" => "29-1021",
            "DPM" => "29-1081",
            _ => null,
        };
    }

    private static readonly HashSet<string> Pediatrics =
    [
        "pediatrics", "pediatric-hospitalist", "child-abuse-pediatrics", "developmental-behavioral-pediatrics",
        "adolescent-medicine", "neonatal-perinatal-medicine", "sports-medicine-pediatric", "pediatric-allergy",
        "pediatric-cardiology", "pediatric-critical-care-medicine", "pediatric-dermatology", "pediatric-endocrinology",
        "pediatric-gastroenterology", "pediatric-hematology-oncology", "pediatric-infectious-disease", "pediatric-nephrology",
        "pediatric-pulmonology", "pediatric-rheumatology", "pediatric-rehabilitation-medicine", "pediatric-medical-toxicology",
        "pediatric-clinical-and-lab-immunology", "pediatric-transplant-hepatology",
    ];

    private static readonly HashSet<string> InternalMedicine =
        ["internal-medicine", "hospitalist", "geriatric-medicine-im", "sports-medicine-im", "im-pediatrics", "internal-medicine-critical-care-medicine"];

    private static readonly HashSet<string> FamilyMedicine = ["family-practice", "general-practice", "geriatric-medicine-fp", "sports-medicine-fp"];

    private static readonly HashSet<string> Cardiology =
    [
        "cardiovascular-diseases", "interventional-cardiology", "cardiac-electrophysiology", "advanced-heart-failure-and-transplant-cardiology",
        "adult-congenital-heart-disease", "nuclear-cardiology",
    ];

    private static readonly HashSet<string> Neurology =
    [
        "neurology", "vascular-neurology", "neuromuscular-medicine", "epilepsy", "clinical-neurophysiology", "neurocritical-care",
        "neurodevelopmental-disabilities", "interventional-neurology", "brain-injury-medicine", "child-neurology",
    ];

    private static readonly HashSet<string> Ophthalmology =
        ["glaucoma", "uveitis", "vitreoretinal", "anterior-segment", "oculoplastic", "medical-retina"];

    private static readonly HashSet<string> OtherSurgery =
        ["urology", "otolaryngology", "otology", "otology-neurotology", "pediatric-otolaryngology", "trauma", "proctology", "trauma-surgery", "pediatric-urology"];

    private static string PhysicianSoc(string? slug)
    {
        if (string.IsNullOrWhiteSpace(slug)) return PhysiciansAllOtherSoc;

        if (slug.Contains("anesthesiology")) return AnesthesiologistsSoc;
        if (slug is "emergency-medicine" or "pediatric-emergency-medicine" or "sports-medicine-em" or "emergency-medical-services") return "29-1214";
        if (FamilyMedicine.Contains(slug)) return "29-1215";
        if (InternalMedicine.Contains(slug)) return "29-1216";
        if (slug.Contains("obstetric") || slug.Contains("gynecolog") || slug is "maternal-and-fetal-medicine" or "reproductive-endocrinology"
            or "complex-family-planning" or "female-pelvic-medicine-and-reconstructive-surgery") return "29-1218";
        if (Pediatrics.Contains(slug)) return "29-1221";
        if (slug.Contains("psychiatry") || slug is "clinical-psychopharmacology" or "addiction-medicine") return "29-1223";
        if (slug.Contains("radiolog") || slug is "women-s-imaging" or "nuclear-medicine") return "29-1224";
        if (slug is not "pediatric-ophthalmology" && (slug.Contains("ophthalm") || Ophthalmology.Contains(slug))) return "29-1241";
        if (slug is not "pediatric-orthopedics" && (slug.Contains("orthop") || slug is "spine-surgery" or "foot-and-ankle-orthopedics")) return "29-1242";
        if (Cardiology.Contains(slug)) return "29-1212";
        if (Neurology.Contains(slug)) return "29-1217";
        if (slug.Contains("surgery") || OtherSurgery.Contains(slug)) return SurgeonsAllOtherSoc;
        return PhysiciansAllOtherSoc;
    }
}
