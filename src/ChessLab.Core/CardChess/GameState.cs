using ChessLab.Core.Chess;
using ChessLab.Core.Games;

namespace ChessLab.Core.CardChess;

public sealed class GameState : IGameEngineState<GameState>
{
    public const int StartingHp = 3;
    public const int HandSize = 5;
    public const int MaxRerollSelection = 2;

    public static IReadOnlyList<PieceKind> StartingHand { get; } =
        [PieceKind.Pawn, PieceKind.Pawn, PieceKind.Pawn, PieceKind.Knight, PieceKind.Knight];

    private static readonly PieceKind[] AllKinds = Enum.GetValues<PieceKind>();

    private readonly IChessRulesEngine engine;
    private readonly Dictionary<Side, List<PieceKind>> hands;
    private readonly Dictionary<Side, int> hp;
    private readonly Dictionary<Side, List<int>> pendingRerolls;
    private readonly List<ChessMove> moveHistory = [];
    private ICardDealer dealer;
    private GameEndResult? forcedResult;

    public Clock Clock { get; }
    public IReadOnlyList<ChessMove> MoveHistory => moveHistory;
    public IReadOnlyList<ChessMove> AvailableMoves { get; private set; } = [];

    public bool FreeMove { get; private set; }

    public Side SideToMove => engine.SideToMove;
    public GameEndResult? EndResult => forcedResult ?? DecisiveEngineResult();
    public bool IsGameOver => EndResult is not null;

    public int HpOf(Side side) => hp[side];
    public IReadOnlyList<PieceKind> HandOf(Side side) => hands[side];

    public IReadOnlyList<int> PendingRerollOf(Side side) => pendingRerolls[side];

    public string ToFen() => engine.ToFen();

    public IReadOnlyList<string> MoveNotations => [.. MoveHistory.Select(move => move.San)];

    public string PositionText => ToFen();

    public IReadOnlyList<Side> SidesOnTheClock => [SideToMove];

    public GameState(IChessRulesEngine engine, Clock clock, ICardDealer dealer,
        IReadOnlyList<PieceKind>? whiteHand = null, IReadOnlyList<PieceKind>? blackHand = null)
    {
        this.engine = engine;
        this.dealer = dealer;
        Clock = clock;
        hp = new Dictionary<Side, int> { [Side.White] = StartingHp, [Side.Black] = StartingHp };
        hands = new Dictionary<Side, List<PieceKind>>
        {
            [Side.White] = [.. ValidHand(whiteHand ?? StartingHand)],
            [Side.Black] = [.. ValidHand(blackHand ?? StartingHand)],
        };
        pendingRerolls = new Dictionary<Side, List<int>> { [Side.White] = [], [Side.Black] = [] };

        ReplaceCardsOfLostPieces();
        BeginTurn();
    }

    private GameState(GameState source)
    {
        engine = source.engine.Clone();
        dealer = source.dealer.Clone();
        Clock = source.Clock.Clone();
        hands = source.hands.ToDictionary(entry => entry.Key, entry => entry.Value.ToList());
        hp = new Dictionary<Side, int>(source.hp);
        pendingRerolls = source.pendingRerolls.ToDictionary(entry => entry.Key, entry => entry.Value.ToList());
        moveHistory.AddRange(source.moveHistory);
        forcedResult = source.forcedResult;
        AvailableMoves = source.AvailableMoves;
        FreeMove = source.FreeMove;
    }

    public GameState Clone() => new(this);

    public void Reseed(int seed)
    {
        dealer = RandomCardDealer.For(seed);
        pendingRerolls[Side.White].Clear();
        pendingRerolls[Side.Black].Clear();
        RefreshAvailableMoves();
    }

    public static GameState Deal(IChessRulesEngine engine, Clock clock, int? seed = null) =>
        new(engine, clock, RandomCardDealer.For(seed));

    private static IReadOnlyList<PieceKind> ValidHand(IReadOnlyList<PieceKind> hand) =>
        hand.Count == HandSize
            ? hand
            : throw new ArgumentException($"A hand holds exactly {HandSize} cards.", nameof(hand));

    public IReadOnlyList<PieceKind> KindsOnBoard(Side side)
    {
        var fen = engine.ToFen();
        return [.. AllKinds.Where(kind => FenBoard.HasPiece(fen, side, kind))];
    }

    private PieceKind DrawCard(Side side) => dealer.Draw(side, KindsOnBoard(side));

    private void ReplaceCardsOfLostPieces()
    {
        foreach (var side in (Side[])[Side.White, Side.Black])
        {
            var onBoard = KindsOnBoard(side);
            var hand = hands[side];
            for (var slot = 0; slot < hand.Count; slot++)
            {
                if (onBoard.Contains(hand[slot]))
                    continue;

                hand[slot] = dealer.Draw(side, onBoard);
                pendingRerolls[side].Remove(slot);
            }
        }
    }

    public void AdjustHp(Side side, int delta) => hp[side] = Math.Clamp(hp[side] + delta, 0, StartingHp);

    public void ReplaceHandCardNow(Side side, int slot)
    {
        if (slot < 0 || slot >= hands[side].Count)
            throw new ArgumentException($"There is no card in slot {slot}.", nameof(slot));

        hands[side][slot] = DrawCard(side);
        pendingRerolls[side].Remove(slot);
        if (side == SideToMove)
            RefreshAvailableMoves();
    }

    public void ApplyExternalFenEdit(Func<string, string> edit)
    {
        var previousFen = engine.ToFen();
        var previousMover = engine.SideToMove;
        engine.LoadPosition(edit(previousFen));

        if (engine.IsInCheck(previousMover) && engine.SideToMove == previousMover)
        {
            engine.LoadPosition(previousFen);
            throw new InvalidOperationException("This would leave your own king in check.");
        }

        ReplaceCardsOfLostPieces();

        if (engine.SideToMove != previousMover)
            BeginTurn();
        else
            RefreshAvailableMoves();
    }

    public void SelectCardsForReroll(IReadOnlyList<int> slots)
    {
        EnsureNotOver();

        var side = SideToMove;

        if (slots.Count > MaxRerollSelection)
            throw new ArgumentException($"Can only mark up to {MaxRerollSelection} cards for reroll.", nameof(slots));

        if (slots.Distinct().Count() != slots.Count)
            throw new ArgumentException("Cannot mark the same card twice.", nameof(slots));

        if (slots.Any(slot => slot < 0 || slot >= hands[side].Count))
            throw new ArgumentException("Can only mark cards that are currently in hand.", nameof(slots));

        pendingRerolls[side] = [.. slots.Order()];
        RefreshAvailableMoves();
    }

    private bool IsMarked(Side side, int slot) => pendingRerolls[side].Contains(slot);

    private IEnumerable<PieceKind> PlayableKindsOf(Side side) =>
        hands[side].Where((_, slot) => !IsMarked(side, slot));

    private void BeginTurn()
    {
        FreeMove = false;
        RefreshAvailableMoves();
    }

    private void RefreshAvailableMoves()
    {
        if (IsGameOver)
        {
            AvailableMoves = [];
            return;
        }

        var mover = SideToMove;
        var everyMove = engine.LegalMoves();
        var legal = everyMove.Where(m => m.CapturedPiece != PieceKind.King).ToArray();

        if (legal.Length == 0)
        {
            forcedResult = NoMoveResult(mover, canTakeTheKing: everyMove.Count > 0);
            AvailableMoves = [];
            return;
        }

        if (FreeMove)
        {
            AvailableMoves = legal;
            return;
        }

        if (legal.Any(m => hands[mover].Contains(m.Piece)))
        {
            var playable = PlayableKindsOf(mover).ToHashSet();
            AvailableMoves = [.. legal.Where(m => playable.Contains(m.Piece))];
            return;
        }

        hp[mover]--;
        if (hp[mover] <= 0)
        {
            forcedResult = new GameEndResult(GameEndReason.HpDepleted, mover.Opposite());
            AvailableMoves = [];
            return;
        }

        FreeMove = true;
        AvailableMoves = legal;
    }

    private GameEndResult NoMoveResult(Side mover, bool canTakeTheKing)
    {
        if (canTakeTheKing)
            return new GameEndResult(GameEndReason.Checkmate, mover);

        var reason = engine.IsInCheck(mover) ? GameEndReason.Checkmate : GameEndReason.Stalemate;
        return new GameEndResult(reason, mover.Opposite());
    }

    public ChessMove MakeMove(Square from, Square to, PieceKind? promoteTo, TimeSpan elapsed)
    {
        EnsureNotOver();

        var mover = SideToMove;

        ChessMove? match = null;
        foreach (var candidate in AvailableMoves)
        {
            if (candidate.From == from && candidate.To == to && candidate.PromoteTo == promoteTo)
            {
                match = candidate;
                break;
            }
        }

        if (match is null)
            throw new InvalidOperationException($"{from}-{to} is not a legal move right now.");

        var applied = match.Value;
        var usedSlot = FreeMove ? -1 : PlayedSlot(mover, applied.Piece);

        engine.ApplyMove(applied);
        moveHistory.Add(applied);

        if (usedSlot >= 0)
            hands[mover][usedSlot] = DrawCard(mover);

        foreach (var slot in pendingRerolls[mover])
            hands[mover][slot] = DrawCard(mover);

        pendingRerolls[mover].Clear();
        ReplaceCardsOfLostPieces();

        Clock.Deduct(mover, elapsed);
        if (!IsGameOver)
            Clock.ApplyIncrement(mover);

        BeginTurn();

        return applied;
    }

    private int PlayedSlot(Side side, PieceKind kind)
    {
        for (var slot = 0; slot < hands[side].Count; slot++)
        {
            if (hands[side][slot] == kind && !IsMarked(side, slot))
                return slot;
        }

        throw new InvalidOperationException($"No unmarked {kind} card in hand.");
    }

    public void Resign(Side side)
    {
        EnsureNotOver();
        engine.Resign(side);
    }

    public void EndBecauseBotUnavailable(Side? winner)
    {
        EnsureNotOver();
        forcedResult = new GameEndResult(GameEndReason.BotUnavailable, winner);
    }

    public void DeclareTimeoutIfFlagged()
    {
        if (IsGameOver)
            return;

        if (Clock.IsFlagged(SideToMove))
            engine.DeclareTimeout(SideToMove);
    }

    private GameEndResult? DecisiveEngineResult() =>
        engine.EndResult is { Reason: GameEndReason.Stalemate } stalemate
            ? stalemate with { Winner = engine.SideToMove.Opposite() }
            : engine.EndResult;

    private void EnsureNotOver()
    {
        if (IsGameOver)
            throw new InvalidOperationException("The game has already ended.");
    }
}
