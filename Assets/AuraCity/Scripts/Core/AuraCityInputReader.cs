using System;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace AuraCity.Core
{
    /// <summary>
    /// Unified input reader combining Unity Input System (Keyboard in Editor)
    /// and multi-touch mobile controls (left-thumb steer + simultaneous right-thumb buttons).
    /// </summary>
    public class AuraCityInputReader : MonoBehaviour
    {
        public static AuraCityInputReader Instance { get; private set; }

        [Header("Mobile Behavior")]
        public bool autoAccelerateOnMobile = true;

        // Current frame combined values
        public float Steer { get; private set; }
        public float MoveVertical { get; private set; }
        public bool AccelerateHeld { get; private set; }
        public bool BrakeHeld { get; private set; }
        public bool DriftHeld { get; private set; }

        // Edge-triggered events
        public event Action OnInteractOrTadbanPressed;
        public event Action OnPausePressed;

        // Touch bridge state
        private float _touchSteer;
        private float _touchMoveY;
        private bool _touchActive;
        private bool _touchBrake;
        private bool _touchDrift;
        private bool _mobileModeDetected;

        public bool IsMobileOrTouchActive => _mobileModeDetected || Application.isMobilePlatform || _touchActive;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            _mobileModeDetected = Application.isMobilePlatform;
        }

        private void Update()
        {
            float keySteer = 0f;
            float keyVert = 0f;
            bool keyAccel = false;
            bool keyBrake = false;
            bool keyDrift = false;
            bool interactDown = false;
            bool pauseDown = false;

#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) keySteer -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) keySteer += 1f;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) { keyVert += 1f; keyAccel = true; }
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) { keyVert -= 1f; keyBrake = true; }
                if (kb.spaceKey.isPressed) keyDrift = true;
                if (kb.eKey.wasPressedThisFrame) interactDown = true;
                if (kb.escapeKey.wasPressedThisFrame) pauseDown = true;
            }
#else
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) keySteer -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) keySteer += 1f;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) { keyVert += 1f; keyAccel = true; }
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) { keyVert -= 1f; keyBrake = true; }
            if (Input.GetKey(KeyCode.Space)) keyDrift = true;
            if (Input.GetKeyDown(KeyCode.E)) interactDown = true;
            if (Input.GetKeyDown(KeyCode.Escape)) pauseDown = true;
#endif

            Steer = Mathf.Clamp(Mathf.Abs(_touchSteer) > 0.01f ? _touchSteer : keySteer, -1f, 1f);
            MoveVertical = Mathf.Clamp(Mathf.Abs(_touchMoveY) > 0.01f ? _touchMoveY : keyVert, -1f, 1f);
            BrakeHeld = keyBrake || _touchBrake;
            DriftHeld = keyDrift || _touchDrift;
            AccelerateHeld = keyAccel || (autoAccelerateOnMobile && IsMobileOrTouchActive && !BrakeHeld);

            if (interactDown) OnInteractOrTadbanPressed?.Invoke();
            if (pauseDown) OnPausePressed?.Invoke();
        }

        // Called by MobileSteerControl (tracks its own pointerId)
        public void SetTouchSteer(float horizontal, float vertical, bool isTouching)
        {
            if (isTouching) _mobileModeDetected = true;
            _touchActive = isTouching;
            _touchSteer = Mathf.Clamp(horizontal, -1f, 1f);
            _touchMoveY = Mathf.Clamp(vertical, -1f, 1f);
        }

        public void SetTouchBrake(bool held)
        {
            if (held) _mobileModeDetected = true;
            _touchBrake = held;
        }

        public void SetTouchDrift(bool held)
        {
            if (held) _mobileModeDetected = true;
            _touchDrift = held;
        }

        public void TriggerTouchTadbanOrInteract()
        {
            _mobileModeDetected = true;
            OnInteractOrTadbanPressed?.Invoke();
        }

        public void TriggerTouchPause()
        {
            OnPausePressed?.Invoke();
        }

        public void ClearTouchState()
        {
            _touchSteer = 0f;
            _touchMoveY = 0f;
            _touchActive = false;
            _touchBrake = false;
            _touchDrift = false;
        }
    }
}
