using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public sealed class MainMenuDisplay : MonoBehaviour
{
    [SerializeField] private Sprite startSprite;
    [SerializeField] private Sprite optionsSprite;
    [SerializeField] private Sprite leaveSprite;

    private void Awake()
    {
        if (startSprite == null || optionsSprite == null || leaveSprite == null)
        {
            Debug.LogError("Main menu sprites are not assigned.", this);
            return;
        }

        var canvasObject = new GameObject("Main Menu Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        canvasObject.AddComponent<GraphicRaycaster>();

        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var background = CreateImage("Background", null, canvasObject.transform);
        background.color = new Color(0.055f, 0.07f, 0.12f, 1f);
        StretchToParent(background.rectTransform);

        EnsureEventSystem();
        // Create menu buttons
        CreateMenuImage("Start", startSprite, canvasObject.transform, 300f, false);
        CreateMenuImage("Options", optionsSprite, canvasObject.transform, 0f, false);
        CreateMenuImage("Leave", leaveSprite, canvasObject.transform, -300f, true);
    }

    private static void CreateMenuImage(string name, Sprite sprite, Transform parent, float verticalOffset, bool quitsApplication)
    {
        var image = CreateImage(name, sprite, parent);
        image.preserveAspect = true;
        image.raycastTarget = true;

        var rectTransform = image.rectTransform;
        rectTransform.anchorMin = new Vector2(0.22f, 0.5f);
        rectTransform.anchorMax = new Vector2(0.22f, 0.5f);
        rectTransform.pivot = new Vector2(0.5f, 0.5f);
        rectTransform.anchoredPosition = new Vector2(0f, verticalOffset);
        rectTransform.sizeDelta = new Vector2(360f, 360f);

        var button = image.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        if (quitsApplication)
        {
            button.onClick.AddListener(QuitApplication);
        }

        image.gameObject.AddComponent<MenuButtonHover>();
    }

    private static void EnsureEventSystem()
    {
        var eventSystem = EventSystem.current;
        if (eventSystem == null)
        {
            eventSystem = new GameObject("EventSystem", typeof(EventSystem)).GetComponent<EventSystem>();
        }

        if (eventSystem.GetComponent<InputSystemUIInputModule>() == null)
        {
            var existingInputModule = eventSystem.GetComponent<BaseInputModule>();
            if (existingInputModule != null)
            {
                existingInputModule.enabled = false;
            }

            eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();
        }
    }


    // Creates an Image UI element with the specified name, sprite, and parent transform.
    private static Image CreateImage(string name, Sprite sprite, Transform parent)
    {
        var imageObject = new GameObject(name, typeof(RectTransform), typeof(Image));
        imageObject.transform.SetParent(parent, false);

        var image = imageObject.GetComponent<Image>();
        image.sprite = sprite;
        image.raycastTarget = false;
        return image;
    }


    // Stretches the RectTransform to fill its parent.
    private static void StretchToParent(RectTransform rectTransform)
    {
        rectTransform.anchorMin = Vector2.zero;
        rectTransform.anchorMax = Vector2.one;
        rectTransform.offsetMin = Vector2.zero;
        rectTransform.offsetMax = Vector2.zero;
    }

    private static void QuitApplication()
    {
#if !UNITY_EDITOR
        Application.Quit();
#endif
    }
}

public sealed class MenuButtonHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private const float HoverScale = 1.12f;
    private Vector3 originalScale;

    private void Awake()
    {
        originalScale = transform.localScale;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        transform.localScale = originalScale * HoverScale;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        transform.localScale = originalScale;
    }
}
