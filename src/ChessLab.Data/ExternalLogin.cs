namespace ChessLab.Data;

public sealed record ExternalLogin(
    string Provider,
    string ProviderKey,
    string ProviderName,
    string? Email,
    string DisplayName,
    string? AvatarUrl);

public enum LinkResult
{
    Linked,
    AlreadyMine,
    ProviderAlreadyLinked,
    OwnedByOther,
}

public enum UnlinkResult
{
    Unlinked,
    NotLinked,
    LastLogin,
}
