namespace Nullref.LocumTenens.Domain.Types;

/// <summary>
/// The push transport a <see cref="DeviceToken"/> belongs to. Stored as its underlying <c>int</c>,
/// so the numeric values are contractual — append new platforms, never renumber existing ones.
/// </summary>
/// <remarks>
/// An enum rather than a lookup table, for the same reason <see cref="CompUnitConstants"/> is: a closed set
/// the dispatch layer branches on to pick a transport, not catalog data anyone could extend.
/// This repo has no mobile app (see <c>src/AGENTS.md</c>, "Where this differs from the sister
/// platform"), so <see cref="Web"/> is the only platform anything registers today — the other two
/// exist so that adding a client is not a migration.
/// </remarks>
public enum DevicePlatformConstants
{
    /// <summary>Firebase Cloud Messaging, for an Android build. Nothing registers this yet.</summary>
    Android = 0,

    /// <summary>Apple Push Notification service, for an iOS build. Nothing registers this yet.</summary>
    Ios = 1,

    /// <summary>A browser push subscription — what the website registers.</summary>
    Web = 2,
}
