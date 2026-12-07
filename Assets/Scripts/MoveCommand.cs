using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Identifies which board region owns a card pile.
/// </summary>
public enum PileType
{
    Stock,
    Waste,
    Tableau,
    Foundation
}

/// <summary>
/// Command-pattern record of a single reversible Klondike Solitaire move.
/// Stores enough state (moved cards, source/target piles, flipped card, and previous score)
/// so <see cref="GameManager"/> can accurately undo any move, draw, or recycle.
/// </summary>
public sealed class MoveCommand
{
    public PileType SourceType { get; }
    public int SourceIndex { get; }
    public PileType TargetType { get; }
    public int TargetIndex { get; }
    public List<GameObject> Cards { get; }
    public Card FlippedSourceCard { get; set; }
    public int PreviousScore { get; }
    public bool IsRecycle { get; }

    public MoveCommand(
        PileType sourceType,
        int sourceIndex,
        PileType targetType,
        int targetIndex,
        List<GameObject> cards,
        int previousScore,
        bool isRecycle = false)
    {
        SourceType = sourceType;
        SourceIndex = sourceIndex;
        TargetType = targetType;
        TargetIndex = targetIndex;
        Cards = cards != null ? new List<GameObject>(cards) : new List<GameObject>();
        PreviousScore = previousScore;
        IsRecycle = isRecycle;
    }
}
