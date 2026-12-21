using ChessLab.Core.CardChess;
using ChessLab.Core.Chess;

namespace ChessLab.Core.Tests.CardChess;

internal sealed class ScriptedCardDealer(params PieceKind[] script) : ICardDealer
{
    private readonly Queue<PieceKind> upcoming = new(script);

    public List<(Side Side, PieceKind Card)> Dealt { get; } = [];

    public PieceKind Draw(Side side, IReadOnlyList<PieceKind> kindsOnBoard)
    {
        var card = upcoming.TryDequeue(out var next) && kindsOnBoard.Contains(next) ? next : kindsOnBoard[0];
        Dealt.Add((side, card));
        return card;
    }

    public ICardDealer Clone() => new ScriptedCardDealer([.. upcoming]);
}
