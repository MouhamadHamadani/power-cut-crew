using PowerCutCrew.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PowerCutCrew.Net
{
    /// <summary>One frame of player intent, from a human or from a bot.</summary>
    public struct PlayerFrame
    {
        public Vector2 Move;        // x = strafe, y = forward
        public float YawDelta;      // degrees this frame
        public float PitchDelta;    // degrees this frame (positive looks down)
        public bool Jump, Sprint, Crouch;
        public bool Interact;       // E or LMB pressed this frame
        public bool InteractHeld;   // E held (hold interactions: pour, fill)
        public bool Drop;           // Q pressed this frame
        public bool Throw;          // RMB pressed this frame
        public bool UseHeld;        // RMB held (an item that works while it is held down: the extinguisher)
    }

    public interface IPlayerInput
    {
        PlayerFrame Read(PlayerController player, float deltaTime);
    }

    /// <summary>Keyboard/mouse/gamepad through the generated PlayerControls wrapper.</summary>
    public class HumanInput : IPlayerInput, System.IDisposable
    {
        private readonly PlayerControls _controls = new PlayerControls();

        /// <summary>A menu (the shift summary) wants the mouse: no walking, no looking, the cursor is free.</summary>
        public static bool UiCapture
        {
            get => _uiCapture;
            set { _uiCapture = value; ApplyCursor(); }
        }

        /// <summary>The pause menu is open: same as a captured UI, and it stays that way whatever the shift screens do meanwhile.</summary>
        public static bool PauseOpen
        {
            get => _pauseOpen;
            set { _pauseOpen = value; ApplyCursor(); }
        }

        private static bool _uiCapture, _pauseOpen;
        private static int _live;   // local human players right now

        private const string GameplayScenePrefix = "Street_";

        /// <summary>
        /// The cursor is locked only while a street is the active scene and a local human player is in it, and no menu holds the mouse. Everywhere else (the
        /// main menu after leaving a session, credits, lobby) it is free: the menu used to stay locked and unclickable after Pause > Leave.
        /// </summary>
        /// <summary>Should the cursor be locked right now? (Unity itself refuses a lock while the window has no focus, as in batch test runs: tests read this instead of Cursor.lockState.)</summary>
        public static bool ShouldLockCursor => _live > 0 && InGameplayScene() && !_uiCapture && !_pauseOpen;

        private static void ApplyCursor()
        {
            bool free = !ShouldLockCursor;
            Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = free;
        }

        private static bool InGameplayScene() => SceneManager.GetActiveScene().name.StartsWith(GameplayScenePrefix);

        /// <summary>A menu is showing: nothing captured, nothing paused, the cursor free and visible.</summary>
        public static void ResetForMenu()
        {
            _uiCapture = false;
            _pauseOpen = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Hook()
        {
            _live = 0;
            _uiCapture = _pauseOpen = false;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!scene.name.StartsWith(GameplayScenePrefix) && !InGameplayScene()) { ResetForMenu(); }
        }

        public HumanInput()
        {
            _controls.Player.Enable();
            _live++;
            ApplyCursor();
        }

        public PlayerFrame Read(PlayerController player, float deltaTime)
        {
            if (_uiCapture || _pauseOpen) { return default; }
            var p = _controls.Player;
            Vector2 look = p.Look.ReadValue<Vector2>() * PlayerTuning.Instance.LookSensitivity * 10f * GameSettings.SensitivityScale;
            return new PlayerFrame
            {
                Move = p.Move.ReadValue<Vector2>(),
                YawDelta = look.x,
                PitchDelta = GameSettings.InvertY ? look.y : -look.y,
                Jump = p.Jump.IsPressed(),
                Sprint = p.Sprint.IsPressed(),
                Crouch = p.Crouch.IsPressed(),
                Interact = p.Interact.WasPressedThisFrame() || p.Grab.WasPressedThisFrame(),
                InteractHeld = p.Interact.IsPressed(),
                Drop = p.Drop.WasPressedThisFrame(),
                Throw = p.UseHit.WasPressedThisFrame(),
                UseHeld = p.UseHit.IsPressed(),
            };
        }

        public void Dispose()
        {
            _controls.Dispose();
            _live = Mathf.Max(0, _live - 1);
            ApplyCursor();
        }
    }
}
