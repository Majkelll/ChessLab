using ChessLab.Core.Ratings;

namespace ChessLab.Web.Client.Services;

public static class RatingText
{
    public static string Signed(int delta) => delta >= 0 ? $"+{delta}" : delta.ToString();

    public static string PoolLabel(RatingPool pool) => pool == RatingPool.Bots ? "vs bots" : "vs humans";
}
