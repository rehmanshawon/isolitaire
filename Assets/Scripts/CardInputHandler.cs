using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;
using System.Collections;

public class CardInputHandler : MonoBehaviour
{
    private Camera mainCamera;
    private Card selectedCard;
    private int originalSortingOrder; // New variable to store the original sorting order
    private float originalZPosition; // New variable to store the original Z position

    public GameManager gameManager; // Public reference to GameManager

    private List<GameObject> draggedStack = new List<GameObject>();

    // NEW: Store original base position and relative offsets for the stack
    private Vector3 stackBaseOriginalPosition;
    private List<Vector3> stackOriginalOffsets = new List<Vector3>();
    private bool isBouncing = false; // NEW: Flag to track if the bounce-back animation is running

    // NEW VARIABLES TO DISTINGUISH CLICK VS. DRAG
    private bool isDragging = false;
    private Vector2 mouseDownPosition;
    private const float dragThreshold = 10f; // The mouse must move this many pixels to start a drag

    void Awake()
    {
        mainCamera = Camera.main;
    }


    public void OnClick(InputAction.CallbackContext context)
    {
        if (context.performed)
        {
            Vector2 mousePosition = Mouse.current.position.ReadValue();
            Ray ray = mainCamera.ScreenPointToRay(mousePosition);
            RaycastHit2D hit = Physics2D.Raycast(ray.origin, ray.direction);

            if (hit.collider != null)
            {
                Card cardScript = hit.collider.GetComponent<Card>();
                if (cardScript != null && cardScript.isFaceUp)
                {
                    // A face-up card was pressed. Prepare for a potential action.
                    selectedCard = cardScript;
                    mouseDownPosition = mousePosition;
                    isDragging = false; // It's not a drag yet.


                    // selectedCard.HandleClick();

                    // // Get the stack to drag
                    // draggedStack = gameManager.GetStackFromCard(selectedCard);

                    // // NEW: Store base position and offsets
                    // stackBaseOriginalPosition = selectedCard.transform.position;
                    // stackOriginalOffsets.Clear();
                    // foreach (var cardObj in draggedStack)
                    // {
                    //     stackOriginalOffsets.Add(cardObj.transform.position - stackBaseOriginalPosition);
                    // }

                    // // Bring all cards in the stack to the front
                    // int baseSortingOrder = gameManager.GetHighestSortingOrder() + 1;
                    // for (int i = 0; i < draggedStack.Count; i++)
                    // {
                    //     var sr = draggedStack[i].GetComponent<SpriteRenderer>();
                    //     sr.sortingOrder = baseSortingOrder + i;
                    // }
                    // gameManager.SetHighestSortingOrder(baseSortingOrder + draggedStack.Count - 1);
                }
            }
        }
        else if (context.canceled)
        {
            if (selectedCard == null || draggedStack.Count == 0) return;
            
            Vector2 mousePosition = Mouse.current.position.ReadValue();
            Ray ray = mainCamera.ScreenPointToRay(mousePosition);
            RaycastHit2D[] hits = Physics2D.RaycastAll(ray.origin, ray.direction);

            bool validDropFound = false;
            bool foundationCard = false;
            
            // --- NEW: Prioritize checking for a foundation drop ---
            foreach (RaycastHit2D hit in hits)
            {
                //Debug.Log($"Card on Foundation Pile");
                if (hit.collider != null && hit.collider.CompareTag("Foundation"))
                {
                    Debug.Log($"Card on Foundation Pile");
                    // We can only drag one card at a time to the foundation
                    if (draggedStack.Count == 1)
                    {
                        // Get the index from the foundation pile's name (e.g., "FoundationPile_1")
                        int foundationIndex = int.Parse(hit.collider.name.Split('_')[1]);

                        // Ask the GameManager if this move is valid
                        if (gameManager.TryMoveToFoundationByDrag(selectedCard, foundationIndex))
                        {
                            validDropFound = true;
                            //break; // Only break if move succeeded
                        }
                    }
                    break; // Stop after finding the foundation
                }
            }
            // --- 2. If no foundation drop, check for an EMPTY Tableau drop (for Kings) ---
            if (!validDropFound)
            {
                foreach (RaycastHit2D hit in hits)
                {
                    if (hit.collider != null && hit.collider.CompareTag("Tableau"))
                    {
                        int pileIndex = int.Parse(hit.collider.name.Split('_')[1]);
                        // Check if the pile is actually empty and we are dragging a King
                        if (gameManager.tableauPiles[pileIndex].Count == 0 && selectedCard.value == 13)
                        {
                            gameManager.TryMoveStackToEmptyTableau(draggedStack, pileIndex);
                            validDropFound = true;
                        }
                        break; // Stop after finding and processing the tableau pile
                    }
                }
            }


            Card topCardTarget = null;

            if (!validDropFound)
            {
                foreach (RaycastHit2D hit in hits)
                {
                    Card potentialTargetCard = hit.collider.GetComponent<Card>();
                    if (potentialTargetCard != null && !draggedStack.Contains(potentialTargetCard.gameObject)) // Check if it's a top card
                    {
                        if (CheckIfTopCard(potentialTargetCard) && CheckConstraints(selectedCard, potentialTargetCard))
                        {
                            gameManager.MoveStackToTableau(draggedStack, potentialTargetCard);
                            validDropFound = true;
                            topCardTarget = potentialTargetCard;
                            break;
                        }
                    }
                }
            }

            if (validDropFound)
                {
                //gameManager.MoveStackToTableau(draggedStack, topCardTarget);
                // Move the stack to the new position
                if (topCardTarget != null)
                {
                    for (int i = 0; i < draggedStack.Count; i++)
                    {
                        draggedStack[i].transform.position = new Vector3(
                            topCardTarget.transform.position.x,
                            topCardTarget.transform.position.y - 0.4f * (i + 1),
                            topCardTarget.transform.position.z - 0.1f * (i + 1)
                        );
                    }
                    gameManager.SetHighestSortingOrder(topCardTarget.GetComponent<SpriteRenderer>().sortingOrder + draggedStack.Count);
                    Debug.Log($"Stack successfully placed on {topCardTarget.suit} {topCardTarget.value}");    
                }
                    
                    selectedCard.HandleRelease();
                    selectedCard = null;
                    draggedStack.Clear();
                }
            else
            {
                // NEW: Set the flag to true when starting the bounce
                isBouncing = true;
                StartCoroutine(BounceBackStackCoroutine());
                Debug.Log("Invalid move, bouncing stack back.");
            }
            
        }
    }

    // NEW: Coroutine to bounce back the stack as a group
    // This ensures all cards return to their original positions smoothly
    // It also manages sorting orders during the bounce
    // Called from OnClick when the drop is invalid
    // Uses the stored original positions and offsets
    // Resets the selection after the bounce is complete
    private IEnumerator BounceBackStackCoroutine()
    {
        float speed = 20f;
        bool anyMoving = true;

        // Continue until all cards are back to their original positions
        while (anyMoving)
        {
            // Assume none are moving, will set to true if any are still moving
            anyMoving = false;
            // Move each card towards its original position
            for (int i = 0; i < draggedStack.Count; i++)
            {
                // Calculate target position based on original base position and offsets
                Vector3 targetPos = stackBaseOriginalPosition + stackOriginalOffsets[i];
                draggedStack[i].transform.position = Vector3.Lerp(draggedStack[i].transform.position, targetPos, Time.deltaTime * speed);

                // Always set sorting order to be on top during bounce
                int topOrder = gameManager.GetHighestSortingOrder() + 100 + i;
                draggedStack[i].GetComponent<SpriteRenderer>().sortingOrder = topOrder;
                // Check if this card is still moving
                if (Vector3.Distance(draggedStack[i].transform.position, targetPos) > 0.01f)
                {
                    anyMoving = true;
                }
                else
                {
                    // Snap to target position if very close
                    draggedStack[i].transform.position = targetPos;
                }
            }
            yield return null;
        }

        // After bounce, set the stack's sorting order to just above the pile's current top card
        int baseOrder = 0;
        for (int i = 0; i < draggedStack.Count; i++)
        {
            // Find the pile this card is in
            int pileIdx = -1;
            for (int p = 0; p < gameManager.tableauPiles.Length; p++)
            {
                // Check if the card is in this pile
                if (gameManager.tableauPiles[p].Contains(draggedStack[i]))
                {
                    pileIdx = p;
                    break;
                }
            }
            // Set baseOrder based on the pile's top card
            if (pileIdx != -1 && gameManager.tableauPiles[pileIdx].Count > 0)
            {
                int pileTopOrder = gameManager.tableauPiles[pileIdx][gameManager.tableauPiles[pileIdx].Count - 1].GetComponent<SpriteRenderer>().sortingOrder;
                baseOrder = pileTopOrder + 1;
            }
            else
            {
                baseOrder = 0;
            }
            // Set sorting order for each card in the stack
            draggedStack[i].GetComponent<SpriteRenderer>().sortingOrder = baseOrder + i;
        }

        // Recalculate the highest sorting order in the scene
        gameManager.RecalculateHighestSortingOrder();

        // Set the flag back to false after the bounce is complete
        isBouncing = false;
        // Now clear selection after bounce-back is complete
        if (selectedCard != null)
        {
            selectedCard.HandleRelease();
            selectedCard = null;
            draggedStack.Clear();
        }

    }


    // Check if the card is one of the top cards in the tableau piles
    // This ensures we only allow drops on valid top cards
    // Called from OnClick when checking for valid drop targets
    // Iterates through the list of top cards maintained by GameManager
    // Returns true if the card is a top card, false otherwise
    // This is important for enforcing game rules
    // and preventing illegal moves
    private bool CheckIfTopCard(Card card)
    {
        foreach (GameObject topCardObject in gameManager.topCards)
        {
            if (topCardObject != null && topCardObject.GetComponent<Card>() == card)
            {
                return true;
            }
        }
        return false;
    }

    // Check if the dragged card can be placed on the target top card
    // Enforces Solitaire rules: alternating colors and descending values
    // Called from OnClick when validating a drop
    // Returns true if the move is valid, false otherwise
    // Checks if both cards are face up
    // Determines card colors based on suits
    // Compares card values to ensure correct sequencing
    private bool CheckConstraints(Card draggedCard, Card topCard)
    {
        if (!draggedCard.isFaceUp || !topCard.isFaceUp)
        {
            return false;
        }

        bool isDraggedCardRed = (draggedCard.suit == "H" || draggedCard.suit == "D");
        bool isTopCardRed = (topCard.suit == "H" || topCard.suit == "D");
        if (isDraggedCardRed == isTopCardRed)
        {
            return false;
        }

        if (draggedCard.value != topCard.value - 1)
        {
            return false;
        }

        return true;
    }

    void Update()
    {
        // Do nothing if no card is selected or we're bouncing back
        if (selectedCard == null || isBouncing) return;
        // Check if we should START a drag
        if (!isDragging)
        {
            Vector2 currentMousePosition = Mouse.current.position.ReadValue();
            // If the mouse has moved beyond the threshold...
            if (Vector2.Distance(currentMousePosition, mouseDownPosition) > dragThreshold)
            {
                // ...it's officially a drag!
                isDragging = true;
                
                // NOW we do the drag setup logic
                draggedStack = gameManager.GetStackFromCard(selectedCard);
                
                stackBaseOriginalPosition = selectedCard.transform.position;
                stackOriginalOffsets.Clear();
                foreach (var cardObj in draggedStack)
                {
                    stackOriginalOffsets.Add(cardObj.transform.position - stackBaseOriginalPosition);
                }

                // Bring the stack to the very front for dragging
                int baseSortingOrder = 300; // Use a high number to ensure it's on top
                for (int i = 0; i < draggedStack.Count; i++)
                {
                    draggedStack[i].GetComponent<SpriteRenderer>().sortingOrder = baseSortingOrder + i;
                }
            }
            }

            // If we ARE dragging, update the card positions to follow the mouse
            if (isDragging)
            {
                Vector3 mouseWorldPosition = mainCamera.ScreenToWorldPoint(Mouse.current.position.ReadValue());
                for (int i = 0; i < draggedStack.Count; i++)
                {
                    draggedStack[i].transform.position = new Vector3(
                        mouseWorldPosition.x + stackOriginalOffsets[i].x,
                        mouseWorldPosition.y + stackOriginalOffsets[i].y,
                        0f
                    );
                }
            }

        // If a card is selected and being dragged, update its position to follow the mouse
        // Also update the positions of all cards in the dragged stack
        // This creates a smooth dragging effect
        // Ensures the dragged cards are always rendered on top
        // Called every frame in Update
        // Uses the main camera to convert screen to world coordinates
        // Only runs if there is a selected card and the stack is not empty
        // Skips updating if a bounce-back animation is in progress
        // if (selectedCard != null && draggedStack.Count > 0 && !isBouncing)
        // {
        //     Vector3 mousePosition = mainCamera.ScreenToWorldPoint(Mouse.current.position.ReadValue());

        //     for (int i = 0; i < draggedStack.Count; i++)
        //     {
        //         Vector3 newPosition = new Vector3(
        //         mousePosition.x + stackOriginalOffsets[i].x,
        //         mousePosition.y + stackOriginalOffsets[i].y,
        //         0f);
        //         draggedStack[i].transform.position = newPosition;
        //         // Always set sorting order to be on top
        //         int topOrder = gameManager.GetHighestSortingOrder() + 100 + i;
        //         draggedStack[i].GetComponent<SpriteRenderer>().sortingOrder = topOrder;
        //     }
        // }
    }
    
    public void ClearSelection()
    {
        if (selectedCard != null)
        {
            selectedCard.HandleRelease();
        }
        selectedCard = null;
        draggedStack.Clear();
        stackOriginalOffsets.Clear();
    }
}