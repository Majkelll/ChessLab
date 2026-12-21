using ChessLab.Core.ArcaneChess;
using ChessLab.Core.Chess;

namespace ChessLab.Core.Games;

public enum GameActionKind
{
    Move,
    SelectPieceKind,
    SelectReroll,
    CastSpell,
    SubmitBid,
    DraftPick,
    DraftPass,
    PlacePiece,
    UnplacePiece,
}

public sealed record GameAction(
    GameActionKind Kind,
    Square? From = null,
    Square? To = null,
    PieceKind? PromoteTo = null,
    PieceKind? SelectedKind = null,
    IReadOnlyList<int>? Slots = null,
    SpellRank? Spell = null,
    SpellTarget? Target = null,
    int? Amount = null)
{
    public static GameAction MovePiece(Square from, Square to, PieceKind? promoteTo = null,
        IReadOnlyList<int>? rerollSlots = null) =>
        new(GameActionKind.Move, From: from, To: to, PromoteTo: promoteTo, Slots: rerollSlots);

    public static GameAction SelectPieceKind(PieceKind kind) =>
        new(GameActionKind.SelectPieceKind, SelectedKind: kind);

    public static GameAction SelectReroll(IReadOnlyList<int> slots) =>
        new(GameActionKind.SelectReroll, Slots: slots);

    public static GameAction CastSpell(SpellRank spell, SpellTarget target) =>
        new(GameActionKind.CastSpell, Spell: spell, Target: target);

    public static GameAction SubmitBid(int amount) => new(GameActionKind.SubmitBid, Amount: amount);

    public static GameAction DraftPick(PieceKind kind) => new(GameActionKind.DraftPick, SelectedKind: kind);

    public static GameAction DraftPass() => new(GameActionKind.DraftPass);

    public static GameAction PlacePiece(PieceKind kind, Square square) =>
        new(GameActionKind.PlacePiece, To: square, SelectedKind: kind);

    public static GameAction UnplacePiece(Square square) => new(GameActionKind.UnplacePiece, To: square);
}
