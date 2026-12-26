namespace EzLAN;

public static class Config
{
    // Local account that every PC creates and every PC uses to log in.
    // The password MUST be identical in every installed copy of the app.
    // Set your own strong password before building for your home PCs.
    public const string ShareUser = "EzLAN";
    public const string SharePassword = "CHANGE_ME_Before_Building";

    // UDP port used so the PCs can find each other.
    public const int DiscoveryPort = 47474;

    // Description stamped on every share this app creates.
    public const string ShareTag = "EzLAN";
}
