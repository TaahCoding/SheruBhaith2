using UnityEngine;
using UnityEngine.EventSystems;
using AuraCity.Core;

namespace AuraCity.UI
{
    /// <summary>
    /// Left-thumb steering pad supporting hold-left/right OR smooth drag steering.
    /// Tracks its own pointerId so a second finger can press Brake, Drift, or Tadban simultaneously.
    /// </summary>
    public class MobileSteerControl : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public RectTransform handleKnob;
        public float maxRadius = 72f;

        private RectTransform _rect;
        private int _activePointerId = -999;

        private void Awake()
        {
            _rect = GetComponent<RectTransform>();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_activePointerId != -999) return;
            _activePointerId = eventData.pointerId;
            UpdateSteerFromEvent(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.pointerId != _activePointerId) return;
            UpdateSteerFromEvent(eventData);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId != _activePointerId) return;
            ResetControl();
        }

        private void OnDisable()
        {
            ResetControl();
        }

        private void UpdateSteerFromEvent(PointerEventData eventData)
        {
            if (_rect == null) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_rect, eventData.position, eventData.pressEventCamera, out Vector2 localPt))
                return;

            Vector2 clamped = Vector2.ClampMagnitude(localPt, maxRadius);
            if (handleKnob != null) handleKnob.anchoredPosition = clamped;

            float normX = clamped.x / Mathf.Max(1f, maxRadius);
            float normY = clamped.y / Mathf.Max(1f, maxRadius);

            if (AuraCityInputReader.Instance != null)
                AuraCityInputReader.Instance.SetTouchSteer(normX, normY, true);
        }

        private void ResetControl()
        {
            _activePointerId = -999;
            if (handleKnob != null) handleKnob.anchoredPosition = Vector2.zero;
            if (AuraCityInputReader.Instance != null)
                AuraCityInputReader.Instance.SetTouchSteer(0f, 0f, false);
        }
    }

    public enum MobileActionType
    {
        Brake,
        Drift,
        Tadban
    }

    /// <summary>
    /// Right-thumb multi-touch button that tracks its own pointerId independently of left-thumb steering.
    /// </summary>
    public class MobileHoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public MobileActionType actionType = MobileActionType.Drift;
        private int _activePointerId = -999;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_activePointerId != -999) return;
            _activePointerId = eventData.pointerId;
            ApplyState(true);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId != _activePointerId) return;
            _activePointerId = -999;
            ApplyState(false);
        }

        private void OnDisable()
        {
            if (_activePointerId != -999)
            {
                _activePointerId = -999;
                ApplyState(false);
            }
        }

        private void ApplyState(bool pressed)
        {
            if (AuraCityInputReader.Instance == null) return;
            switch (actionType)
            {
                case MobileActionType.Brake:
                    AuraCityInputReader.Instance.SetTouchBrake(pressed);
                    break;
                case MobileActionType.Drift:
                    AuraCityInputReader.Instance.SetTouchDrift(pressed);
                    break;
                case MobileActionType.Tadban:
                    if (pressed) AuraCityInputReader.Instance.TriggerTouchTadbanOrInteract();
                    break;
            }
        }
    }
}
