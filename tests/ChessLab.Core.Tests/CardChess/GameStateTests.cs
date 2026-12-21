using ChessLab.Core.CardChess;
using ChessLab.Core.Chess;
using ChessLab.Core.Games;
using GameState = ChessLab.Core.CardChess.GameState;

namespace ChessLab.Core.Tests.CardChess;

public class GameStateTests
{
    private const PieceKind P = PieceKind.Pawn;
    private const PieceKind N = PieceKind.Knight;
    private const PieceKind B = PieceKind.Bishop;
    private const PieceKind R = PieceKind.Rook;
    private const PieceKind Q = PieceKind.Queen;
    private const PieceKind K = PieceKind.King;

    private static GameState NewGame(string? fen = null, ICardDealer? dealer = null,
        IReadOnlyList<PieceKind>? whiteHand = null, IReadOnlyList<PieceKind>? blackHand = null,
        Clock? clock = null) =>
        new(fen is null ? GeraChessRulesEngine.WithoutDrawRules() : GeraChessRulesEngine.FromFenWithoutDrawRules(fen),
            clock ?? new Clock(TimeSpan.FromMinutes(10), TimeSpan.Zero),
            dealer ?? new ScriptedCardDealer(),
            whiteHand, blackHand);

    private static ChessMove Play(GameState state, string from, string to, PieceKind? promoteTo = null) =>
        state.MakeMove(Square.Parse(from), Square.Parse(to), promoteTo, TimeSpan.FromSeconds(1));

    private static bool Offers(GameState state, string from, string to) =>
        state.AvailableMoves.Any(m => m.From == Square.Parse(from) && m.To == Square.Parse(to));

    [Fact]
    public void NewGame_DealsThreePawnsAndTwoKnights_AndThreeHeartsToEachSide()
    {
        var state = NewGame();

        Assert.Equal([P, P, P, N, N], state.HandOf(Side.White));
        Assert.Equal([P, P, P, N, N], state.HandOf(Side.Black));
        Assert.Equal(GameState.StartingHp, state.HpOf(Side.White));
        Assert.Equal(GameState.StartingHp, state.HpOf(Side.Black));
        Assert.False(state.IsGameOver);
        Assert.False(state.FreeMove);
    }

    [Fact]
    public void AvailableMoves_AtStart_AreThePawnAndKnightMoves()
    {
        var state = NewGame();

        Assert.Equal(20, state.AvailableMoves.Count);
    }

    [Fact]
    public void MakeMove_OfAPieceKindWithoutACard_Throws()
    {
        var state = NewGame("rnbqkbnr/pppp1ppp/8/4p3/4P3/8/PPPP1PPP/RNBQKBNR w KQkq - 0 2");

        Assert.False(Offers(state, "f1", "c4"));
        Assert.Throws<InvalidOperationException>(() => Play(state, "f1", "c4"));
    }

    [Fact]
    public void MakeMove_DrawsTheReplacementIntoTheSlotOfThePlayedCard()
    {
        var state = NewGame(dealer: new ScriptedCardDealer(B));

        Play(state, "g1", "f3");

        Assert.Equal([P, P, P, B, N], state.HandOf(Side.White));
        Assert.Equal(Side.Black, state.SideToMove);
        Assert.Single(state.MoveHistory);
    }

    [Fact]
    public void MarkedCards_AreSwappedForNewOnesTogetherWithTheMove()
    {
        var state = NewGame(dealer: new ScriptedCardDealer(Q, R, B));
        state.SelectCardsForReroll([2, 1]);

        Assert.Equal([1, 2], state.PendingRerollOf(Side.White));
        Assert.Equal([P, P, P, N, N], state.HandOf(Side.White));

        Play(state, "g1", "f3");

        Assert.Equal([P, R, B, Q, N], state.HandOf(Side.White));
        Assert.Empty(state.PendingRerollOf(Side.White));
    }

    [Fact]
    public void MarkedCard_CannotBePlayed_SoAnUnmarkedCardOfTheSameKindIsSpent()
    {
        var state = NewGame(dealer: new ScriptedCardDealer(Q, R));
        state.SelectCardsForReroll([0]);

        Play(state, "e2", "e4");

        Assert.Equal([R, Q, P, N, N], state.HandOf(Side.White));
    }

    [Fact]
    public void MarkingEveryCardOfAKind_RemovesThatKindsMovesThisTurn()
    {
        var state = NewGame();

        state.SelectCardsForReroll([3, 4]);

        Assert.Equal(16, state.AvailableMoves.Count);
        Assert.False(Offers(state, "g1", "f3"));
    }

    [Fact]
    public void MarkingEveryCardThatCouldMove_LeavesNoMovesAndCostsNoHeart()
    {
        var state = NewGame(whiteHand: [P, P, Q, Q, Q]);

        state.SelectCardsForReroll([0, 1]);

        Assert.Empty(state.AvailableMoves);
        Assert.False(state.FreeMove);
        Assert.Equal(GameState.StartingHp, state.HpOf(Side.White));
    }

    [Fact]
    public void NoCardCanMove_CostsAHeart_AndAllowsAnyLegalMove()
    {
        var state = NewGame(whiteHand: [Q, Q, Q, B, B]);

        Assert.True(state.FreeMove);
        Assert.Equal(GameState.StartingHp - 1, state.HpOf(Side.White));
        Assert.Equal(20, state.AvailableMoves.Count);
    }

    [Fact]
    public void FreeMove_KeepsTheHand_ButStillRerollsMarkedCards()
    {
        var state = NewGame(whiteHand: [Q, Q, Q, B, B], dealer: new ScriptedCardDealer(N));
        state.SelectCardsForReroll([4]);

        Play(state, "e2", "e4");

        Assert.Equal([Q, Q, Q, B, N], state.HandOf(Side.White));
        Assert.Equal(GameState.StartingHp - 1, state.HpOf(Side.White));
    }

    [Fact]
    public void FreeMove_EndsWithTheTurn()
    {
        var state = NewGame(whiteHand: [Q, Q, Q, B, B]);

        Play(state, "e2", "e4");

        Assert.False(state.FreeMove);
        Assert.Equal(GameState.StartingHp, state.HpOf(Side.Black));
    }

    [Fact]
    public void InCheck_WithNoCardThatEscapes_CostsAHeart_AndOffersTheEscape()
    {
        var state = NewGame("4k3/8/8/8/8/8/3PP3/r3K3 w - - 0 1", whiteHand: [P, P, P, P, P]);

        Assert.True(state.FreeMove);
        Assert.Equal(GameState.StartingHp - 1, state.HpOf(Side.White));
        Assert.True(Offers(state, "e1", "f2"));
    }

    [Fact]
    public void LosingTheLastHeart_EndsTheGame()
    {
        var state = NewGame(blackHand: [Q, Q, Q, Q, Q]);
        state.AdjustHp(Side.Black, -2);

        Play(state, "e2", "e4");

        Assert.True(state.IsGameOver);
        Assert.Equal(new GameEndResult(GameEndReason.HpDepleted, Side.White), state.EndResult);
        Assert.Equal(0, state.HpOf(Side.Black));
    }

    [Fact]
    public void Checkmate_EndsTheGame()
    {
        var state = NewGame("rnbqkbnr/pppp1ppp/8/4p3/6P1/5P2/PPPPP2P/RNBQKBNR b KQkq - 0 2", blackHand: [Q, P, P, N, N]);

        Play(state, "d8", "h4");

        Assert.Equal(new GameEndResult(GameEndReason.Checkmate, Side.Black), state.EndResult);
    }

    [Fact]
    public void Stalemate_IsAWinForTheSideThatCausedIt()
    {
        var state = NewGame("k7/8/1Q6/8/8/8/8/K7 w - - 0 1", whiteHand: [Q, Q, Q, Q, Q]);

        Play(state, "b6", "c7");

        Assert.Equal(new GameEndResult(GameEndReason.Stalemate, Side.White), state.EndResult);
    }

    [Fact]
    public void BareKings_AreNotADraw()
    {
        var state = NewGame("8/8/8/4k3/8/8/8/4K3 w - - 0 1");

        Assert.False(state.IsGameOver);
        Assert.All(state.HandOf(Side.White), card => Assert.Equal(K, card));
        Assert.NotEmpty(state.AvailableMoves);
    }

    [Fact]
    public void CapturingTheLastPieceOfAKind_ReplacesTheOpponentsCardsForIt()
    {
        var state = NewGame("4k3/8/8/3n4/8/8/8/3QK3 w - - 0 1", whiteHand: [Q, Q, Q, Q, Q], blackHand: [N, N, N, N, K]);

        Play(state, "d1", "d5");

        Assert.All(state.HandOf(Side.Black), card => Assert.Equal(K, card));
    }

    [Fact]
    public void RandomCardDealer_OnlyDealsKindsTheSideStillHas()
    {
        var dealer = RandomCardDealer.For(7);
        IReadOnlyList<PieceKind> onBoard = [P, K];

        var dealt = Enumerable.Range(0, 200).Select(_ => dealer.Draw(Side.White, onBoard)).ToHashSet();

        Assert.Equal([P, K], dealt.Order());
    }

    [Fact]
    public void MakeMove_DeductsElapsedAndAppliesIncrement()
    {
        var state = NewGame(clock: new Clock(TimeSpan.FromMinutes(5), TimeSpan.FromSeconds(3)));

        state.MakeMove(Square.Parse("e2"), Square.Parse("e4"), null, TimeSpan.FromSeconds(10));

        Assert.Equal(TimeSpan.FromMinutes(5) - TimeSpan.FromSeconds(10) + TimeSpan.FromSeconds(3), state.Clock.WhiteRemaining);
    }

    [Fact]
    public void Resign_EndsGameWithOpponentAsWinner()
    {
        var state = NewGame();

        state.Resign(Side.White);

        Assert.Equal(GameEndReason.Resignation, state.EndResult?.Reason);
        Assert.Equal(Side.Black, state.EndResult?.Winner);
    }

    [Fact]
    public void DeclareTimeoutIfFlagged_WhenClockExpired_EndsGame()
    {
        var state = NewGame(clock: new Clock(TimeSpan.FromSeconds(1), TimeSpan.Zero));
        state.Clock.Deduct(Side.White, TimeSpan.FromSeconds(2));

        state.DeclareTimeoutIfFlagged();

        Assert.Equal(GameEndReason.Timeout, state.EndResult?.Reason);
    }

    [Theory]
    [InlineData(new[] { 0, 1, 2 }, "Can only mark up to 2 cards for reroll.")]
    [InlineData(new[] { 1, 1 }, "Cannot mark the same card twice.")]
    [InlineData(new[] { 5 }, "Can only mark cards that are currently in hand.")]
    public void SelectCardsForReroll_RejectsInvalidSelections(int[] slots, string message)
    {
        var state = NewGame();

        var error = Assert.Throws<ArgumentException>(() => state.SelectCardsForReroll(slots));

        Assert.StartsWith(message, error.Message);
    }

    [Fact]
    public void SelectCardsForReroll_CalledAgain_ReplacesTheEarlierSelection()
    {
        var state = NewGame();

        state.SelectCardsForReroll([0]);
        state.SelectCardsForReroll([4]);

        Assert.Equal([4], state.PendingRerollOf(Side.White));
    }

    [Fact]
    public void SelectCardsForReroll_AfterGameOver_Throws()
    {
        var state = NewGame();
        state.Resign(Side.White);

        Assert.Throws<InvalidOperationException>(() => state.SelectCardsForReroll([0]));
    }

    [Fact]
    public void Reseed_KeepsTheHands_AndClearsTheMarks()
    {
        var state = NewGame();
        state.SelectCardsForReroll([0]);

        state.Reseed(11);

        Assert.Equal([P, P, P, N, N], state.HandOf(Side.White));
        Assert.Empty(state.PendingRerollOf(Side.White));
    }

    [Fact]
    public void Deal_WithTheSameSeed_DrawsTheSameCards()
    {
        var first = GameState.Deal(GeraChessRulesEngine.WithoutDrawRules(), new Clock(TimeSpan.FromMinutes(1), TimeSpan.Zero), 5);
        var second = GameState.Deal(GeraChessRulesEngine.WithoutDrawRules(), new Clock(TimeSpan.FromMinutes(1), TimeSpan.Zero), 5);

        Play(first, "e2", "e4");
        Play(second, "e2", "e4");

        Assert.Equal(first.HandOf(Side.White), second.HandOf(Side.White));
    }
}
