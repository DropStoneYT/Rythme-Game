using UnityEngine;

/// <summary>
/// Supplies Inspector configuration to the runtime rhythm gameplay display.
/// </summary>
public sealed class PlaceholderGameplayDisplay : MonoBehaviour
{
    [Tooltip("Assign sprites in this order: Orange Arrow, RedArrow, BlueArrow, GreenArrow.")]
    [SerializeField] private Sprite[] laneSprites = new Sprite[4];
    [SerializeField] private Sprite arrowKeySprite;
    [SerializeField] private AudioSource audioSource;
    [SerializeField, Range(0.05f, 0.5f)] private float hitWindowSeconds = 0.15f;
    [SerializeField, Range(0.1f, 5f)] private float noteLeadTime = 2f;
    [SerializeField] private float receptorScale = 1f;

    /// <summary>
    /// Creates or reuses the gameplay display and passes scene-authored settings to it.
    /// </summary>
    private void Awake()
    {
        RhythmGameplayDisplay gameplay = GetComponent<RhythmGameplayDisplay>();
        if (gameplay == null)
        {
            gameplay = gameObject.AddComponent<RhythmGameplayDisplay>();
        }

        gameplay.Configure(laneSprites, arrowKeySprite, audioSource, hitWindowSeconds, noteLeadTime, receptorScale);
    }
}
