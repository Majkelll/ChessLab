using ChessLab.Core.Chess;
using ChessLab.Core.Games;

namespace ChessLab.Core.CardChess;

public interface ICardDealer
{
    PieceKind Draw(Side side, IReadOnlyList<PieceKind> kindsOnBoard);

    ICardDealer Clone();
}

public sealed class RandomCardDealer(GameRandom white, GameRandom black) : ICardDealer
{
    public static RandomCardDealer For(int? seed) =>
        new(GameRandom.For(seed, GameRandom.WhiteCards), GameRandom.For(seed, GameRandom.BlackCards));

    public PieceKind Draw(Side side, IReadOnlyList<PieceKind> kindsOnBoard)
    {
        var random = side == Side.White ? white : black;
        return kindsOnBoard[random.Next(kindsOnBoard.Count)];
    }

    public ICardDealer Clone() => new RandomCardDealer(white.Clone(), black.Clone());
}
