using ChessLab.Core.CardChess;
using ChessLab.Core.Chess;

namespace ChessLab.Core.Tests.CardChess;

internal sealed class SameCardDealer(PieceKind card) : ICardDealer
{
    public PieceKind Card { get; set; } = card;

    public PieceKind Draw(Side side, IReadOnlyList<PieceKind> kindsOnBoard) => Card;

    public ICardDealer Clone() => new SameCardDealer(Card);
}
