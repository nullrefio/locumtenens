namespace Nullref.LocumTenens.Integrations.Hirehub.Utilities;

/// <summary>
/// The id HireHub knows one of our records by. HireHub scopes an external id to the integration
/// client and to the kind of record (<c>GET /jobs/{id}</c>, <c>/candidates/{id}</c>,
/// <c>/applications/{id}</c>), so the row's own <c>Id</c> is enough: stable, unique, and within
/// HireHub's rule of 1 to 100 characters from <c>A-Z a-z 0-9 . _ : -</c>.
/// </summary>
public static class HirehubExternalId
{
    public static string For(Guid id) => id.ToString("D");
}
