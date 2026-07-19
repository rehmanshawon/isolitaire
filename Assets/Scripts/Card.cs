using System.Collections;
using UnityEngine;

/// <summary>
/// Runtime data and visual behaviour for one playing card instance.
/// Input deliberately does not live here; <see cref="CardInputHandler"/> owns all pointer input.
/// </summary>
public class Card : MonoBehaviour
{
    /// <summary>Rank from 1 (Ace) through 13 (King).</summary>
    public int value;
    /// <summary>Single-character suit code: C, D, S, or H.</summary>
    public string suit;
    /// <summary>True only after the card face has been revealed.</summary>
    public bool isFaceUp;

    private Sprite faceSprite;
    private SpriteRenderer spriteRenderer;

    /// <summary>Prevents the same card from starting overlapping flip animations.</summary>
    public bool IsAnimating { get; private set; }

    /// <summary>Caches the renderer required to swap between face and back sprites.</summary>
    void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
    }

    /// <summary>
    /// Assigns a card identity and resets its visual state to face-down.
    /// Called once by <see cref="GameManager"/> immediately after instantiation.
    /// </summary>
    public void SetCard(int cardValue, string cardSuit, Sprite newFaceSprite, Sprite backSprite)
    {
        value = cardValue;
        suit = cardSuit;
        faceSprite = newFaceSprite;
        spriteRenderer.sprite = backSprite;
        isFaceUp = false;
        transform.localRotation = Quaternion.identity;
        transform.position = new Vector3(transform.position.x, transform.position.y, 0f);
    }

    /// <summary>
    /// Starts a non-blocking flip. Use <see cref="FlipCardRoutine"/> when the caller must wait for it.
    /// </summary>
    public void FlipCard(Sprite backSprite)
    {
        if (!IsAnimating)
        {
            StartCoroutine(FlipCardRoutine(backSprite));
        }
    }

    /// <summary>
    /// Flips the card around its Y axis, swaps its sprite at the midpoint, and leaves it unrotated.
    /// The finally block restores a safe state even if Unity stops the coroutine.
    /// </summary>
    public IEnumerator FlipCardRoutine(Sprite backSprite)
    {
        if (IsAnimating)
        {
            yield break;
        }

        IsAnimating = true;
        const float halfDuration = 0.15f;
        try
        {
            yield return RotateCard(0f, 90f, halfDuration);

            isFaceUp = !isFaceUp;
            spriteRenderer.sprite = isFaceUp ? faceSprite : backSprite;

            yield return RotateCard(90f, 0f, halfDuration);
        }
        finally
        {
            transform.localRotation = Quaternion.identity;
            IsAnimating = false;
        }
    }

    /// <summary>Animates one half of the visual card flip.</summary>
    private IEnumerator RotateCard(float fromY, float toY, float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            float yRotation = Mathf.Lerp(fromY, toY, elapsed / duration);
            transform.localRotation = Quaternion.Euler(0f, yRotation, 0f);
            elapsed += Time.deltaTime;
            yield return null;
        }

        transform.localRotation = Quaternion.Euler(0f, toY, 0f);
    }
}
