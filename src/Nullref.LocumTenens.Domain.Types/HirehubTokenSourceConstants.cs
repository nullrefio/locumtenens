namespace Nullref.LocumTenens.Domain.Types;

/// <summary>Where the token the HireHub integration is using came from.</summary>
public enum HirehubTokenSourceConstants
{
    /// <summary>No token anywhere: the integration cannot run.</summary>
    [Display(Name = "None")]
    [Description("No token anywhere: the integration cannot run.")]
    None = 0,

    /// <summary>Entered on the Admin screen and stored (encrypted) in the database.</summary>
    [Display(Name = "Stored")]
    [Description("Entered on the Admin screen and stored (encrypted) in the database.")]
    Stored = 1,

    /// <summary>Supplied by configuration (<c>Hirehub__ApiToken</c>); the Admin screen has none of its own.</summary>
    [Display(Name = "Configuration")]
    [Description("Supplied by configuration (Hirehub__ApiToken); the Admin screen has none of its own.")]
    Configuration = 2,
}
