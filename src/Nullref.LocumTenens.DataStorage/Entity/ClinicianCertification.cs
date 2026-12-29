namespace Nullref.LocumTenens.DataStorage.Entity;

/// <summary>
/// A certification held — <c>ResumeStandardItem.Certifications</c>. Board certification itself is the <c>Clinician.IsBoardCertified</c> flag; this is the list of named certificates.
/// </summary>
/// <remarks>
/// Every column is inherited from <see cref="ClinicianParsedItemBase"/> — see there for why the
/// thirteen free-form sections are thirteen tables rather than one.
/// </remarks>
public class ClinicianCertification : ClinicianParsedItemBase
{
}
