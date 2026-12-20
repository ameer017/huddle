namespace Huddle.Modules;

/// <summary>
/// Marker for the modules assembly. Domain modules stay empty until their phase starts.
/// </summary>
public static class ModulesAssembly
{
    public static readonly string[] Names =
    [
        "Identity",
        "Guests",
        "Users",
        "Rooms",
        "Presence",
        "Chat",
        "Matchmaking",
        "Activities",
        "Moderation",
        "Communities",
        "Connections"
    ];
}
