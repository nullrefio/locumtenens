namespace Nullref.LocumTenens.Domain.Types;

/// <summary>
/// The unit a <see cref="Job"/>'s <c>CompValue</c> is quoted in. Stored as its underlying
/// <c>int</c> in the <c>comp_unit</c> column, so the numeric values are contractual — append new
/// units, never renumber existing ones.
/// </summary>
/// <remarks>
/// <para>
/// Deliberately an enum rather than a lookup table (the repo convention for
/// <see cref="Discipline"/>, <see cref="Specialty"/>, <see cref="State"/>, …). Hour/Day/Week/Year
/// is a fixed, closed set the display layer switches on to build the "$350/hr" text on the fly
/// from <c>CompValue</c> + <c>CompUnit</c> — not catalog data a facility could plausibly extend.
/// </para>
/// <para>
/// <see cref="Week"/> exists because LocumTenens quotes a great many assignments weekly
/// ("$2,500 - 3,500 per week"). Storing the number and the unit separately rather than the
/// rendered string is what makes a pay filter possible at all: comparing "$350/hr" to
/// "$3,000/week" as text is meaningless, and it is why the search UI requires a unit to be chosen
/// before the pay range slider becomes active.
/// </para>
/// </remarks>
public enum CompUnitConstants
{
    /// <summary>An hourly rate.</summary>
    Hour = 0,

    /// <summary>A daily rate.</summary>
    Day = 1,

    /// <summary>A weekly rate — the most common shape on a locums assignment.</summary>
    Week = 2,

    /// <summary>An annual salary, for permanent placements.</summary>
    Year = 3,
}
