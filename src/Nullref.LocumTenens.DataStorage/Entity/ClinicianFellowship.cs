namespace Nullref.LocumTenens.DataStorage.Entity;

/// <summary>
/// A fellowship — <c>ResumeStandardItem.Fellowships</c>. Kept apart from residencies and internships because facilities ask about them separately.
/// </summary>
/// <remarks>
/// Every column is inherited from <see cref="ClinicianParsedItemBase"/> — see there for why the
/// thirteen free-form sections are thirteen tables rather than one.
/// </remarks>
public class ClinicianFellowship : ClinicianParsedItemBase
{
}
