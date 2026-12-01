using UnityEngine;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
#endif

namespace BorrowedShadow
{
    /// <summary>
    /// All keyboard/mouse reads go through here, so the rest of the game does not care
    /// which input backend is active, and the auto-demo can drive the shadow player.
    /// </summary>
    public static class GameInput
    {
        // Bot overrides (used by AutoDemo).
        public static bool BotActive;
        public static float BotMove;
        public static bool BotJumpHeld;
        static bool botJumpQueued;

        public static void BotQueueJump() => botJumpQueued = true;

        static bool botInteractQueued, botConfirmQueued;
        public static void BotQueueInteract() => botInteractQueued = true;
        public static void BotQueueConfirm() => botConfirmQueued = true;

        /// <summary>F: grab / pull. Read once per frame.</summary>
        public static bool ConsumeInteractPressed()
        {
            if (BotActive)
            {
                bool q = botInteractQueued;
                botInteractQueued = false;
                return q;
            }
            return InteractDown;
        }

        /// <summary>Enter: go on to the next room. Read once per frame.</summary>
        public static bool ConsumeConfirmPressed()
        {
            if (BotActive)
            {
                bool q = botConfirmQueued;
                botConfirmQueued = false;
                return q;
            }
            return ConfirmDown;
        }

        // Bot mouse (used by AutoDemo to test dragging furniture).
        public static bool BotMouseActive;
        public static Vector2 BotMousePosition;
        public static bool BotMouseHeld;
        static int botMouseDownFrame = -1;

        /// <summary>Press the bot mouse; RoomEditor sees the press on the next frame's Update.</summary>
        public static void BotMousePress()
        {
            BotMouseHeld = true;
            botMouseDownFrame = Time.frameCount + 1;
        }

        public static void ResetBot()
        {
            BotActive = false;
            BotMove = 0f;
            BotJumpHeld = false;
            botJumpQueued = false;
            botInteractQueued = false;
            botConfirmQueued = false;
            BotMouseActive = false;
            BotMouseHeld = false;
            botMouseDownFrame = -1;
            BotClimb = 0f;
        }

        public static Vector2 MousePosition => BotMouseActive ? BotMousePosition : MousePositionRaw;
        public static bool MouseDown => BotMouseActive ? botMouseDownFrame == Time.frameCount : MouseDownRaw;
        public static bool MouseHeld => BotMouseActive ? BotMouseHeld : MouseHeldRaw;

        public static float Move
        {
            get
            {
                if (BotActive) return BotMove;
                float v = 0f;
                if (Left) v -= 1f;
                if (Right) v += 1f;
                return v;
            }
        }

        /// <summary>True on the frame jump was pressed. Read once per frame.</summary>
        public static bool ConsumeJumpPressed()
        {
            if (BotActive)
            {
                bool q = botJumpQueued;
                botJumpQueued = false;
                return q;
            }
            return JumpDown;
        }

        public static bool JumpHeld => BotActive ? BotJumpHeld : JumpHeldRaw;

        // Climbing rope shadows (they work as ladders): W / Up climbs, S / Down goes down.
        public static float BotClimb;
        /// <summary>+1 up, -1 down, 0 neither.</summary>
        public static float Climb
        {
            get
            {
                if (BotActive) return BotClimb;
                float v = 0f;
                if (UpHeld) v += 1f;
                if (DownHeld) v -= 1f;
                return v;
            }
        }
        /// <summary>True if the jump pressed this frame was Space (not W / Up, which also climb).</summary>
        public static bool JumpWasSpace => BotActive || SpaceDown;

#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        static Keyboard K => Keyboard.current;
        static Mouse M => Mouse.current;
        public static bool MenuUpPressed => K != null && (K.upArrowKey.wasPressedThisFrame || K.wKey.wasPressedThisFrame);
        public static bool MenuDownPressed => K != null && (K.downArrowKey.wasPressedThisFrame || K.sKey.wasPressedThisFrame);
        public static bool MenuLeftPressed => K != null && (K.leftArrowKey.wasPressedThisFrame || K.aKey.wasPressedThisFrame);
        public static bool MenuRightPressed => K != null && (K.rightArrowKey.wasPressedThisFrame || K.dKey.wasPressedThisFrame);
        static bool Left => K != null && (K.aKey.isPressed || K.leftArrowKey.isPressed);
        static bool Right => K != null && (K.dKey.isPressed || K.rightArrowKey.isPressed);
        static bool JumpDown => K != null && (K.spaceKey.wasPressedThisFrame || K.wKey.wasPressedThisFrame || K.upArrowKey.wasPressedThisFrame);
        static bool JumpHeldRaw => K != null && (K.spaceKey.isPressed || K.wKey.isPressed || K.upArrowKey.isPressed);
        public static bool ToggleModePressed => K != null && (K.leftShiftKey.wasPressedThisFrame || K.rightShiftKey.wasPressedThisFrame);
        public static bool SunPrev => K != null && K.qKey.wasPressedThisFrame;
        public static bool SunNext => K != null && K.eKey.wasPressedThisFrame;
        public static bool RestartPressed => K != null && K.rKey.wasPressedThisFrame;
        public static bool QuitPressed => K != null && K.escapeKey.wasPressedThisFrame;
        public static bool PreviewTogglePressed => K != null && K.tabKey.wasPressedThisFrame;
        static bool InteractDown => K != null && K.fKey.wasPressedThisFrame;
        static bool ConfirmDown => K != null && (K.enterKey.wasPressedThisFrame || K.numpadEnterKey.wasPressedThisFrame);
        static Vector2 MousePositionRaw => M != null ? M.position.ReadValue() : Vector2.zero;
        static bool MouseDownRaw => M != null && M.leftButton.wasPressedThisFrame;
        static bool MouseHeldRaw => M != null && M.leftButton.isPressed;
        static bool UpHeld => K != null && (K.wKey.isPressed || K.upArrowKey.isPressed);
        static bool DownHeld => K != null && (K.sKey.isPressed || K.downArrowKey.isPressed);
        static bool SpaceDown => K != null && K.spaceKey.wasPressedThisFrame;
#else
        public static bool MenuUpPressed => Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W);
        public static bool MenuDownPressed => Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S);
        public static bool MenuLeftPressed => Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A);
        public static bool MenuRightPressed => Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D);
        static bool Left => Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow);
        static bool Right => Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow);
        static bool JumpDown => Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow);
        static bool JumpHeldRaw => Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow);
        public static bool ToggleModePressed => Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift);
        public static bool SunPrev => Input.GetKeyDown(KeyCode.Q);
        public static bool SunNext => Input.GetKeyDown(KeyCode.E);
        public static bool RestartPressed => Input.GetKeyDown(KeyCode.R);
        public static bool QuitPressed => Input.GetKeyDown(KeyCode.Escape);
        public static bool PreviewTogglePressed => Input.GetKeyDown(KeyCode.Tab);
        static bool InteractDown => Input.GetKeyDown(KeyCode.F);
        static bool ConfirmDown => Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
        static Vector2 MousePositionRaw => Input.mousePosition;
        static bool MouseDownRaw => Input.GetMouseButtonDown(0);
        static bool MouseHeldRaw => Input.GetMouseButton(0);
        static bool UpHeld => Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow);
        static bool DownHeld => Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow);
        static bool SpaceDown => Input.GetKeyDown(KeyCode.Space);
#endif
    }
}
