using ChessLab.Core.Rooms;

namespace ChessLab.Web.Client.Services;

public static class GameKindText
{
    public static string Of(GameKind kind) => kind switch
    {
        GameKind.CardChess => "Card Chess",
        GameKind.ArcaneChess => "Arcane Chess",
        GameKind.BiddingChess => "Bidding Chess",
        GameKind.ProgressiveChess => "Progressive Chess",
        GameKind.AliceChess => "Alice Chess",
        GameKind.AbsorptionChess => "Absorption Chess",
        GameKind.MartianChess => "Martian Chess",
        GameKind.DraftChess => "Draft Chess",
        _ => "Hand and Brain",
    };
}
