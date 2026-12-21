using Microsoft.EntityFrameworkCore;

namespace ChessLab.Data;

public class UserService(ChessLabDbContext db, TimeProvider time)
{
    public async Task<AppUser> SignInAsync(ExternalLogin login, CancellationToken ct = default)
    {
        var now = time.GetUtcNow();
        var existing = await FindLoginAsync(login, ct);

        if (existing is null)
        {
            var user = new AppUser
            {
                Id = Guid.NewGuid(),
                DisplayName = login.DisplayName,
                AvatarUrl = login.AvatarUrl,
                CreatedAt = now,
                LastLoginAt = now,
            };
            user.Logins.Add(NewLogin(login, isPrimary: true, now));
            db.Users.Add(user);
            await db.SaveChangesAsync(ct);
            return user;
        }

        var owner = await LoadUserAsync(existing.UserId, ct);
        Refresh(existing, login, now);
        if (existing.IsPrimary)
        {
            owner.DisplayName = login.DisplayName;
            owner.AvatarUrl = login.AvatarUrl;
        }
        owner.LastLoginAt = now;
        await db.SaveChangesAsync(ct);
        return owner;
    }

    public async Task<AppUser?> FindAsync(Guid userId, CancellationToken ct = default) =>
        await db.Users.Include(u => u.Logins).SingleOrDefaultAsync(u => u.Id == userId, ct);

    public async Task<LinkResult> LinkAsync(Guid userId, ExternalLogin login, CancellationToken ct = default)
    {
        var now = time.GetUtcNow();
        var existing = await FindLoginAsync(login, ct);

        if (existing is not null && existing.UserId != userId)
            return LinkResult.OwnedByOther;

        if (existing is not null)
        {
            Refresh(existing, login, now);
            await db.SaveChangesAsync(ct);
            return LinkResult.AlreadyMine;
        }

        var user = await LoadUserAsync(userId, ct);
        if (user.Logins.Any(l => l.Provider == login.Provider))
            return LinkResult.ProviderAlreadyLinked;

        var added = NewLogin(login, isPrimary: false, now);
        added.UserId = user.Id;
        db.UserLogins.Add(added);
        await db.SaveChangesAsync(ct);
        return LinkResult.Linked;
    }

    public async Task<UnlinkResult> UnlinkAsync(Guid userId, string provider, CancellationToken ct = default)
    {
        var user = await FindAsync(userId, ct);
        var login = user?.Logins.SingleOrDefault(l => l.Provider == provider);

        if (user is null || login is null)
            return UnlinkResult.NotLinked;

        if (user.Logins.Count == 1)
            return UnlinkResult.LastLogin;

        user.Logins.Remove(login);
        db.UserLogins.Remove(login);
        if (login.IsPrimary)
            user.Logins.OrderBy(l => l.CreatedAt).First().IsPrimary = true;

        await db.SaveChangesAsync(ct);
        return UnlinkResult.Unlinked;
    }

    private Task<UserLogin?> FindLoginAsync(ExternalLogin login, CancellationToken ct) =>
        db.UserLogins.SingleOrDefaultAsync(l => l.Provider == login.Provider && l.ProviderKey == login.ProviderKey, ct);

    private async Task<AppUser> LoadUserAsync(Guid userId, CancellationToken ct) =>
        await FindAsync(userId, ct) ?? throw new InvalidOperationException($"User {userId} does not exist.");

    private static UserLogin NewLogin(ExternalLogin login, bool isPrimary, DateTimeOffset now) => new()
    {
        Id = Guid.NewGuid(),
        Provider = login.Provider,
        ProviderKey = login.ProviderKey,
        ProviderName = login.ProviderName,
        Email = login.Email,
        IsPrimary = isPrimary,
        CreatedAt = now,
        LastLoginAt = now,
    };

    private static void Refresh(UserLogin existing, ExternalLogin login, DateTimeOffset now)
    {
        existing.ProviderName = login.ProviderName;
        existing.Email = login.Email;
        existing.LastLoginAt = now;
    }
}
