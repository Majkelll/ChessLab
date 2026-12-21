using ChessLab.Core.ArcaneChess;
using ChessLab.Core.CardChess;
using ChessLab.Core.Chess;
using ChessLab.Core.Games;
using ChessLab.Core.HandBrain;
using ChessLab.Core.Tests.CardChess;
using ArcaneGameState = ChessLab.Core.ArcaneChess.GameState;
using CardChessGameState = ChessLab.Core.CardChess.GameState;

namespace ChessLab.Core.Tests.ArcaneChess;

public class GameStateTests
{
    private static readonly ChessMove Dummy = Move("h1", "h2", PieceKind.Rook);

    private static ChessMove Move(string from, string to, PieceKind piece, PieceKind? captured = null) =>
        new(Square.Parse(from), Square.Parse(to), piece, captured, null, false, false, $"{from}{to}");

    private static IReadOnlyList<SpellRank> SpellOrder(params SpellRank[] first) =>
        [.. first, .. SpellRankExtensions.All.Where(s => !first.Contains(s))];

    private static readonly PieceKind[] RookHand =
        [PieceKind.Rook, PieceKind.Rook, PieceKind.Rook, PieceKind.Rook, PieceKind.Rook];

    private static (ArcaneGameState State, FakeChessRulesEngine Engine, CardChessGameState Inner) NewFakeGame(
        IReadOnlyList<SpellRank>? whiteSpells = null, IReadOnlyList<SpellRank>? blackSpells = null,
        IReadOnlyList<ChessMove>? initialMoves = null, bool initialInCheck = false, SameCardDealer? dealer = null)
    {
        var engine = new FakeChessRulesEngine
        {
            Fen = "rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1",
            InCheck = initialInCheck,
            AllMoves = [.. initialMoves ?? [Dummy]],
            AlwaysHasLegalMove = true,
        };
        var inner = new CardChessGameState(engine, new Clock(TimeSpan.FromMinutes(10), TimeSpan.Zero),
            dealer ?? new SameCardDealer(PieceKind.Rook), RookHand, RookHand);
        var state = new ArcaneGameState(inner,
            new SpellDeck(whiteSpells ?? SpellRankExtensions.All),
            new SpellDeck(blackSpells ?? SpellRankExtensions.All));
        return (state, engine, inner);
    }

    private static void PlayThenOffer(ArcaneGameState state, FakeChessRulesEngine engine,
        ChessMove moveToPlay, IReadOnlyList<ChessMove> nextTurnOffer)
    {
        engine.AllMoves = [.. nextTurnOffer];
        state.MakeMove(moveToPlay.From, moveToPlay.To, moveToPlay.PromoteTo, TimeSpan.Zero);
    }

    private static void AdvanceMana(ArcaneGameState state, FakeChessRulesEngine engine, Side side, int target)
    {
        while (state.ManaOf(side) < target)
            PlayThenOffer(state, engine, Dummy, [Dummy]);
    }

    [Fact]
    public void NewGame_SideToMoveStartsWithOneMana_OtherSideStartsWithZero()
    {
        var (state, _, _) = NewFakeGame();

        Assert.Equal(1, state.ManaOf(Side.White));
        Assert.Equal(0, state.ManaOf(Side.Black));
    }

    [Fact]
    public void NewGame_DealsThreeSpellCardsToEachHand()
    {
        var (state, _, _) = NewFakeGame();

        Assert.Equal(ArcaneGameState.SpellHandSize, state.SpellHandOf(Side.White).Count);
        Assert.Equal(ArcaneGameState.SpellHandSize, state.SpellHandOf(Side.Black).Count);
    }

    [Fact]
    public void CastSpell_NotEnoughMana_Throws()
    {
        var (state, _, _) = NewFakeGame(whiteSpells: SpellOrder(SpellRank.Swap));

        Assert.Throws<InvalidOperationException>(() => state.CastSpell(SpellRank.Swap, default));
    }

    [Fact]
    public void CastSpell_NotInHand_Throws()
    {
        var (state, _, _) = NewFakeGame(whiteSpells: SpellOrder(SpellRank.Shield, SpellRank.FreezeSquare, SpellRank.Peek));

        var rejection = Assert.Throws<InvalidOperationException>(() => state.CastSpell(SpellRank.Jam, default));
        Assert.Contains("is not in hand", rejection.Message);
    }

    [Fact]
    public void CastSpell_SecondSpellSameTurn_Throws()
    {
        var (state, _, _) = NewFakeGame(whiteSpells: SpellOrder(SpellRank.Peek, SpellRank.Jam));

        state.CastSpell(SpellRank.Peek, default);

        Assert.Throws<InvalidOperationException>(() => state.CastSpell(SpellRank.Jam, default));
    }

    [Fact]
    public void CastSpell_OnSuccess_ConsumesManaAndRedrawsTheCard()
    {
        var (state, _, _) = NewFakeGame(whiteSpells: SpellOrder(SpellRank.Peek));

        state.CastSpell(SpellRank.Peek, default);

        Assert.Equal(0, state.ManaOf(Side.White));
        Assert.DoesNotContain(SpellRank.Peek, state.SpellHandOf(Side.White));
        Assert.Equal(ArcaneGameState.SpellHandSize, state.SpellHandOf(Side.White).Count);
    }

    [Fact]
    public void Shield_PreventsCaptureOnTargetSquareForOneTurn_ThenExpires()
    {
        var capture = Move("e3", "d2", PieceKind.Bishop, captured: PieceKind.Pawn);
        var quiet = Move("e3", "e4", PieceKind.Bishop);
        var (state, engine, _) = NewFakeGame(whiteSpells: SpellOrder(SpellRank.Shield));

        state.CastSpell(SpellRank.Shield, new SpellTarget(Primary: Square.Parse("d2")));
        PlayThenOffer(state, engine, Dummy, [capture, quiet]);

        Assert.DoesNotContain(state.AvailableMoves, m => m.To == Square.Parse("d2") && m.CapturedPiece is not null);

        PlayThenOffer(state, engine, quiet, [Dummy]);
        PlayThenOffer(state, engine, Dummy, [capture]);

        Assert.Contains(state.AvailableMoves, m => m.To == Square.Parse("d2"));
    }

    [Fact]
    public void FreezeSquare_PreventsAnyPieceMovingOntoItForOneTurn()
    {
        var (state, engine, _) = NewFakeGame(whiteSpells: SpellOrder(SpellRank.FreezeSquare));

        state.CastSpell(SpellRank.FreezeSquare, new SpellTarget(Primary: Square.Parse("d5")));
        PlayThenOffer(state, engine, Dummy, [Move("d7", "d5", PieceKind.Pawn), Move("e7", "e5", PieceKind.Pawn)]);

        Assert.DoesNotContain(state.AvailableMoves, m => m.To == Square.Parse("d5"));
        Assert.Contains(state.AvailableMoves, m => m.To == Square.Parse("e5"));
    }

    [Fact]
    public void PinDown_PreventsAllMovesFromThatSquareForOneTurn()
    {
        var (state, engine, _) = NewFakeGame(whiteSpells: SpellOrder(SpellRank.PinDown));
        AdvanceMana(state, engine, Side.White, 2);

        state.CastSpell(SpellRank.PinDown, new SpellTarget(Primary: Square.Parse("d7")));
        PlayThenOffer(state, engine, Dummy, [Move("d7", "d6", PieceKind.Pawn), Move("e7", "e6", PieceKind.Pawn)]);

        Assert.DoesNotContain(state.AvailableMoves, m => m.From == Square.Parse("d7"));
        Assert.Contains(state.AvailableMoves, m => m.From == Square.Parse("e7"));
    }

    [Fact]
    public void EffectFiltering_WouldLeaveZeroMoves_FallsBackToTheUnfilteredMoves()
    {
        var (state, engine, _) = NewFakeGame(whiteSpells: SpellOrder(SpellRank.PinDown));
        AdvanceMana(state, engine, Side.White, 2);

        var onlyLegalMove = Move("d7", "d6", PieceKind.Pawn);
        state.CastSpell(SpellRank.PinDown, new SpellTarget(Primary: Square.Parse("d7")));
        PlayThenOffer(state, engine, Dummy, [onlyLegalMove]);

        Assert.False(state.IsGameOver);
        Assert.Contains(onlyLegalMove, state.AvailableMoves);
    }

    [Fact]
    public void Disarm_AllowsMovementButNotCaptureForOneTurn()
    {
        var (state, engine, _) = NewFakeGame(whiteSpells: SpellOrder(SpellRank.Disarm));
        AdvanceMana(state, engine, Side.White, 2);

        var quietMove = Move("d7", "d6", PieceKind.Pawn);
        var captureMove = Move("d7", "c6", PieceKind.Pawn, captured: PieceKind.Knight);

        state.CastSpell(SpellRank.Disarm, new SpellTarget(Primary: Square.Parse("d7")));
        PlayThenOffer(state, engine, Dummy, [quietMove, captureMove]);

        Assert.Contains(state.AvailableMoves, m => m == quietMove);
        Assert.DoesNotContain(state.AvailableMoves, m => m == captureMove);
    }

    [Fact]
    public void Dispel_RemovesAnActiveEffectAtTheGivenSquare()
    {
        var (state, engine, _) = NewFakeGame(
            whiteSpells: SpellOrder(SpellRank.FreezeSquare),
            blackSpells: SpellOrder(SpellRank.Dispel));

        PlayThenOffer(state, engine, Dummy, [Dummy]);
        PlayThenOffer(state, engine, Dummy, [Dummy]);
        Assert.Equal(2, state.ManaOf(Side.White));

        state.CastSpell(SpellRank.FreezeSquare, new SpellTarget(Primary: Square.Parse("d4")));
        PlayThenOffer(state, engine, Dummy, [Dummy]);
        Assert.Equal(2, state.ManaOf(Side.Black));
        Assert.Single(state.ActiveEffects);

        state.CastSpell(SpellRank.Dispel, new SpellTarget(Primary: Square.Parse("d4")));

        Assert.Empty(state.ActiveEffects);
    }

    [Fact]
    public void Dispel_NoEffectAtSquare_Throws()
    {
        var (state, engine, _) = NewFakeGame(whiteSpells: SpellOrder(SpellRank.Dispel));
        AdvanceMana(state, engine, Side.White, 2);

        Assert.Throws<InvalidOperationException>(
            () => state.CastSpell(SpellRank.Dispel, new SpellTarget(Primary: Square.Parse("d4"))));
    }

    [Fact]
    public void Jam_SkipsOpponentsNextManaGain()
    {
        var (state, engine, _) = NewFakeGame(whiteSpells: SpellOrder(SpellRank.Jam));

        state.CastSpell(SpellRank.Jam, default);
        PlayThenOffer(state, engine, Dummy, [Dummy]);

        Assert.Equal(0, state.ManaOf(Side.Black));
    }

    [Fact]
    public void Feint_StopsTheOpponentFromRerollingWithTheirNextMove()
    {
        var (state, engine, _) = NewFakeGame(whiteSpells: SpellOrder(SpellRank.Feint));

        state.CastSpell(SpellRank.Feint, default);
        PlayThenOffer(state, engine, Dummy, [Dummy]);

        var error = Assert.Throws<InvalidOperationException>(() => state.SelectCardsForReroll([0]));
        Assert.Equal("A Feint stops you from rerolling cards this turn.", error.Message);

        PlayThenOffer(state, engine, Dummy, [Dummy]);
        PlayThenOffer(state, engine, Dummy, [Dummy]);
        state.SelectCardsForReroll([0]);
        Assert.Equal([0], state.PendingRerollOf(Side.Black));
    }

    [Fact]
    public void Peek_RevealsOpponentHandThroughTheirTurn_ThenClearsWhenCastersNextTurnBegins()
    {
        var (state, engine, _) = NewFakeGame(whiteSpells: SpellOrder(SpellRank.Peek));

        state.CastSpell(SpellRank.Peek, default);
        Assert.True(state.IsOpponentHandRevealedTo(Side.White));

        PlayThenOffer(state, engine, Dummy, [Dummy]);
        Assert.True(state.IsOpponentHandRevealedTo(Side.White));

        PlayThenOffer(state, engine, Dummy, [Dummy]);
        Assert.False(state.IsOpponentHandRevealedTo(Side.White));
    }

    [Fact]
    public void Mend_RestoresHp_ClampedToStartingMax()
    {
        var (state, engine, inner) = NewFakeGame(whiteSpells: SpellOrder(SpellRank.Mend));
        inner.AdjustHp(Side.White, -2);
        AdvanceMana(state, engine, Side.White, 2);

        state.CastSpell(SpellRank.Mend, default);
        Assert.Equal(2, state.HpOf(Side.White));

        inner.AdjustHp(Side.White, 5);
        Assert.Equal(CardChessGameState.StartingHp, state.HpOf(Side.White));
    }

    [Fact]
    public void Restoration_RestoresTwoHp()
    {
        var (state, engine, inner) = NewFakeGame(whiteSpells: SpellOrder(SpellRank.Restoration));
        inner.AdjustHp(Side.White, -2);
        AdvanceMana(state, engine, Side.White, 3);

        state.CastSpell(SpellRank.Restoration, default);

        Assert.Equal(CardChessGameState.StartingHp, state.HpOf(Side.White));
    }

    [Fact]
    public void DeepBreath_GivesBackTheHeartLostAtTheStartOfThisTurn()
    {
        var rescueMove = Move("e1", "f2", PieceKind.King);
        var (state, _, _) = NewFakeGame(
            whiteSpells: SpellOrder(SpellRank.DeepBreath), initialMoves: [rescueMove], initialInCheck: true);
        Assert.True(state.FreeMove);
        Assert.Equal(CardChessGameState.StartingHp - 1, state.HpOf(Side.White));

        state.CastSpell(SpellRank.DeepBreath, default);

        Assert.Equal(CardChessGameState.StartingHp, state.HpOf(Side.White));
    }

    [Fact]
    public void DeepBreath_OnATurnThatCostNoHeart_IsRejected()
    {
        var (state, _, _) = NewFakeGame(whiteSpells: SpellOrder(SpellRank.DeepBreath));

        Assert.Throws<InvalidOperationException>(() => state.CastSpell(SpellRank.DeepBreath, default));
    }

    [Fact]
    public void SnapSwap_ReplacesTheCardInTheChosenSlotImmediately()
    {
        var dealer = new SameCardDealer(PieceKind.Rook);
        var (state, _, _) = NewFakeGame(whiteSpells: SpellOrder(SpellRank.SnapSwap), dealer: dealer);
        dealer.Card = PieceKind.Queen;

        state.CastSpell(SpellRank.SnapSwap, new SpellTarget(HandSlot: 2));

        Assert.Equal([PieceKind.Rook, PieceKind.Rook, PieceKind.Queen, PieceKind.Rook, PieceKind.Rook], state.HandOf(Side.White));
    }

    [Fact]
    public void Reshuffle_ReplacesOneOfOpponentsCards()
    {
        var dealer = new SameCardDealer(PieceKind.Rook);
        var (state, engine, _) = NewFakeGame(whiteSpells: SpellOrder(SpellRank.Reshuffle), dealer: dealer);
        AdvanceMana(state, engine, Side.White, 2);
        var opponentHandBefore = state.HandOf(Side.Black).ToArray();
        dealer.Card = PieceKind.Queen;

        state.CastSpell(SpellRank.Reshuffle, default);

        Assert.Equal(CardChessGameState.HandSize, state.HandOf(Side.Black).Count);
        Assert.NotEqual(opponentHandBefore, state.HandOf(Side.Black));
    }

    [Fact]
    public void Swap_ExchangesTwoOwnPieces()
    {
        var (state, engine, _) = NewFakeGame(whiteSpells: SpellOrder(SpellRank.Swap));
        engine.Fen = "8/8/8/8/8/8/8/B3K2R w K - 0 1";
        AdvanceMana(state, engine, Side.White, 2);

        state.CastSpell(SpellRank.Swap, new SpellTarget(Primary: Square.Parse("a1"), Secondary: Square.Parse("h1")));

        Assert.Equal('R', FenBoard.PieceAt(state.ToFen(), Square.Parse("a1")));
        Assert.Equal('B', FenBoard.PieceAt(state.ToFen(), Square.Parse("h1")));
    }

    [Fact]
    public void Swap_TargetingTheKing_Throws()
    {
        var (state, engine, _) = NewFakeGame(whiteSpells: SpellOrder(SpellRank.Swap));
        engine.Fen = "8/8/8/8/8/8/8/B3K2R w K - 0 1";
        AdvanceMana(state, engine, Side.White, 2);

        Assert.Throws<InvalidOperationException>(() =>
            state.CastSpell(SpellRank.Swap, new SpellTarget(Primary: Square.Parse("a1"), Secondary: Square.Parse("e1"))));
    }

    [Fact]
    public void Swap_WouldLeaveAPawnOnTheBackRank_Throws()
    {
        var (state, engine, _) = NewFakeGame(whiteSpells: SpellOrder(SpellRank.Swap));
        engine.Fen = "8/8/8/8/8/8/P7/R3K3 w K - 0 1";
        AdvanceMana(state, engine, Side.White, 2);
        var fenBefore = state.ToFen();

        Assert.Throws<InvalidOperationException>(() =>
            state.CastSpell(SpellRank.Swap, new SpellTarget(Primary: Square.Parse("a2"), Secondary: Square.Parse("a1"))));

        Assert.Equal(fenBefore, state.ToFen());
    }

    [Fact]
    public void Teleport_MovesOwnPieceToAnEmptySquare()
    {
        var (state, engine, _) = NewFakeGame(whiteSpells: SpellOrder(SpellRank.Teleport));
        engine.Fen = "8/8/8/8/8/8/8/R3K2R w KQ - 0 1";
        AdvanceMana(state, engine, Side.White, 2);

        state.CastSpell(SpellRank.Teleport, new SpellTarget(Primary: Square.Parse("a1"), Secondary: Square.Parse("d4")));

        Assert.Null(FenBoard.PieceAt(state.ToFen(), Square.Parse("a1")));
        Assert.Equal('R', FenBoard.PieceAt(state.ToFen(), Square.Parse("d4")));
    }

    [Fact]
    public void Teleport_PawnCannotLandOnTheBackRank()
    {
        var (state, engine, _) = NewFakeGame(whiteSpells: SpellOrder(SpellRank.Teleport));
        engine.Fen = "8/8/8/8/8/8/P7/4K3 w - - 0 1";
        AdvanceMana(state, engine, Side.White, 2);

        Assert.Throws<InvalidOperationException>(() =>
            state.CastSpell(SpellRank.Teleport, new SpellTarget(Primary: Square.Parse("a2"), Secondary: Square.Parse("a8"))));
    }

    [Fact]
    public void Teleport_WhenItWouldLeaveOwnKingInCheck_ThrowsAndDoesNotConsumeManaOrCard()
    {
        var (state, engine, _) = NewFakeGame(whiteSpells: SpellOrder(SpellRank.Teleport));
        engine.Fen = "8/8/8/8/8/8/8/R3K2R w KQ - 0 1";
        AdvanceMana(state, engine, Side.White, 2);
        engine.InCheck = true;
        var fenBefore = state.ToFen();

        Assert.Throws<InvalidOperationException>(() =>
            state.CastSpell(SpellRank.Teleport, new SpellTarget(Primary: Square.Parse("a1"), Secondary: Square.Parse("a5"))));

        Assert.Equal(fenBefore, state.ToFen());
        Assert.Equal(2, state.ManaOf(Side.White));
        Assert.Contains(SpellRank.Teleport, state.SpellHandOf(Side.White));
    }

    [Fact]
    public void Execution_RemovesAnOpponentPawn_AndRejectsNonPawnTargets()
    {
        var (state, engine, _) = NewFakeGame(whiteSpells: SpellOrder(SpellRank.Execution));
        engine.Fen = "4k3/pppppppp/8/8/8/8/8/4K3 w - - 0 1";
        AdvanceMana(state, engine, Side.White, 3);

        Assert.Throws<InvalidOperationException>(
            () => state.CastSpell(SpellRank.Execution, new SpellTarget(Primary: Square.Parse("e8"))));

        state.CastSpell(SpellRank.Execution, new SpellTarget(Primary: Square.Parse("a7")));

        Assert.Null(FenBoard.PieceAt(state.ToFen(), Square.Parse("a7")));
    }

    [Fact]
    public void MindSwap_SwapsKingWithAnotherOwnPiece()
    {
        var (state, engine, _) = NewFakeGame(whiteSpells: SpellOrder(SpellRank.MindSwap));
        engine.Fen = "8/8/8/8/8/8/8/N3K3 w - - 0 1";
        AdvanceMana(state, engine, Side.White, 3);

        state.CastSpell(SpellRank.MindSwap, new SpellTarget(Primary: Square.Parse("a1")));

        Assert.Equal('K', FenBoard.PieceAt(state.ToFen(), Square.Parse("a1")));
        Assert.Equal('N', FenBoard.PieceAt(state.ToFen(), Square.Parse("e1")));
    }

    [Fact]
    public void MindSwap_WouldLeaveAPawnOnTheBackRank_Throws()
    {
        var (state, engine, _) = NewFakeGame(whiteSpells: SpellOrder(SpellRank.MindSwap));
        engine.Fen = "8/8/8/8/8/8/P7/4K3 w - - 0 1";
        AdvanceMana(state, engine, Side.White, 3);
        var fenBefore = state.ToFen();

        Assert.Throws<InvalidOperationException>(() =>
            state.CastSpell(SpellRank.MindSwap, new SpellTarget(Primary: Square.Parse("a2"))));

        Assert.Equal(fenBefore, state.ToFen());
    }

    [Fact]
    public void TimeFreeze_FreezesTwoSquaresForOpponentsNextTurn()
    {
        var (state, engine, _) = NewFakeGame(whiteSpells: SpellOrder(SpellRank.TimeFreeze));
        AdvanceMana(state, engine, Side.White, 3);

        state.CastSpell(SpellRank.TimeFreeze, new SpellTarget(Primary: Square.Parse("d4"), Secondary: Square.Parse("e4")));
        PlayThenOffer(state, engine, Dummy, [Move("d5", "d4", PieceKind.Pawn), Move("d5", "e5", PieceKind.Pawn)]);

        Assert.DoesNotContain(state.AvailableMoves, m => m.To == Square.Parse("d4"));
        Assert.Contains(state.AvailableMoves, m => m.To == Square.Parse("e5"));
    }

    [Fact]
    public void ExtraTurn_GrantsAnImmediateBonusTurnWithoutSwitchingSide_AndBlocksASecondSpellThatTurn()
    {
        var (state, engine, _) = NewFakeGame(whiteSpells: SpellOrder(SpellRank.ExtraTurn, SpellRank.Mend));
        AdvanceMana(state, engine, Side.White, 3);

        state.CastSpell(SpellRank.ExtraTurn, default);
        Assert.Throws<InvalidOperationException>(() => state.CastSpell(SpellRank.Mend, default));

        PlayThenOffer(state, engine, Dummy, [Dummy]);
        Assert.Equal(Side.White, state.SideToMove);
        Assert.Throws<InvalidOperationException>(() => state.CastSpell(SpellRank.Mend, default));

        PlayThenOffer(state, engine, Dummy, [Dummy]);
        Assert.Equal(Side.Black, state.SideToMove);
    }

    [Fact]
    public void ExtraTurn_WhenTheMoveEndsTheGame_GrantsNoBonusTurn()
    {
        var (state, engine, _) = NewFakeGame(whiteSpells: SpellOrder(SpellRank.ExtraTurn));
        AdvanceMana(state, engine, Side.White, 3);
        state.CastSpell(SpellRank.ExtraTurn, default);
        engine.EndResultAfterNextMove = new GameEndResult(GameEndReason.Checkmate, Side.White);

        PlayThenOffer(state, engine, Dummy, [Dummy]);

        Assert.True(state.IsGameOver);
        Assert.Equal(Side.Black, engine.SideToMove);
    }

    [Fact]
    public void Mana_GainedAtTheStartOfATurn_StopsAtThree()
    {
        var (state, engine, _) = NewFakeGame();

        for (var turn = 0; turn < 12; turn++)
            PlayThenOffer(state, engine, Dummy, [Dummy]);

        Assert.Equal(3, state.ManaOf(Side.White));
        Assert.Equal(3, state.ManaOf(Side.Black));
    }
}
