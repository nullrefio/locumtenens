namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketIntel.Utilities;

/// <summary>
/// Which NPI-registry specialty each LocumTenens specialty is measured against. Only specialties
/// whose names line up one-to-one with a registry specialty are listed; everything else has no
/// brief rather than a guessed one. A <c>Specialty</c> row carries no taxonomy code, so the link
/// lives here, in code, where a wrong pairing shows up in review and in a test.
/// </summary>
/// <remarks>
/// Source: <c>docs/npi-specialty-map.draft.csv</c> (status <c>mapped</c>). The 105 "probable" rows were
/// read on 2026-11-01: 95 were mapped (each checked against the live registry's specialty list and
/// answered by <c>market/{slug}</c>), seven were rejected as the wrong thing, and the rest are on hold
/// because two registry specialties fit (see the CSV's <c>review_note</c>). Diseases of overlapping
/// specialties are not summed; where two registry rows fit, the posting has no brief. <c>general-surgery</c>
/// maps to the registry's broad <c>surgery</c> group, so its supply figure is every surgeon, not
/// only general surgeons; treat it as the loosest pairing on this list.
/// </remarks>
public static class NpiSpecialtyMap
{
    private static readonly Dictionary<string, string> Map = new(StringComparer.OrdinalIgnoreCase)
    {
        ["anesthesiology"] = "anesthesiology",
        ["anesthesiology-critical-care-medicine"] = "anesthesiology-critical-care-medicine",
        ["cardiovascular-diseases"] = "internal-medicine-cardiovascular-disease",
        ["colon-and-rectal-surgery"] = "colon-and-rectal-surgery",
        ["dermatology"] = "dermatology",
        ["diagnostic-radiology"] = "radiology-diagnostic-radiology",
        ["emergency-medicine"] = "emergency-medicine",
        ["family-practice"] = "family-medicine",
        ["general-practice"] = "general-practice",
        ["general-surgery"] = "surgery",
        ["hospitalist"] = "hospitalist",
        ["internal-medicine"] = "internal-medicine",
        ["internal-medicine-critical-care-medicine"] = "internal-medicine-critical-care-medicine",
        ["neurological-surgery"] = "neurological-surgery",
        ["neurology"] = "psychiatry-and-neurology-neurology",
        ["nuclear-medicine"] = "nuclear-medicine",
        ["obstetrics-and-gynecology"] = "obstetrics-and-gynecology",
        ["ophthalmology"] = "ophthalmology",
        ["oral-and-maxillofacial-surgery"] = "oral-and-maxillofacial-surgery",
        ["orthopedic-surgery"] = "orthopaedic-surgery",
        ["otolaryngology"] = "otolaryngology",
        ["pediatrics"] = "pediatrics",
        ["physical-medicine-and-rehabilitation"] = "physical-medicine-and-rehabilitation",
        ["plastic-surgery"] = "plastic-surgery",
        ["psychiatry"] = "psychiatry-and-neurology-psychiatry",
        ["radiology"] = "radiology-diagnostic-radiology",
        ["transplant-surgery"] = "transplant-surgery",
        ["urology"] = "urology",

        // Reviewed 2026-11-01 against the live registry: the name lines up one-to-one and market/{slug} answers.
        ["adult-congenital-heart-disease"] = "internal-medicine-adult-congenital-heart-disease",
        ["advanced-heart-failure-and-transplant-cardiology"] = "internal-medicine-advanced-heart-failure-and-transplant-cardiology",
        ["aerospace-medicine"] = "preventive-medicine-aerospace-medicine",
        ["allergy"] = "allergy-and-immunology",
        ["allergy-immunology"] = "allergy-and-immunology",
        ["anatomic-clinical-pathology"] = "pathology-anatomic-pathology-and-clinical-pathology",
        ["anatomic-pathology"] = "pathology-anatomic-pathology",
        ["cardiac-electrophysiology"] = "internal-medicine-clinical-cardiac-electrophysiology",
        ["cardiothoracic-surgery"] = "thoracic-surgery-cardiothoracic-vascular-surgery",
        ["chemical-pathology"] = "pathology-chemical-pathology",
        ["child-abuse-pediatrics"] = "pediatrics-child-abuse-pediatrics",
        ["child-and-adolescent-psychiatry"] = "psychiatry-and-neurology-child-and-adolescent-psychiatry",
        ["clinical-biochemical-genetics"] = "medical-genetics-clinical-biochemical-genetics",
        ["clinical-cytogenetics"] = "medical-genetics-clinical-cytogenetics",
        ["clinical-genetics"] = "medical-genetics-clinical-genetics-m-d",
        ["clinical-molecular-genetics"] = "medical-genetics-clinical-molecular-genetics",
        ["clinical-neurophysiology"] = "psychiatry-and-neurology-clinical-neurophysiology",
        ["clinical-pathology"] = "pathology-clinical-pathology",
        ["complex-family-planning"] = "obstetrics-and-gynecology-complex-family-planning",
        ["critical-care-medicine"] = "internal-medicine-critical-care-medicine",
        ["cytopathology"] = "pathology-cytopathology",
        ["developmental-behavioral-pediatrics"] = "pediatrics-developmental-behavioral-pediatrics",
        ["diabetes"] = "internal-medicine-endocrinology-diabetes-and-metabolism",
        ["emergency-medical-services"] = "emergency-medicine-emergency-medical-services",
        ["endocrinology"] = "internal-medicine-endocrinology-diabetes-and-metabolism",
        ["endodontics"] = "dentist-endodontics",
        ["epilepsy"] = "psychiatry-and-neurology-epilepsy",
        ["forensic-pathology"] = "pathology-forensic-pathology",
        ["forensic-psychiatry"] = "psychiatry-and-neurology-forensic-psychiatry",
        ["gastroenterology"] = "internal-medicine-gastroenterology",
        ["geriatric-psychiatry"] = "psychiatry-and-neurology-geriatric-psychiatry",
        ["glaucoma"] = "ophthalmology-glaucoma-specialist",
        ["hematology"] = "internal-medicine-hematology",
        ["hematology-oncology"] = "internal-medicine-hematology-and-oncology",
        ["hepatology"] = "internal-medicine-hepatology",
        ["infectious-disease"] = "internal-medicine-infectious-disease",
        ["interventional-cardiology"] = "internal-medicine-interventional-cardiology",
        ["maternal-and-fetal-medicine"] = "obstetrics-and-gynecology-maternal-and-fetal-medicine",
        ["medical-microbiology"] = "pathology-medical-microbiology",
        ["medical-oncology"] = "internal-medicine-medical-oncology",
        ["molecular-genetic-pathology"] = "pathology-molecular-genetic-pathology",
        ["neonatal-perinatal-medicine"] = "pediatrics-neonatal-perinatal-medicine",
        ["nephrology"] = "internal-medicine-nephrology",
        ["neuro-ophthalmology"] = "ophthalmology-neuro-ophthalmology",
        ["neurocritical-care"] = "psychiatry-and-neurology-neurocritical-care",
        ["neurodevelopmental-disabilities"] = "psychiatry-and-neurology-neurodevelopmental-disabilities",
        ["neuropathology"] = "pathology-neuropathology",
        ["neuroradiology"] = "radiology-neuroradiology",
        ["nuclear-cardiology"] = "nuclear-medicine-nuclear-cardiology",
        ["nuclear-radiology"] = "radiology-nuclear-radiology",
        ["obstetric-critical-care-medicine"] = "obstetrics-and-gynecology-critical-care-medicine",
        ["orthodontics"] = "dentist-orthodontics-and-dentofacial-orthopedics",
        ["otology"] = "otolaryngology-otology-and-neurotology",
        ["otology-neurotology"] = "otolaryngology-otology-and-neurotology",
        ["pediatric-allergy"] = "pediatrics-pediatric-allergy-immunology",
        ["pediatric-anesthesiology"] = "anesthesiology-pediatric-anesthesiology",
        ["pediatric-cardiology"] = "pediatrics-pediatric-cardiology",
        ["pediatric-critical-care-medicine"] = "pediatrics-pediatric-critical-care-medicine",
        ["pediatric-dentistry"] = "dentist-pediatric-dentistry",
        ["pediatric-dermatology"] = "dermatology-pediatric-dermatology",
        ["pediatric-endocrinology"] = "pediatrics-pediatric-endocrinology",
        ["pediatric-gastroenterology"] = "pediatrics-pediatric-gastroenterology",
        ["pediatric-hematology-oncology"] = "pediatrics-pediatric-hematology-oncology",
        ["pediatric-infectious-disease"] = "pediatrics-pediatric-infectious-diseases",
        ["pediatric-medical-toxicology"] = "pediatrics-medical-toxicology",
        ["pediatric-nephrology"] = "pediatrics-pediatric-nephrology",
        ["pediatric-ophthalmology"] = "ophthalmology-pediatric-ophthalmology-and-strabismus-specialist",
        ["pediatric-otolaryngology"] = "otolaryngology-pediatric-otolaryngology",
        ["pediatric-pathology"] = "pathology-pediatric-pathology",
        ["pediatric-pulmonology"] = "pediatrics-pediatric-pulmonology",
        ["pediatric-radiology"] = "radiology-pediatric-radiology",
        ["pediatric-rehabilitation-medicine"] = "physical-medicine-and-rehabilitation-pediatric-rehabilitation-medicine",
        ["pediatric-rheumatology"] = "pediatrics-pediatric-rheumatology",
        ["pediatric-surgery"] = "surgery-pediatric-surgery",
        ["pediatric-transplant-hepatology"] = "pediatrics-pediatric-transplant-hepatology",
        ["pediatric-urology"] = "urology-pediatric-urology",
        ["periodontics"] = "dentist-periodontics",
        ["plastic-surgery-within-head-and-neck"] = "otolaryngology-plastic-surgery-within-the-head-and-neck",
        ["prosthodontics"] = "dentist-prosthodontics",
        ["pulmonary-disease"] = "internal-medicine-pulmonary-disease",
        ["radiation-oncology"] = "radiology-radiation-oncology",
        ["reproductive-endocrinology"] = "obstetrics-and-gynecology-reproductive-endocrinology",
        ["rheumatology"] = "internal-medicine-rheumatology",
        ["spinal-cord-injury"] = "physical-medicine-and-rehabilitation-spinal-cord-injury-medicine",
        ["sports-medicine-pediatric"] = "pediatrics-sports-medicine",
        ["surgical-critical-care"] = "surgery-surgical-critical-care",
        ["surgical-oncology"] = "surgery-surgical-oncology",
        ["thoracic-surgery"] = "thoracic-surgery-cardiothoracic-vascular-surgery",
        ["transplant-hepatology"] = "internal-medicine-transplant-hepatology",
        ["trauma-surgery"] = "surgery-trauma-surgery",
        ["urogynecology"] = "obstetrics-and-gynecology-urogynecology-and-reconstructive-pelvic-surgery",
        ["uveitis"] = "ophthalmology-uveitis-and-ocular-inflammatory-disease",
        ["vascular-interventional-radiology"] = "radiology-vascular-and-interventional-radiology",
        ["vascular-neurology"] = "psychiatry-and-neurology-vascular-neurology",
        ["vascular-surgery"] = "surgery-vascular-surgery",
    };

    public static IReadOnlyDictionary<string, string> All => Map;

    public static string? RegistrySlugFor(string? specialtySlug)
        => specialtySlug is not null && Map.TryGetValue(specialtySlug.Trim(), out var slug) ? slug : null;
}
