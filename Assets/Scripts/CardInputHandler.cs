using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>
/// Owns all pointer and keyboard input for Solitaire:
/// Stock click/recycle, Waste/Tableau/Foundation drag-and-drop,
/// double-click and right-click auto-move, drop-target hover highlighting,
/// smooth bounce-back on invalid drops, and Ctrl/Cmd+Z undo.
/// </summary>
public class CardInputHandler : MonoBehaviour
{
    private const float BaseDragThresholdPixels = 10f;
    private const float DoubleClickThreshold = 0.35f;
    private const float BounceSpeed = 24f;
    private const int DragSortingOrder = 1000;

    private static readonly Color CardHighlightColor = new Color(0.82f, 1f, 0.86f, 1f);
    private static readonly Color EmptySlotHighlightColor = new Color(0.65f, 1f, 0.75f, 0.65f);

    public GameManager gameManager;

    private readonly List<GameObject> draggedStack = new List<GameObject>();
    private readonly List<DragSnapshot> dragSnapshots = new List<DragSnapshot>();
    private readonly List<RaycastResult> uiRaycastResults = new List<RaycastResult>();

    private Camera mainCamera;
    private Card selectedCard;
    private Card lastClickedCard;
    private float lastClickTime = -1f;
    private Vector2 pointerDownPosition;
    private Vector3 pointerOffsetFromCard;
    private bool pointerIsDown;
    private bool pointerDownOnStock;
    private bool pointerMovedBeyondThreshold;
    private bool isDragging;
    private bool isBouncing;
    private bool bounceOwnsInputLock;

    private SpriteRenderer highlightedRenderer;
    private Color highlightedOriginalColor;

    private sealed class DragSnapshot
    {
        public GameObject CardObject;
        public Vector3 Position;
        public Quaternion Rotation;
        public int SortingOrder;
        public Vector3 OffsetFromBase;
    }

    void Awake()
    {
        mainCamera = Camera.main;
    }

    void OnDisable()
    {
        ClearDropHighlight();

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
    /// PlayerInput event entry point for primary pointer click/drag.
    /// Desktop and mobile touch are both handled reliably in Update() via Touchscreen/Mouse.
    /// </summary>
    public void OnClick(InputAction.CallbackContext context)
    {
        // Handled uniformly in Update() for Mouse + Touchscreen WebGL reliability.
    }

    void Update()
    {
        if (gameManager == null)
        {
            return;
        }

        HandleKeyboardShortcuts();
        HandleRightClick();

        if (!TryGetPrimaryPointer(out Vector2 pointerPos, out bool isPressed, out bool wasPressed, out bool wasReleased))
        {
            return;
        }

        if (wasPressed && !pointerIsDown)
        {
            BeginPointerInteraction(pointerPos);
        }

        if (pointerIsDown && isPressed && !isBouncing && !pointerDownOnStock && selectedCard != null)
        {
            float dragThreshold = Mathf.Clamp(Screen.width * 0.012f, BaseDragThresholdPixels, 28f);
            if (!pointerMovedBeyondThreshold &&
                Vector2.Distance(pointerPos, pointerDownPosition) > dragThreshold)
            {
                pointerMovedBeyondThreshold = true;
                BeginDrag(pointerPos);
            }

            if (isDragging)
            {
                UpdateDraggedCardPositions(pointerPos);
                UpdateDropHighlight(ScreenToWorldPoint(pointerPos));
            }
        }

        if (wasReleased && pointerIsDown)
        {
            EndPointerInteraction(pointerPos);
        }
    }

    private static bool TryGetPrimaryPointer(
        out Vector2 position,
        out bool isPressed,
        out bool wasPressedThisFrame,
        out bool wasReleasedThisFrame)
    {
        if (Touchscreen.current != null)
        {
            var touch = Touchscreen.current.primaryTouch;
            bool touchActive = touch.press.isPressed ||
                               touch.press.wasPressedThisFrame ||
                               touch.press.wasReleasedThisFrame;
            if (touchActive)
            {
                position = touch.position.ReadValue();
                isPressed = touch.press.isPressed;
                wasPressedThisFrame = touch.press.wasPressedThisFrame;
                wasReleasedThisFrame = touch.press.wasReleasedThisFrame;
                return true;
            }
        }

        if (Mouse.current != null)
        {
            position = Mouse.current.position.ReadValue();
            isPressed = Mouse.current.leftButton.isPressed;
            wasPressedThisFrame = Mouse.current.leftButton.wasPressedThisFrame;
            wasReleasedThisFrame = Mouse.current.leftButton.wasReleasedThisFrame;
            return true;
        }

        if (Pointer.current != null)
        {
            position = Pointer.current.position.ReadValue();
            isPressed = Pointer.current.press.isPressed;
            wasPressedThisFrame = Pointer.current.press.wasPressedThisFrame;
            wasReleasedThisFrame = Pointer.current.press.wasReleasedThisFrame;
            return true;
        }

        position = Vector2.zero;
        isPressed = false;
        wasPressedThisFrame = false;
        wasReleasedThisFrame = false;
        return false;
    }

    private void HandleKeyboardShortcuts()
    {
        if (Keyboard.current == null || gameManager.IsInputLocked)
        {
            return;
        }

        bool modifierHeld = Keyboard.current.leftCtrlKey.isPressed ||
                            Keyboard.current.rightCtrlKey.isPressed ||
                            Keyboard.current.leftCommandKey.isPressed ||
                            Keyboard.current.rightCommandKey.isPressed;

        if (modifierHeld && Keyboard.current.zKey.wasPressedThisFrame)
        {
            gameManager.UndoLastMove();
        }
    }

    private void HandleRightClick()
    {
        if (Mouse.current == null || !Mouse.current.rightButton.wasPressedThisFrame)
        {
            return;
        }

        if (gameManager.IsInputLocked || isDragging || isBouncing ||
            IsPointerOverUI(Mouse.current.position.ReadValue()))
        {
            return;
        }

        Vector3 worldPos = ScreenToWorldPoint(Mouse.current.position.ReadValue());
        Card card = FindTopmostFaceUpCard(worldPos);
        if (card != null)
        {
            gameManager.HandleCardRightClick(card);
        }
    }

    private void BeginPointerInteraction(Vector2 pointerPos)
    {
        if (gameManager == null || gameManager.IsInputLocked || isBouncing)
        {
            return;
        }

        pointerDownPosition = pointerPos;
        if (IsPointerOverUI(pointerDownPosition))
        {
            return;
        }

        Vector3 worldPos = ScreenToWorldPoint(pointerDownPosition);

        if (IsPointerOnStock(worldPos))
        {
            pointerIsDown = true;
            pointerDownOnStock = true;
            pointerMovedBeyondThreshold = false;
            selectedCard = null;
            return;
        }

        selectedCard = FindTopmostFaceUpCard(worldPos);
        if (selectedCard == null)
        {
            return;
        }

        pointerIsDown = true;
        pointerDownOnStock = false;
        pointerMovedBeyondThreshold = false;
        isDragging = false;
    }

    private void EndPointerInteraction(Vector2 releasePosition)
    {
        if (!pointerIsDown)
        {
            return;
        }

        pointerIsDown = false;
        ClearDropHighlight();

        if (pointerDownOnStock)
        {
            if (!gameManager.IsInputLocked)
            {
                gameManager.OnStockClicked();
            }
            ResetInteractionState();
            return;
        }

        if (selectedCard == null)
        {
            ResetInteractionState();
            return;
        }

        if (isDragging && draggedStack.Count > 0)
        {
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
            SpriteRenderer sr = cardObject.GetComponent<SpriteRenderer>();
            dragSnapshots.Add(new DragSnapshot
            {
                CardObject = cardObject,
                Position = cardObject.transform.position,
                Rotation = cardObject.transform.rotation,
                SortingOrder = sr.sortingOrder,
                OffsetFromBase = cardObject.transform.position - basePosition
            });

            sr.sortingOrder = DragSortingOrder + i;
        }

        isDragging = true;
    }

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

    private void UpdateDropHighlight(Vector3 pointerWorldPosition)
    {
        Collider2D[] hits = Physics2D.OverlapPointAll(pointerWorldPosition);
        SpriteRenderer newTarget = null;
        Color highlightColor = CardHighlightColor;

        if (draggedStack.Count == 1)
        {
            foreach (Collider2D hit in hits)
            {
                if (hit.CompareTag("Foundation") &&
                    TryGetPileIndex(hit.name, out int foundationIndex) &&
                    gameManager.CanPlaceOnFoundation(selectedCard, foundationIndex))
                {
                    newTarget = hit.GetComponent<SpriteRenderer>();
                    highlightColor = EmptySlotHighlightColor;
                    break;
                }
            }
        }

        if (newTarget == null)
        {
            foreach (Collider2D hit in hits)
            {
                if (hit.CompareTag("Tableau") &&
                    TryGetPileIndex(hit.name, out int tableauIndex) &&
                    tableauIndex >= 0 && tableauIndex < gameManager.tableauPiles.Length &&
                    gameManager.tableauPiles[tableauIndex].Count == 0 &&
                    gameManager.CanPlaceOnTableauColumn(selectedCard, tableauIndex))
                {
                    newTarget = hit.GetComponent<SpriteRenderer>();
                    highlightColor = EmptySlotHighlightColor;
                    break;
                }
            }
        }

        if (newTarget == null)
        {
            Card bestCard = FindBestTableauTarget(hits);
            if (bestCard != null)
            {
                newTarget = bestCard.GetComponent<SpriteRenderer>();
                highlightColor = CardHighlightColor;
            }
        }

        if (newTarget == highlightedRenderer)
        {
            return;
        }

        ClearDropHighlight();

        if (newTarget != null)
        {
            highlightedRenderer = newTarget;
            highlightedOriginalColor = newTarget.color;
            newTarget.color = highlightColor;
        }
    }

    private void ClearDropHighlight()
    {
        if (highlightedRenderer != null)
        {
            highlightedRenderer.color = highlightedOriginalColor;
            highlightedRenderer = null;
        }
    }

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

            int sortingOrder = potentialTarget.SortingOrder;
            if (sortingOrder > bestSortingOrder)
            {
                bestSortingOrder = sortingOrder;
                bestTarget = potentialTarget;
            }
        }

        return bestTarget;
    }

    private static bool CanPlaceOnTableau(Card movingCard, Card targetCard)
    {
        if (!movingCard.isFaceUp || !targetCard.isFaceUp)
        {
            return false;
        }

        return movingCard.IsRed != targetCard.IsRed && movingCard.value == targetCard.value - 1;
    }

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
                if (snapshot.CardObject == null) continue;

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

    private void RestoreDragSnapshots()
    {
        foreach (DragSnapshot snapshot in dragSnapshots)
        {
            if (snapshot.CardObject == null) continue;

            snapshot.CardObject.transform.position = snapshot.Position;
            snapshot.CardObject.transform.rotation = snapshot.Rotation;
            snapshot.CardObject.GetComponent<SpriteRenderer>().sortingOrder = snapshot.SortingOrder;
        }
    }

    private bool IsPointerOnStock(Vector3 worldPosition)
    {
        if (gameManager.stockPileTransform == null)
        {
            return false;
        }

        foreach (Collider2D hit in Physics2D.OverlapPointAll(worldPosition))
        {
            if (hit.transform == gameManager.stockPileTransform)
            {
                return true;
            }
        }

        return false;
    }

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

            int sortingOrder = card.SortingOrder;
            if (sortingOrder > topSortingOrder)
            {
                topSortingOrder = sortingOrder;
                topCard = card;
            }
        }

        return topCard;
    }

    private bool IsPointerOverUI(Vector2 screenPosition)
    {
        if (EventSystem.current == null)
        {
            return false;
        }

        PointerEventData eventData = new PointerEventData(EventSystem.current)
        {
            position = screenPosition
        };

        uiRaycastResults.Clear();
        EventSystem.current.RaycastAll(eventData, uiRaycastResults);
        return uiRaycastResults.Count > 0;
    }

    private Vector3 ScreenToWorldPoint(Vector2 screenPosition)
    {
        if (mainCamera == null) mainCamera = Camera.main;
        float distanceFromCamera = -mainCamera.transform.position.z;
        Vector3 worldPosition = mainCamera.ScreenToWorldPoint(
            new Vector3(screenPosition.x, screenPosition.y, distanceFromCamera));
        worldPosition.z = 0f;
        return worldPosition;
    }

    private static bool TryGetPileIndex(string objectName, out int pileIndex)
    {
        pileIndex = -1;
        int separatorIndex = objectName.LastIndexOf('_');
        return separatorIndex >= 0 &&
               int.TryParse(objectName.Substring(separatorIndex + 1), out pileIndex);
    }

    public void ClearSelection()
    {
        ClearDropHighlight();
        ResetInteractionState();
    }

    private void ResetInteractionState()
    {
        selectedCard = null;
        pointerIsDown = false;
        pointerDownOnStock = false;
        pointerMovedBeyondThreshold = false;
        isDragging = false;
        isBouncing = false;
        draggedStack.Clear();
        dragSnapshots.Clear();
    }
}
