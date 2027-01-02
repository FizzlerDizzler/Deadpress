using UnityEngine;

namespace Deadpress.Presentation
{
    /// <summary>
    /// Fits a RectTransform inside Screen.safeArea or an explicitly supplied safe rect
    /// (for notch/cutout phone aspect verification).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public class SafeAreaFitter : MonoBehaviour
    {
        private RectTransform _rectTransform;
        private Rect _lastSafeArea;
        private Vector2Int _lastScreenSize;
        private bool _hasOverride;
        private Rect _overrideSafeArea;

        private void Awake()
        {
            _rectTransform = GetComponent<RectTransform>();
            RefreshFromScreen();
        }

        private void OnEnable()
        {
            if (_rectTransform == null)
            {
                _rectTransform = GetComponent<RectTransform>();
            }
            if (_hasOverride)
            {
                ApplySafeRect(_overrideSafeArea);
            }
            else
            {
                RefreshFromScreen();
            }
        }

        private void Update()
        {
            if (_hasOverride)
            {
                return;
            }

            if (Screen.width != _lastScreenSize.x
                || Screen.height != _lastScreenSize.y
                || Screen.safeArea != _lastSafeArea)
            {
                RefreshFromScreen();
            }
        }

        public void RefreshFromScreen()
        {
            _hasOverride = false;
            _lastScreenSize = new Vector2Int(Screen.width, Screen.height);
            ApplySafeRectInternal(Screen.safeArea, Screen.width, Screen.height);
        }

        public void ApplySafeRect(Rect safeAreaPixels)
        {
            _hasOverride = true;
            _overrideSafeArea = safeAreaPixels;
            _lastScreenSize = new Vector2Int(Screen.width, Screen.height);
            ApplySafeRectInternal(safeAreaPixels, Screen.width, Screen.height);
        }

        private void ApplySafeRectInternal(Rect safeAreaPixels, int screenWidth, int screenHeight)
        {
            if (_rectTransform == null)
            {
                _rectTransform = GetComponent<RectTransform>();
            }
            if (_rectTransform == null)
            {
                return;
            }

            _lastSafeArea = safeAreaPixels;
            float w = Mathf.Max(1f, screenWidth);
            float h = Mathf.Max(1f, screenHeight);

            float xMin = Mathf.Clamp01(safeAreaPixels.xMin / w);
            float yMin = Mathf.Clamp01(safeAreaPixels.yMin / h);
            float xMax = Mathf.Clamp01(safeAreaPixels.xMax / w);
            float yMax = Mathf.Clamp01(safeAreaPixels.yMax / h);

            if (xMax <= xMin)
            {
                xMin = 0f;
                xMax = 1f;
            }
            if (yMax <= yMin)
            {
                yMin = 0f;
                yMax = 1f;
            }

            _rectTransform.anchorMin = new Vector2(xMin, yMin);
            _rectTransform.anchorMax = new Vector2(xMax, yMax);
            _rectTransform.offsetMin = Vector2.zero;
            _rectTransform.offsetMax = Vector2.zero;
        }
    }
}
