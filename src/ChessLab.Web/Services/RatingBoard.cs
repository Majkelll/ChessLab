using System.Collections.Concurrent;
using ChessLab.Core.Ratings;
using ChessLab.Core.Rooms;
using ChessLab.Data;

namespace ChessLab.Web.Services;

public sealed class RatingBoard(IServiceScopeFactory scopeFactory)
{
    private readonly ConcurrentDictionary<Key, Glicko2Rating> ratings = new();
    private readonly ConcurrentDictionary<(Guid, GameKind), byte> loaded = new();

    public async Task EnsureLoadedAsync(Guid userId, GameKind kind)
    {
        if (loaded.ContainsKey((userId, kind)))
            return;

        using var scope = scopeFactory.CreateScope();
        var current = await scope.ServiceProvider.GetRequiredService<RatingService>().CurrentAsync(userId, kind);
        foreach (var (pool, rating) in current)
            ratings.TryAdd(new Key(userId, kind, pool), rating);

        loaded.TryAdd((userId, kind), 0);
    }

    public Glicko2Rating RatingOf(Guid userId, GameKind kind, RatingPool pool) =>
        ratings.TryGetValue(new Key(userId, kind, pool), out var rating) ? rating : Glicko2Rating.Initial;

    public void Record(GameKind kind, RatingPool pool, IEnumerable<RatingChange> changes)
    {
        foreach (var change in changes)
            ratings[new Key(change.UserId, kind, pool)] = change.After;
    }

    private readonly record struct Key(Guid UserId, GameKind Kind, RatingPool Pool);
}
