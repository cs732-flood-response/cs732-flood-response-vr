using FloodResponse.Core;
using FloodResponse.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FloodResponse.Player
{
    /// <summary>
    /// Keyboard/mouse rig, standard first-person controls (no headset required).
    ///  - Mouse looks around directly (cursor captured). WASD / arrows move, Shift runs.
    ///  - Crosshair in the screen centre turns green on anything usable: left click or E interacts.
    ///  - Esc frees the cursor (then the crosshair follows the mouse and right-drag looks); click to capture again.
    ///  - Aiming is forgiving: a thin ray first, then a 15 cm wide sphere cast.
    ///  - E or left click interacts; click again to drop a carried item or place it in the barrier gap.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class DesktopRig : MonoBehaviour
    {
        public Camera cam;
        public Transform holdPoint;
        public float moveSpeed = 3.2f;
        public float runSpeed = 6f;
        public float lookSensitivity = 1.6f;
        public float gravity = -15f;
        public float reach = 5f;
        public float aimRadius = 0.15f;
        public LayerMask interactMask = ~0;

        CharacterController _cc;
        float _pitch;
        bool _cursorLocked;
        float _vy;
        bool _swallowClick;
        IInteractable _hovered;
        GrabbableItem _carried;

        // screen-space overlay (crosshair + prompt)
        TMP_Text _promptText;
        Image _crosshair;

        void Awake()
        {
            _cc = GetComponent<CharacterController>();
            if (cam == null) cam = GetComponentInChildren<Camera>();
            if (holdPoint == null)
            {
                var hp = new GameObject("HoldPoint").transform;
                hp.SetParent(cam.transform, false);
                // Stage 13e (the carried sandbag covered almost half the screen): lower, further right and a little further
                // away, so it looks smaller and sits in the bottom-right corner; the path ahead stays clear
                hp.localPosition = new Vector3(0.4f, -0.45f, 0.9f);
                holdPoint = hp;
            }
            BuildOverlay();
            gameObject.AddComponent<DesktopTextInput>();
        }

        void BuildOverlay()
        {
            var go = new GameObject("DesktopOverlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(transform, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);

            // crosshair: small ring made of a white dot with dark outline
            var crossGo = new GameObject("Crosshair", typeof(RectTransform), typeof(Image));
            crossGo.transform.SetParent(go.transform, false);
            var crt = crossGo.GetComponent<RectTransform>();
            crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 0.5f);
            crt.sizeDelta = new Vector2(10, 10);
            _crosshair = crossGo.GetComponent<Image>();
            _crosshair.color = new Color(1f, 1f, 1f, 0.9f);
            var outline = crossGo.AddComponent<Outline>();
            outline.effectColor = new Color(0, 0, 0, 0.8f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            // prompt under the crosshair
            var txtGo = new GameObject("Prompt", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtGo.transform.SetParent(go.transform, false);
            var trt = txtGo.GetComponent<RectTransform>();
            trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 0.5f);
            trt.anchoredPosition = new Vector2(0, -40);
            trt.sizeDelta = new Vector2(900, 40);
            _promptText = txtGo.GetComponent<TextMeshProUGUI>();
            _promptText.fontSize = 26;
            _promptText.alignment = TextAlignmentOptions.Center;
            _promptText.color = Color.white;
            _promptText.outlineWidth = 0.25f;
            _promptText.outlineColor = new Color32(0, 0, 0, 220);
            _promptText.text = "";
        }

        void Start() { SetCursorLocked(true); }

        void SetCursorLocked(bool locked)
        {
            _cursorLocked = locked;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        void OnApplicationFocus(bool focus) { if (focus && _cursorLocked) SetCursorLocked(true); }

        void Update()
        {
            HandleLook();
            HandleMove();
            HandleInteract();
        }

        // ---- input abstraction (new or legacy input) ----
        static Vector2 MoveAxis()
        {
#if ENABLE_INPUT_SYSTEM && INPUTSYSTEM_PRESENT
            var k = UnityEngine.InputSystem.Keyboard.current; if (k == null) return Vector2.zero;
            return new Vector2((k.dKey.isPressed || k.rightArrowKey.isPressed ? 1 : 0) - (k.aKey.isPressed || k.leftArrowKey.isPressed ? 1 : 0), (k.wKey.isPressed || k.upArrowKey.isPressed ? 1 : 0) - (k.sKey.isPressed || k.downArrowKey.isPressed ? 1 : 0));
#elif ENABLE_LEGACY_INPUT_MANAGER
            return new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
#else
            return Vector2.zero;
#endif
        }
        static Vector2 MouseDelta()
        {
#if ENABLE_INPUT_SYSTEM && INPUTSYSTEM_PRESENT
            var m = UnityEngine.InputSystem.Mouse.current; return m != null ? m.delta.ReadValue() * 0.1f : Vector2.zero;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));
#else
            return Vector2.zero;
#endif
        }
        static Vector2 MousePosition()
        {
#if ENABLE_INPUT_SYSTEM && INPUTSYSTEM_PRESENT
            var m = UnityEngine.InputSystem.Mouse.current; return m != null ? m.position.ReadValue() : new Vector2(Screen.width / 2f, Screen.height / 2f);
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.mousePosition;
#else
            return new Vector2(Screen.width / 2f, Screen.height / 2f);
#endif
        }
        static bool RightMouseHeld()
        {
#if ENABLE_INPUT_SYSTEM && INPUTSYSTEM_PRESENT
            var m = UnityEngine.InputSystem.Mouse.current; return m != null && m.rightButton.isPressed;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetMouseButton(1);
#else
            return false;
#endif
        }
        static bool InteractPressed()
        {
#if ENABLE_INPUT_SYSTEM && INPUTSYSTEM_PRESENT
            var m = UnityEngine.InputSystem.Mouse.current; var k = UnityEngine.InputSystem.Keyboard.current;
            // Stage 13i: while typing, E is a letter (the mouse click still works)
            return (m != null && m.leftButton.wasPressedThisFrame) || (k != null && k.eKey.wasPressedThisFrame && !DesktopTextInput.Active);
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetMouseButtonDown(0) || (Input.GetKeyDown(KeyCode.E) && !DesktopTextInput.Active);
#else
            return false;
#endif
        }
        static bool EscPressed()
        {
#if ENABLE_INPUT_SYSTEM && INPUTSYSTEM_PRESENT
            var k = UnityEngine.InputSystem.Keyboard.current; return k != null && k.escapeKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.Escape);
#else
            return false;
#endif
        }
        static bool LeftClickPressed()
        {
#if ENABLE_INPUT_SYSTEM && INPUTSYSTEM_PRESENT
            var m = UnityEngine.InputSystem.Mouse.current; return m != null && m.leftButton.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetMouseButtonDown(0);
#else
            return false;
#endif
        }
        static bool RunHeld()
        {
#if ENABLE_INPUT_SYSTEM && INPUTSYSTEM_PRESENT
            var k = UnityEngine.InputSystem.Keyboard.current; return k != null && (k.leftShiftKey.isPressed || k.rightShiftKey.isPressed);
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
#else
            return false;
#endif
        }
        static bool TabPressed()
        {
#if ENABLE_INPUT_SYSTEM && INPUTSYSTEM_PRESENT
            var k = UnityEngine.InputSystem.Keyboard.current; return k != null && k.tabKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.Tab);
#else
            return false;
#endif
        }

        void HandleLook()
        {
            bool typing = DesktopTextInput.Active;                                  // Stage 13i: Esc / Tab belong to the typing line
            if (!typing && EscPressed()) SetCursorLocked(false);
            else if (!typing && TabPressed()) SetCursorLocked(!_cursorLocked);
            else if (!_cursorLocked && LeftClickPressed() && _hovered == null && _carried == null) { SetCursorLocked(true); _swallowClick = true; }
            if (!_cursorLocked && !RightMouseHeld()) return;
            Vector2 d = MouseDelta() * lookSensitivity;
            transform.Rotate(0f, d.x, 0f);
            _pitch = Mathf.Clamp(_pitch - d.y, -80f, 80f);
            cam.transform.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }

        void HandleMove()
        {
            Vector2 a = DesktopTextInput.Active ? Vector2.zero : MoveAxis();
            float speed = RunHeld() ? runSpeed : moveSpeed;
            float cap = EscortRoute.PlayerSpeedCap;                                   // holding Abu Fahad's hand: his pace
            if (cap > 0f) speed = Mathf.Min(speed, cap);
            Vector3 move = Vector3.ClampMagnitude(transform.right * a.x + transform.forward * a.y, 1f) * speed;
            _vy = _cc.isGrounded ? -2f : _vy + gravity * Time.deltaTime;
            move.y = _vy;
            _cc.Move(move * Time.deltaTime);
        }

        /// <summary>Aim ray: mouse cursor when the cursor is free, screen centre when it is locked.</summary>
        Ray AimRay()
        {
            Vector2 p = _cursorLocked ? new Vector2(Screen.width / 2f, Screen.height / 2f) : MousePosition();
            return cam.ScreenPointToRay(p);
        }

        bool AimHit(out RaycastHit hit)
        {
            Ray ray = AimRay();
            if (Physics.Raycast(ray, out hit, reach, interactMask, QueryTriggerInteraction.Ignore)) return true;
            return Physics.SphereCast(ray, aimRadius, out hit, reach, interactMask, QueryTriggerInteraction.Ignore);
        }

        /// <summary>
        /// Carrying a sandbag within 3.5 m of an open doorway slot: a click places it there (the slots lie flat on the
        /// ground, so there is often nothing solid to aim at). Same rule as the click handling below.
        /// </summary>
        bool OpenSlotNearby()
        {
            if (!(_carried is Sandbag)) return false;
            foreach (var s in BarrierGap.All)
                if (s != null && !s.Closed && s.SnapDistance(cam.transform.position) <= 3.5f) return true;
            return false;
        }

        void HandleInteract()
        {
            IInteractable hit = null; GrabbableItem grab = null; BarrierGap gap = null;
            if (AimHit(out var h))
            {
                hit = h.collider.GetComponentInParent<IInteractable>();
                grab = h.collider.GetComponentInParent<GrabbableItem>();
                gap = h.collider.GetComponentInParent<BarrierGap>();
            }
            if (hit != _hovered) { _hovered?.SetHighlighted(false); _hovered = hit; _hovered?.SetHighlighted(true); }

            // crosshair follows the mouse when the cursor is free
            if (_crosshair != null)
            {
                var rt = _crosshair.rectTransform;
                if (_cursorLocked) rt.anchoredPosition = Vector2.zero;
                else
                {
                    Vector2 p = MousePosition();
                    rt.anchoredPosition = new Vector2((p.x / Screen.width - 0.5f) * 1920f, (p.y / Screen.height - 0.5f) * 1080f);
                }
                _promptText.rectTransform.anchoredPosition = rt.anchoredPosition + new Vector2(0, -40);
                bool onTarget = (hit != null && hit.CanInteract) || (grab != null && !grab.IsSocketed) || (_carried != null && gap != null);
                _crosshair.color = onTarget ? new Color(0.3f, 1f, 0.4f, 1f) : new Color(1f, 1f, 1f, 0.9f);
                rt.sizeDelta = onTarget ? new Vector2(14, 14) : new Vector2(10, 10);
            }

            string prompt = "";
            if (_carried is Lifebuoy) prompt = "Click: throw the lifebuoy where you aim";
            else if (_carried == null && Lifebuoy.OnRopeNow) prompt = "Hold E / click: pull the rope back";   // Stage 13j: after a miss
            else if (_carried != null) prompt = gap != null || OpenSlotNearby() ? "Click: place " + _carried.displayName : "Click: drop " + _carried.displayName;
            else if (hit != null && hit.CanInteract) prompt = "E / Click: " + hit.Prompt;
            else if (grab != null && !grab.IsSocketed) prompt = "E / Click: pick up " + grab.displayName;
            if (_promptText != null) _promptText.text = prompt;

            if (_swallowClick) { _swallowClick = false; return; }
            if (!InteractPressed()) return;
            var ctx = new InteractionContext { Interactor = cam.transform, IsVR = false };

            if (_carried is Lifebuoy buoy)
            {
                // throw in an arc to where the player aims (the water near the car, the car roof ...)
                Ray r = AimRay();
                Vector3 target;
                if (Physics.Raycast(r, out var th, 25f, interactMask, QueryTriggerInteraction.Ignore)) target = th.point;
                else
                {
                    var w = Object.FindObjectOfType<Audio.WeatherController>();
                    float wy = w != null && w.waterPlane != null ? w.waterPlane.position.y : transform.position.y;
                    float t = r.direction.y < -0.02f ? (wy - r.origin.y) / r.direction.y : 12f;
                    target = r.GetPoint(Mathf.Clamp(t, 2f, 14f));
                }
                _carried = null;
                SetCollidersEnabled(buoy, true);
                buoy.ThrowTowards(target);
                buoy.NotifyReleased(cam.transform);
                return;
            }
            if (_carried != null)
            {
                // which gap? 1) the open gap aimed at, 2) the open gap nearest to the aim point (player within 3.5 m),
                // 3) the open gap nearest to the carried bag (within its snap radius, the same for every gap),
                // 4) a closed gap aimed at (it hands the bag to the nearest open gap of its barrier, or explains)
                BarrierGap target = gap != null && !gap.Closed ? gap : null;
                Vector3 aim = AimHit(out var ah) ? ah.point : cam.transform.position;
                float best = float.MaxValue;
#if UNITY_6000_0_OR_NEWER
                var allGaps = FindObjectsByType<BarrierGap>(FindObjectsSortMode.None);
#else
                var allGaps = FindObjectsOfType<BarrierGap>();
#endif
                if (target == null)
                    foreach (var s in allGaps)
                    {
                        if (s.Closed || s.SnapDistance(cam.transform.position) > 3.5f) continue;
                        float e = s.SnapDistance(aim);
                        if (e < best) { best = e; target = s; }
                    }
                if (target == null)
                    foreach (var s in allGaps)
                    {
                        if (s.Closed) continue;
                        float d = s.SnapDistance(_carried.transform.position);
                        if (d <= s.desktopSnapRadius && d < best) { best = d; target = s; }
                    }
                if (target == null) target = gap;
                if (target != null)
                {
                    var bag = _carried;
                    SetCollidersEnabled(bag, true);
                    if (target.TryPlace(bag, true)) { bag.NotifyReleased(cam.transform); _carried = null; return; }   // snapped into a gap
                    Drop();   // rejected (the barrier says why): put it down so another bag can be picked up
                    return;
                }
                Drop();
                return;
            }
            if (hit != null && hit.CanInteract) { hit.Interact(ctx); return; }
            if (grab != null && !grab.IsSocketed) PickUp(grab);
        }

        /// <summary>Stage 13j: puts an item straight into the hand (the lifebuoy pulled back on its rope). False when the
        /// hand already carries something.</summary>
        public bool TakeIntoHand(GrabbableItem item)
        {
            if (item == null || _carried != null) return false;
            PickUp(item);
            return true;
        }

        void PickUp(GrabbableItem item)
        {
            _carried = item;
            item.transform.SetParent(holdPoint, true);
            item.transform.localPosition = Vector3.zero;
            item.transform.localRotation = Quaternion.identity;
            if (item.Body != null) item.Body.isKinematic = true;
            SetCollidersEnabled(item, false);   // the carried item must not block the aim ray
            item.NotifyGrabbed(cam.transform);
        }

        static void SetCollidersEnabled(GrabbableItem item, bool enabled)
        {
            if (item == null) return;
            foreach (var c in item.GetComponentsInChildren<Collider>(true)) c.enabled = enabled;
        }

        void Drop()
        {
            var item = _carried; _carried = null;
            SetCollidersEnabled(item, true);
            item.transform.SetParent(null, true);
            if (item.Body != null)
            {
                item.Body.isKinematic = false;
#if UNITY_6000_0_OR_NEWER
                item.Body.linearVelocity = cam.transform.forward * 1f;
#else
                item.Body.velocity = cam.transform.forward * 1f;
#endif
            }
            item.NotifyReleased(cam.transform);
        }
    }
}
