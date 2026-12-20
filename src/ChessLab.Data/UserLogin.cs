namespace ChessLab.Data;

public class UserLogin
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public AppUser? User { get; set; }
    public required string Provider { get; set; }
    public required string ProviderKey { get; set; }
    public required string ProviderName { get; set; }
    public string? Email { get; set; }
    public bool IsPrimary { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset LastLoginAt { get; set; }
}
