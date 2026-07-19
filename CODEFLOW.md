# iSolitaire code flow

This document explains the project as it stands after Phase 1: input and invalid-move stabilization. It is written for learning the current codebase, not as a claim that every release feature is complete.

## Current scope

The project is a Unity 6 (`6000.5.1f1`) 2D Klondike Solitaire prototype using URP 2D and Unity's Input System. The working Phase 1 branch is `agent/phase-1-input-stability`.

Implemented and verified so far:

- Creation, shuffle, and animated initial deal of a 52-card deck.
- Seven tableau piles with face-down and face-up cards.
- Valid face-up tableau stack dragging.
- Tableau rules: descending rank, alternating colours, and Kings only on empty piles.
- Top-card moves to foundation with Ace-first, same-suit ascending rules.
- Release-based double-click movement.
- Exact invalid-drop restoration, including positions, rotations, and sorting orders.
- Input locking while dealing, flipping an exposed card, or bouncing back an invalid drag.

Not completed yet: stock/waste gameplay, undo, hinting, gameplay UI, win screen, audio, responsive layout, and the WebGL release package. Those are deliberate later phases, not missing fixes from Phase 1.

## Project map

| Location | Purpose |
| --- | --- |
| `Assets/Scenes/SampleScene.unity` | Main scene with the board anchors, `GameManager`, `PlayerInput`, piles, and UI placeholders. |
| `Assets/Prefabs/Card.prefab` | Runtime card prefab with `SpriteRenderer`, `Card`, and collider used for pointer hit testing. |
| `Assets/Scripts/Card.cs` | Stores a card's rank, suit, face state, sprite state, and flip animation. |
| `Assets/Scripts/CardInputHandler.cs` | The single active pointer interaction path: press, thresholded drag, release/drop, double-click, and invalid-drop restoration. |
| `Assets/Scripts/GameManager.cs` | Owns the deck/pile models, initial deal, board move execution, and input locks. |
| `Assets/Resources/Sprites/CardSpriteSheet` | Card face sprites loaded by `GameManager`. |
| `ProjectSettings/ProjectSettings.asset` | Configured for **Input System Package (New)** only, avoiding the old `OnMouseDown` path. |

## Scene wiring

`GameManager` has serialized references to the card prefab, back sprite, stock/waste anchors, four foundation anchors, seven tableau anchors, and `CardInputHandler`. Keep these references intact when editing the scene or prefab.

The scene's `PlayerInput` sends the `Player/Click` action to `CardInputHandler.OnClick`. Unity's legacy mouse callbacks are no longer used by `Card`, so a pointer press has one owner instead of two competing input systems.

## Board data model

The visible cards are also the current board model:

- `stockPile` is a `Stack<GameObject>` used during setup. It is not yet the interactive stock/waste system.
- `tableauPiles[0..6]` are ordered bottom-to-top lists. A card stack begins at an index and continues to the list's final element.
- `foundationPiles[0..3]` are ordered bottom-to-top lists.
- `topCards` is a legacy cache of each tableau column's last card. The tableau lists are the authoritative source of truth.
- Each `Card` stores `value` (`1` through `13`), `suit` (`C`, `D`, `S`, or `H`), and `isFaceUp`.

The code treats Hearts and Diamonds as red; Clubs and Spades as black.

## Startup and opening deal

```text
Unity scene loads
  -> GameManager.Start()
     -> create seven empty tableau lists and four empty foundation lists
     -> LoadCardFaces()
     -> CreateDeck()             (instantiate 52 face-down card prefabs)
     -> ShuffleDeck()            (Fisher-Yates, then push to stockPile)
     -> DealCards() coroutine
        -> acquire input lock
        -> deal 1, 2, 3, ... 7 cards across the tableau columns
        -> animate each card into position and record it in tableauPiles
        -> flip the top card of each column face up
        -> release input lock
```

`Card.SetCard` establishes a known face-down state and resets the transform rotation. `Card.FlipCardRoutine` rotates halfway, swaps the sprite and `isFaceUp` value, then rotates back to zero. Its `try/finally` guarantees that a completed or interrupted routine does not leave the card rotated or marked as animating.

## Pointer, drag, and drop flow

```text
Pointer press
  -> CardInputHandler.OnClick(performed)
  -> BeginPointerInteraction()
     -> reject interaction if GameManager is locked or a bounce is running
     -> find the highest-sorting, face-up card under the pointer
     -> remember it as selected; remember press position and time

Update while pointer remains held
  -> when movement reaches 10 pixels: BeginDrag()
     -> GameManager.GetStackFromCard()
     -> validate the selected card's full tableau tail
     -> snapshot every card's position, rotation, sorting order, and stack offset
     -> place the dragged stack above the board at sorting orders 1000+
  -> update all dragged cards to follow the pointer

Pointer release
  -> CardInputHandler.OnClick(canceled)
  -> EndPointerInteraction()
     -> if dragging, try drop targets in this order:
        1. foundation anchor
        2. empty tableau anchor
        3. exposed tableau card
     -> successful move: GameManager updates the model and layout
     -> invalid move: bounce stack to the exact snapshots, then restore sorting order
     -> non-drag release: optionally count as a double-click
```

The extra `Mouse.current.leftButton.isPressed` check in `Update` prevents the old bug where a drag could begin after the pointer was already released.

## Rule checks currently used

`GameManager.GetStackFromCard` only returns a stack when every card in it is face up, not animating, in strict descending rank order, and alternating in colour. This prevents an invalid sequence or a face-down card from becoming draggable.

For a non-empty tableau target, `MoveStackToTableau` requires:

```text
moving bottom card rank == target rank - 1
and moving bottom card colour != target colour
```

For an empty tableau target, `TryMoveStackToEmptyTableau` requires a valid stack whose first card is a King (`13`). It also checks that the requested stack is the exact tail of its source pile, so a move cannot accidentally remove cards from the middle of a tableau list.

Foundation moves require an exposed top tableau card. An empty foundation accepts an Ace; a non-empty foundation accepts only the same suit at exactly one rank higher.

## Invalid-drop restoration and rendering order

Before a drag starts, `CardInputHandler` records a `DragSnapshot` for every card in the stack:

- exact world position;
- local rotation;
- `SpriteRenderer.sortingOrder`;
- offset from the bottom card.

While dragging, the cards receive temporary sorting orders from `1000` upward so they render above every board element. If no destination accepts the move, `BounceBackStackCoroutine` animates the whole stack back to its snapshots, restores the recorded rotations and sorting orders, resets the interaction state, and unlocks input. This is why repeated invalid moves should not corrupt draw order or card placement.

## Input locking and animation safety

`GameManager` has a reference-counted lock (`AcquireInputLock` / `ReleaseInputLock`). `CardInputHandler` refuses new pointer interactions while `IsInputLocked` is true. Locks are used for:

- the opening deal;
- flipping a newly exposed face-down card;
- invalid-drop bounce-back restoration.

Separately, `Card.IsAnimating` protects an individual flip routine. A card cannot be picked up while it is flipping.

## Double-click flow

A release that did not become a drag may form a double-click when the same card is clicked twice within 0.3 seconds. `GameManager.HandleCardDoubleClick` attempts:

1. a legal foundation move;
2. otherwise a legal tableau move.

The thresholded drag path and release-based double-click flow share one input handler, so they no longer compete with legacy `Card.OnMouseDown` code.

## Phase 1 changes

### `Card.cs`

- Removed legacy pointer handling from the card component.
- Added the `IsAnimating` state and a guarded flip routine.
- Reset rotation after each flip instead of accumulating visual state.
- Added XML comments that explain the card lifecycle and animation responsibilities.

### `CardInputHandler.cs`

- Made it the only active input path through `PlayerInput`.
- Added a pixel drag threshold and a check that the mouse is still held before starting a drag.
- Added deterministic topmost-card hit testing.
- Added full-stack drag snapshots and stable invalid-move bounce-back.
- Ensured temporary drag sorting is always restored.
- Added function-level XML comments for the input state machine.

### `GameManager.cs`

- Added reference-counted input locking around the deal and exposed-card flips.
- Strengthened stack validation and source-tail validation.
- Made tableau and foundation drag methods return success/failure so the input handler can decide whether to restore a rejected drag.
- Kept the table model, visual positions, top-card cache, and sorting order synchronized after valid moves.
- Added function-level XML comments explaining the coordination responsibilities and legacy areas.

### Scene/project configuration

- Updated the card prefab to support the single Input System path.
- Changed Player Settings from `Both` to `Input System Package (New)` to eliminate duplicate legacy mouse input.

## Verification completed

- `dotnet build Assembly-CSharp.csproj --no-restore` completed with 0 warnings and 0 errors after the Phase 1 implementation.
- The requested Unity Play Mode checklist was manually tested by the project owner and reported working: deal, valid and invalid tableau moves, King-to-empty behavior, auto-flips, foundation moves, double-click behavior, and repeated invalid drop restoration.

## Deliberate follow-up work

Phase 2 will turn the setup-only `stockPile` and `wastePileTransform` into a real draw-one stock/waste loop with recycling. Phase 3 will centralize remaining rules and reduce the few legacy move helpers still in `GameManager`. Phases 4 onward add undo, UI, hints, win flow, WebGL polish, and release documentation.

## Recommended reading order

1. Read `Card.cs` to understand a single card's state and flip animation.
2. Read `CardInputHandler.cs` from `OnClick` through `EndPointerInteraction` to follow the pointer state machine.
3. Read `GameManager.GetStackFromCard`, `MoveStackToTableau`, `TryMoveStackToEmptyTableau`, and `TryMoveToFoundationByDrag` to see move validation and execution.
4. Read `GameManager.DealCards` last to understand how the board begins.

This order follows the normal runtime path: card state -> pointer input -> legal move -> board update.
