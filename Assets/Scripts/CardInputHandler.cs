using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The sole owner of mouse interaction for cards. It distinguishes click, double-click,
/// drag, valid drop, and invalid-drop restoration without changing the game model itself.
/// </summary>
public class CardInputHandler : MonoBehaviour
{
    private const float DragThresholdPixels = 10f;
    private const float DoubleClickThreshold = 0.3f;
    private const float BounceSpeed = 20f;
    private const int DragSortingOrder = 1000;

    public GameManager gameManager;

    private readonly List<GameObject> draggedStack = new List<GameObject>();
    private readonly List<DragSnapshot> dragSnapshots = new List<DragSnapshot>();

    private Camera mainCamera;
    private Card selectedCard;
    private Card lastClickedCard;
    private float lastClickTime = -1f;
    private Vector2 pointerDownPosition;
    private Vector3 pointerOffsetFromCard;
    private bool pointerIsDown;
    private bool pointerMovedBeyondThreshold;
    private bool isDragging;
    private bool isBouncing;
    private bool bounceOwnsInputLock;

    /// <summary>Exact visual state captured before a stack is lifted for dragging.</summary>
    private sealed class DragSnapshot
    {
        public GameObject CardObject;
        public Vector3 Position;
        public Quaternion Rotation;
        public int SortingOrder;
        public Vector3 OffsetFromBase;
    }

    /// <summary>Caches the scene camera used to convert pointer coordinates to board coordinates.</summary>
    void Awake()
    {
        mainCamera = Camera.main;
    }

    /// <summary>Restores an in-flight drag and releases a lock if the handler is disabled mid-animation.</summary>
    void OnDisable()
    {
        if (isDragging || isBouncing)
        {
            RestoreDragSnapshots();
        }

        if (bounceOwnsInputLock && gameManager != null)
        {
            gameManager.ReleaseInputLock();
            bounceOwnsInputLock = false;
        }

        ResetInteractionState();
    }

    /// <summary>
    /// PlayerInput event entry point. A performed event begins a press and a canceled event resolves release.
    /// </summary>
    public void OnClick(InputAction.CallbackContext context)
    {
        if (context.performed)
        {
            BeginPointerInteraction();
        }
        else if (context.canceled)
        {
            EndPointerInteraction();
        }
    }

    /// <summary>Starts a drag only while the button remains pressed, then follows the pointer each frame.</summary>
    void Update()
    {
        if (!pointerIsDown || selectedCard == null || isBouncing || Mouse.current == null)
        {
            return;
        }

        // The action's canceled callback owns release handling. This additional check
        // prevents a stale selection from ever beginning a drag after mouse-up.
        if (!Mouse.current.leftButton.isPressed)
        {
            return;
        }

        Vector2 currentPointerPosition = Mouse.current.position.ReadValue();
        if (!pointerMovedBeyondThreshold &&
            Vector2.Distance(currentPointerPosition, pointerDownPosition) > DragThresholdPixels)
        {
            pointerMovedBeyondThreshold = true;
            BeginDrag(currentPointerPosition);
        }

        if (isDragging)
        {
            UpdateDraggedCardPositions(currentPointerPosition);
        }
    }

    /// <summary>Captures the topmost eligible face-up card under the pressed pointer.</summary>
    private void BeginPointerInteraction()
    {
        if (gameManager == null || gameManager.IsInputLocked || isBouncing || Mouse.current == null)
        {
            return;
        }

        pointerDownPosition = Mouse.current.position.ReadValue();
        selectedCard = FindTopmostFaceUpCard(ScreenToWorldPoint(pointerDownPosition));
        if (selectedCard == null)
        {
            return;
        }

        pointerIsDown = true;
        pointerMovedBeyondThreshold = false;
        isDragging = false;
    }

    /// <summary>Resolves a release as a drop, bounce-back, or click without leaving stale selection state.</summary>
    private void EndPointerInteraction()
    {
        if (!pointerIsDown)
        {
            return;
        }

        pointerIsDown = false;

        if (selectedCard == null)
        {
            ResetInteractionState();
            return;
        }

        if (isDragging && draggedStack.Count > 0)
        {
            Vector2 releasePosition = Mouse.current != null
                ? Mouse.current.position.ReadValue()
                : pointerDownPosition;
            bool moveSucceeded = TryResolveDrop(ScreenToWorldPoint(releasePosition));
            if (moveSucceeded)
            {
                ResetInteractionState();
            }
            else
            {
                StartCoroutine(BounceBackStackCoroutine());
            }

            return;
        }

        if (!pointerMovedBeyondThreshold && !gameManager.IsInputLocked)
        {
            HandleClickRelease(selectedCard);
        }

        ResetInteractionState();
    }

    /// <summary>Validates and snapshots the selected tableau tail before raising it above the board.</summary>
    private void BeginDrag(Vector2 pointerPosition)
    {
        if (gameManager.IsInputLocked)
        {
            return;
        }

        draggedStack.Clear();
        draggedStack.AddRange(gameManager.GetStackFromCard(selectedCard));
        if (draggedStack.Count == 0)
        {
            return;
        }

        lastClickedCard = null;
        lastClickTime = -1f;
        dragSnapshots.Clear();

        Vector3 basePosition = draggedStack[0].transform.position;
        Vector3 pointerWorldPosition = ScreenToWorldPoint(pointerPosition);
        pointerOffsetFromCard = basePosition - pointerWorldPosition;

        for (int i = 0; i < draggedStack.Count; i++)
        {
            GameObject cardObject = draggedStack[i];
            SpriteRenderer renderer = cardObject.GetComponent<SpriteRenderer>();
            dragSnapshots.Add(new DragSnapshot
            {
                CardObject = cardObject,
                Position = cardObject.transform.position,
                Rotation = cardObject.transform.rotation,
                SortingOrder = renderer.sortingOrder,
                OffsetFromBase = cardObject.transform.position - basePosition
            });

            renderer.sortingOrder = DragSortingOrder + i;
        }

        isDragging = true;
    }

    /// <summary>Keeps the dragged stack's original relative offsets while following the pointer.</summary>
    private void UpdateDraggedCardPositions(Vector2 pointerPosition)
    {
        Vector3 pointerWorldPosition = ScreenToWorldPoint(pointerPosition);
        Vector3 targetBasePosition = pointerWorldPosition + pointerOffsetFromCard;

        for (int i = 0; i < dragSnapshots.Count; i++)
        {
            dragSnapshots[i].CardObject.transform.position =
                targetBasePosition + dragSnapshots[i].OffsetFromBase;
        }
    }

    /// <summary>Checks drop targets in Solitaire priority order: foundation, empty tableau, then tableau card.</summary>
    private bool TryResolveDrop(Vector3 pointerWorldPosition)
    {
        Collider2D[] hits = Physics2D.OverlapPointAll(pointerWorldPosition);

        if (draggedStack.Count == 1)
        {
            foreach (Collider2D hit in hits)
            {
                if (hit.CompareTag("Foundation") && TryGetPileIndex(hit.name, out int foundationIndex))
                {
                    return gameManager.TryMoveToFoundationByDrag(selectedCard, foundationIndex);
                }
            }
        }

        foreach (Collider2D hit in hits)
        {
            if (!hit.CompareTag("Tableau") || !TryGetPileIndex(hit.name, out int tableauIndex))
            {
                continue;
            }

            if (tableauIndex >= 0 && tableauIndex < gameManager.tableauPiles.Length &&
                gameManager.tableauPiles[tableauIndex].Count == 0 && selectedCard.value == 13)
            {
                return gameManager.TryMoveStackToEmptyTableau(draggedStack, tableauIndex);
            }
        }

        Card targetCard = FindBestTableauTarget(hits);
        return targetCard != null && gameManager.MoveStackToTableau(draggedStack, targetCard);
    }

    /// <summary>Returns the highest rendered valid tableau target among colliders under the pointer.</summary>
    private Card FindBestTableauTarget(Collider2D[] hits)
    {
        Card bestTarget = null;
        int bestSortingOrder = int.MinValue;

        foreach (Collider2D hit in hits)
        {
            Card potentialTarget = hit.GetComponent<Card>();
            if (potentialTarget == null || draggedStack.Contains(potentialTarget.gameObject) ||
                !gameManager.IsTopTableauCard(potentialTarget) ||
                !CanPlaceOnTableau(selectedCard, potentialTarget))
            {
                continue;
            }

            int sortingOrder = potentialTarget.GetComponent<SpriteRenderer>().sortingOrder;
            if (sortingOrder > bestSortingOrder)
            {
                bestSortingOrder = sortingOrder;
                bestTarget = potentialTarget;
            }
        }

        return bestTarget;
    }

    /// <summary>Applies the descending, alternating-colour rule for a tableau destination.</summary>
    private static bool CanPlaceOnTableau(Card movingCard, Card targetCard)
    {
        if (!movingCard.isFaceUp || !targetCard.isFaceUp)
        {
            return false;
        }

        bool movingCardIsRed = movingCard.suit == "H" || movingCard.suit == "D";
        bool targetCardIsRed = targetCard.suit == "H" || targetCard.suit == "D";
        return movingCardIsRed != targetCardIsRed && movingCard.value == targetCard.value - 1;
    }

    /// <summary>Turns two quick releases on the same card into one predictable auto-move attempt.</summary>
    private void HandleClickRelease(Card card)
    {
        float currentTime = Time.unscaledTime;
        bool isDoubleClick = lastClickedCard == card &&
                             currentTime - lastClickTime <= DoubleClickThreshold;

        if (isDoubleClick)
        {
            lastClickedCard = null;
            lastClickTime = -1f;
            gameManager.HandleCardDoubleClick(card);
            return;
        }

        lastClickedCard = card;
        lastClickTime = currentTime;
    }

    /// <summary>Animates an invalid stack back to its exact captured state while input is locked.</summary>
    private IEnumerator BounceBackStackCoroutine()
    {
        isDragging = false;
        isBouncing = true;
        bounceOwnsInputLock = true;
        gameManager.AcquireInputLock();

        bool anyCardIsMoving = true;
        while (anyCardIsMoving)
        {
            anyCardIsMoving = false;
            for (int i = 0; i < dragSnapshots.Count; i++)
            {
                DragSnapshot snapshot = dragSnapshots[i];
                Transform cardTransform = snapshot.CardObject.transform;
                cardTransform.position = Vector3.MoveTowards(
                    cardTransform.position,
                    snapshot.Position,
                    BounceSpeed * Time.deltaTime);

                if (cardTransform.position != snapshot.Position)
                {
                    anyCardIsMoving = true;
                }
            }

            yield return null;
        }

        RestoreDragSnapshots();
        gameManager.ReleaseInputLock();
        bounceOwnsInputLock = false;
        ResetInteractionState();
    }

    /// <summary>Restores every dragged card's original position, rotation, and sorting order.</summary>
    private void RestoreDragSnapshots()
    {
        foreach (DragSnapshot snapshot in dragSnapshots)
        {
            if (snapshot.CardObject == null)
            {
                continue;
            }

            snapshot.CardObject.transform.position = snapshot.Position;
            snapshot.CardObject.transform.rotation = snapshot.Rotation;
            snapshot.CardObject.GetComponent<SpriteRenderer>().sortingOrder = snapshot.SortingOrder;
        }
    }

    /// <summary>Chooses the face-up card with the highest sorting order at a board position.</summary>
    private Card FindTopmostFaceUpCard(Vector3 worldPosition)
    {
        Card topCard = null;
        int topSortingOrder = int.MinValue;

        foreach (Collider2D hit in Physics2D.OverlapPointAll(worldPosition))
        {
            Card card = hit.GetComponent<Card>();
            if (card == null || !card.isFaceUp || card.IsAnimating)
            {
                continue;
            }

            int sortingOrder = card.GetComponent<SpriteRenderer>().sortingOrder;
            if (sortingOrder > topSortingOrder)
            {
                topSortingOrder = sortingOrder;
                topCard = card;
            }
        }

        return topCard;
    }

    /// <summary>Maps screen pixels to the board's z=0 plane.</summary>
    private Vector3 ScreenToWorldPoint(Vector2 screenPosition)
    {
        float distanceFromCamera = -mainCamera.transform.position.z;
        Vector3 worldPosition = mainCamera.ScreenToWorldPoint(
            new Vector3(screenPosition.x, screenPosition.y, distanceFromCamera));
        worldPosition.z = 0f;
        return worldPosition;
    }

    /// <summary>Reads the numeric suffix from names such as TableauPile_3 or FoundationPile_1.</summary>
    private static bool TryGetPileIndex(string objectName, out int pileIndex)
    {
        pileIndex = -1;
        int separatorIndex = objectName.LastIndexOf('_');
        return separatorIndex >= 0 &&
               int.TryParse(objectName.Substring(separatorIndex + 1), out pileIndex);
    }

    /// <summary>Clears temporary pointer state after an auto-move or other externally completed move.</summary>
    public void ClearSelection()
    {
        ResetInteractionState();
    }

    /// <summary>Returns the handler to an idle state without altering the card model.</summary>
    private void ResetInteractionState()
    {
        selectedCard = null;
        pointerIsDown = false;
        pointerMovedBeyondThreshold = false;
        isDragging = false;
        isBouncing = false;
        draggedStack.Clear();
        dragSnapshots.Clear();
    }
}
