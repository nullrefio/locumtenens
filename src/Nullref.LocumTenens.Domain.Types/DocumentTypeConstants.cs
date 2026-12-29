namespace Nullref.LocumTenens.Domain.Types;

/// <summary>
/// What a <see cref="ClinicianDocument"/> is. Stored as its underlying <c>int</c> in the
/// <c>document_type</c> column, so the numeric values are contractual — append new types, never
/// renumber existing ones.
/// </summary>
/// <remarks>
/// <para>
/// <b>Only <see cref="Resume"/> is parsed.</b> It is the type <c>ClinicianDocumentService</c>
/// hands to the Docuparse parser and the only type any of the <c>Clinician*</c> projection tables
/// can be traced back to. Every other value below is a credentialing document: it is stored,
/// listed, downloaded and deleted, and nothing reads inside it. A credential document uploaded
/// through <c>ClinicianCredentialService</c> therefore never runs the parser, and never disturbs
/// the rows a resume upload produced.
/// </para>
/// <para>
/// The types after <see cref="Resume"/> are the packet a locums placement actually needs before a
/// clinician can start: the facility's credentialing team asks for every one of them, and today
/// they arrive by email and live in somebody's inbox. They land in the same
/// <c>clinician_document</c> table rather than a second document table, because two tables would
/// mean two upload paths, two delete paths and two answers to "what has this clinician sent us".
/// </para>
/// <para>
/// Deliberately an enum rather than a lookup table, for the same reason <see cref="CompUnitConstants"/> is:
/// it is a closed set the code switches on (only <see cref="Resume"/> is parsed), not catalog
/// data anyone could plausibly extend from the UI.
/// </para>
/// <para>
/// Numbering starts at 1 rather than 0 so that an unset <c>int</c> column can never read as a
/// valid type. <see cref="Resume"/> keeps the value it has always had — rows already stored say
/// <c>1</c>, and renumbering would silently relabel every resume in the database.
/// </para>
/// </remarks>
public enum DocumentTypeConstants
{
    /// <summary>A resume / CV. The only type the parser runs against.</summary>
    Resume = 1,

    /// <summary>
    /// A scan of a state license, backing a <see cref="ClinicianStateLicense"/> row. Not linked to
    /// one: a single PDF often carries several licenses, and a foreign key here would force a
    /// choice the document does not support.
    /// </summary>
    StateLicense = 2,

    /// <summary>DEA registration certificate, backing <see cref="Clinician.DeaNumber"/>.</summary>
    DeaCertificate = 3,

    /// <summary>
    /// A formatted CV the clinician wants sent to facilities as-is. Distinct from
    /// <see cref="Resume"/>, which is the source document the parser reads — a clinician who has
    /// had a CV typeset wants that file presented, not the one their profile was built from.
    /// </summary>
    CurriculumVitae = 4,

    /// <summary>A malpractice claims history or a carrier's loss run.</summary>
    MalpracticeHistory = 5,

    /// <summary>A completed IRS Form W-9, which a locums assignment cannot be paid without.</summary>
    TaxW9 = 6,

    /// <summary>An immunization or titer record, which facility onboarding asks for separately.</summary>
    Immunization = 7,

    /// <summary>A board or specialty certification, e.g. an ABMS or ANCC certificate.</summary>
    Certification = 8,
}
