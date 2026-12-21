using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace ChessLab.Data;

public class ChessLabDbContext(DbContextOptions<ChessLabDbContext> options) : DbContext(options), IDataProtectionKeyContext
{
    public DbSet<AppUser> Users => Set<AppUser>();

    public DbSet<UserLogin> UserLogins => Set<UserLogin>();

    public DbSet<GameRecord> GameRecords => Set<GameRecord>();

    public DbSet<GameRecordPlayer> GameRecordPlayers => Set<GameRecordPlayer>();

    public DbSet<PlayerRating> PlayerRatings => Set<PlayerRating>();

    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AppUser>(entity =>
        {
            entity.HasMany(u => u.Logins)
                .WithOne(l => l.User!)
                .HasForeignKey(l => l.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<UserLogin>(entity =>
        {
            entity.HasIndex(l => new { l.Provider, l.ProviderKey }).IsUnique();
            entity.HasIndex(l => new { l.UserId, l.Provider }).IsUnique();
            entity.Property(l => l.Provider).HasMaxLength(16);
        });

        modelBuilder.Entity<GameRecord>(entity =>
        {
            entity.HasIndex(g => g.RoomCode).IsUnique();
            entity.HasIndex(g => g.FinishedAtUtc);
            entity.Property(g => g.RoomCode).HasMaxLength(16);
            entity.Property(g => g.Kind).HasConversion<string>().HasMaxLength(32);
            entity.Property(g => g.EndReason).HasConversion<string>().HasMaxLength(32);
            entity.Property(g => g.Winner).HasConversion<string>().HasMaxLength(8);
            entity.Property(g => g.RatingPool).HasConversion<string>().HasMaxLength(8);
            entity.HasMany(g => g.Players)
                .WithOne(p => p.GameRecord!)
                .HasForeignKey(p => p.GameRecordId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<GameRecordPlayer>(entity =>
        {
            entity.HasIndex(p => p.UserId);
            entity.Property(p => p.Side).HasConversion<string>().HasMaxLength(8);
            entity.Property(p => p.Role).HasConversion<string>().HasMaxLength(16);
            entity.Property(p => p.BotDifficulty).HasConversion<string>().HasMaxLength(16);
            entity.Property(p => p.DisplayName).HasMaxLength(128);
        });

        modelBuilder.Entity<PlayerRating>(entity =>
        {
            entity.HasIndex(r => new { r.UserId, r.Kind, r.Pool }).IsUnique();
            entity.HasIndex(r => new { r.Kind, r.Pool, r.Rating });
            entity.Property(r => r.Kind).HasConversion<string>().HasMaxLength(32);
            entity.Property(r => r.Pool).HasConversion<string>().HasMaxLength(8);
        });
    }
}
