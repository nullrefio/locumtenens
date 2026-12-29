namespace Nullref.LocumTenens.DataStorage.Entity;

/// <summary>
/// A residency — <c>ResumeStandardItem.Residencies</c>. Together with training-flagged state licenses this is what tells a facility whether a clinician is still in training.
/// </summary>
/// <remarks>
/// Every column is inherited from <see cref="ClinicianParsedItemBase"/> — see there for why the
/// thirteen free-form sections are thirteen tables rather than one.
/// </remarks>
public class ClinicianResidency : ClinicianParsedItemBase
{
}
