using UnityEngine;
using System.Collections; // Required for Coroutines

public class Card : MonoBehaviour
{
    // Public properties to define the card's characteristics.
    public int value; // e.g., 1-13 for Ace to King
    public string suit; // e.g., "Hearts", "Diamonds", "Clubs", "Spades"
    public bool isFaceUp; // Tracks if the card is face up or down

    private bool isSelected = false; // Tracks if the card is currently selected
    private Sprite _faceSprite; // The sprite representing the card's face
    private SpriteRenderer spriteRenderer; // Reference to the SpriteRenderer component

    public Vector3 originalPosition; // New: Stores position before drag

    private float lastClickTime = 0f;
    private float doubleClickThreshold = 0.3f;

    

    void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>(); // Get the SpriteRenderer component
    }

    // This method is called once to set up the card's initial state and data.
    // It initializes the card's value, suit, and face sprite.
    // The card starts face down with a default back sprite.
    // Ensure the card's Z position is set to 0 to avoid layering issues.
    // This method should be called immediately after instantiating the card prefab.
    // Parameters:
    // - cardValue: The numerical value of the card (1-13).
    // - cardSuit: The suit of the card ("Hearts", "Diamonds", "Clubs", "Spades").
    // - faceSprite: The sprite image for the card's face.
    // - backSprite: The sprite image for the card's back.
    public void SetCard(int cardValue, string cardSuit, Sprite faceSprite, Sprite backSprite)
    {
        value = cardValue;
        suit = cardSuit;
        _faceSprite = faceSprite;
        spriteRenderer.sprite = backSprite; // Cards start face down
        isFaceUp = false;
        transform.position = new Vector3(transform.position.x, transform.position.y, 0); // Ensure Z is 0
    }

    // Public method to flip the card with an animation.
    // This method starts a coroutine that handles the flip animation.
    // Parameters:
    // - backSprite: The sprite to use for the back of the card when flipping down

    public void FlipCard(Sprite backSprite)
    {
        StartCoroutine(FlipAnimation(backSprite));
    }

    // Coroutine to animate the card flip.
    // The animation rotates the card around the Y-axis to create a flipping effect.
    // The card's sprite is swapped at the midpoint of the flip.
    // Parameters:
    // - backSprite: The sprite to use for the back of the card when flipping down
    private IEnumerator FlipAnimation(Sprite backSprite)
    {
        float duration = 0.5f; // Time for a full flip
        float timer = 0f; // Timer to track animation progress

        // Correct the mirrored sprite after the full 180-degree flip
        spriteRenderer.flipX = !spriteRenderer.flipX; // Toggle the flipX property

        // Animate the first half of the flip
        while (timer < duration / 2)
        {
            // Rotate from 0 to 90 degrees
            transform.eulerAngles = new Vector3(transform.eulerAngles.x, Mathf.Lerp(0, 90, timer / (duration / 2)), transform.eulerAngles.z);
            timer += Time.deltaTime; // Increment timer
            yield return null;// Wait for the next frame
        }

        // Ensure rotation is exactly 90 degrees and then swap the sprite
        transform.eulerAngles = new Vector3(transform.eulerAngles.x, 90, transform.eulerAngles.z);
        isFaceUp = !isFaceUp;
        spriteRenderer.sprite = isFaceUp ? _faceSprite : backSprite;

        timer = 0f; // Reset the timer

        // Animate the second half of the flip
        while (timer < duration / 2)
        {
            transform.eulerAngles = new Vector3(transform.eulerAngles.x, Mathf.Lerp(90, 180, timer / (duration / 2)), transform.eulerAngles.z);
            timer += Time.deltaTime;
            yield return null;
        }

    }
    public void HandleClick()
    {
        // This is the core click logic, executed after the raycast hits this card.
        if (isFaceUp)
        {
            isSelected = !isSelected;
            if (isSelected)
            {
                Debug.Log($"Card {value} of {suit} selected.");
                originalPosition = transform.position; // Store the card's position when dragging starts
            }
            else
            {
                Debug.Log($"Card {value} of {suit} deselected.");
            }
        }
        else
        {
            Debug.Log("Card is face down and cannot be selected.");
        }
    }

    public void HandleRelease()
    {
        Debug.Log($"Card {value} of {suit} released. isSelected: {isSelected}");
    }

    public bool IsSelected()
    {
        return isSelected;
    }

    public void BounceBack(int originalSortingOrder)
    {
        StartCoroutine(BounceBackAnimation(originalSortingOrder));
    }

    private IEnumerator BounceBackAnimation(int originalSortingOrder)
    {
        float speed = 20f;

        // Ensure the card stays on top during the animation
        GetComponent<SpriteRenderer>().sortingOrder = 99;

        while (Vector3.Distance(transform.position, originalPosition) > 0.01f)
        {
            transform.position = Vector3.Lerp(transform.position, originalPosition, Time.deltaTime * speed);
            yield return null;
        }
        transform.position = originalPosition;
        GetComponent<SpriteRenderer>().sortingOrder = originalSortingOrder;
    }
    
    void OnMouseDown()
    {
        if (!isFaceUp) return;

        float timeSinceLastClick = Time.time - lastClickTime;
        lastClickTime = Time.time;

        if (timeSinceLastClick <= doubleClickThreshold)
        {
            // Double-click detected
            GameManager gm = FindObjectOfType<GameManager>();
            gm.HandleCardDoubleClick(this);
        }
        else
        {
            // Single click logic (select for drag, etc.)
            HandleClick();
        }
    }

}