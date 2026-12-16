using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ReScriptum.Player
{
    /// <summary>
    /// Single place that reads player input (keyboard + mouse + gamepad) and exposes it to gameplay scripts.
    /// Actions are built in code, so no .inputactions asset is needed at this stage.
    /// This script only REPORTS input. It does not move or attack anything.
    /// </summary>
    public class PlayerInputReader : MonoBehaviour
    {
        [Header("Vertical input")]
        [Tooltip("How far W/S (or the stick) must be pushed to count as 'up' or 'down'.")]
        [SerializeField, Range(0.1f, 0.9f)] private float verticalThreshold = 0.5f;

        [Header("Debug")]
        [SerializeField] private bool logInputToConsole = true;
        [SerializeField] private bool showDebugOverlay = true;

        // ---- Events: fired once at the moment of press/release ----
        public event Action JumpPressed;
        public event Action JumpReleased;
        public event Action DodgePressed;
        public event Action AttackPressed;
        public event Action HeavyAttackPressed;
        public event Action BlockPressed;
        public event Action BlockReleased;
        public event Action InteractPressed;
        public event Action PausePressed;
        public event Action SwitchWeaponPressed;
        public event Action InventoryPressed;
        public event Action UsePotionPressed;

        // ---- Polled state: read every frame when needed ----
        /// <summary>Movement on both axes: X = left/right, Y = up/down. Range -1..1.</summary>
        public Vector2 Move => move.ReadValue<Vector2>();
        public float MoveX => Move.x;
        public float MoveY => Move.y;
        public bool UpHeld => MoveY >= verticalThreshold;
        public bool DownHeld => MoveY <= -verticalThreshold;
        public bool JumpHeld => jump.IsPressed();
        public bool BlockHeld => block.IsPressed();

        private InputAction move;
        private InputAction jump;
        private InputAction dodge;
        private InputAction attack;
        private InputAction heavyAttack;
        private InputAction block;
        private InputAction interact;
        private InputAction pause;
        private InputAction switchWeapon;
        private InputAction inventoryAction;
        private InputAction usePotion;

        private void Awake()
        {
            BuildActions();
        }

        private void OnEnable()
        {
            SetGameplayInputEnabled(true);
            pause.Enable();
        }

        private void OnDisable()
        {
            SetGameplayInputEnabled(false);
            pause.Disable();
        }

        private void OnDestroy()
        {
            move.Dispose();
            jump.Dispose();
            dodge.Dispose();
            attack.Dispose();
            heavyAttack.Dispose();
            block.Dispose();
            interact.Dispose();
            switchWeapon.Dispose();
            inventoryAction.Dispose();
            usePotion.Dispose();
            pause.Dispose();
        }

        /// <summary>
        /// Turns gameplay input on or off (for example during dialogue or cutscenes).
        /// Pause stays active so the player can always open the pause menu.
        /// </summary>
        public void SetGameplayInputEnabled(bool enabled)
        {
            if (enabled)
            {
                move.Enable();
                jump.Enable();
                dodge.Enable();
                attack.Enable();
                heavyAttack.Enable();
                block.Enable();
                interact.Enable();
                switchWeapon.Enable();
                inventoryAction.Enable();
                usePotion.Enable();
            }
            else
            {
                move.Disable();
                jump.Disable();
                dodge.Disable();
                attack.Disable();
                heavyAttack.Disable();
                block.Disable();
                interact.Disable();
                switchWeapon.Disable();
                inventoryAction.Disable();
                usePotion.Disable();
            }
        }

        private void BuildActions()
        {
            // Move: WASD and arrow keys, or the left stick. Up/down are real axes, not just decoration.
            // mode=1 (Digital, not normalized): holding W + D gives (1, 1), so holding Up never slows running.
            move = new InputAction("Move", InputActionType.Value);
            move.AddCompositeBinding("2DVector(mode=1)")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            move.AddCompositeBinding("2DVector(mode=1)")
                .With("Up", "<Keyboard>/upArrow")
                .With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow")
                .With("Right", "<Keyboard>/rightArrow");
            move.AddBinding("<Gamepad>/leftStick");

            // Buttons. To change a key, edit the path strings below.
            jump = CreateButton("Jump", "<Keyboard>/space", "<Gamepad>/buttonSouth");
            dodge = CreateButton("Dodge", "<Keyboard>/leftShift", "<Gamepad>/buttonEast");
            attack = CreateButton("Attack", "<Mouse>/leftButton", "<Gamepad>/buttonWest");
            block = CreateButton("Block", "<Mouse>/rightButton", "<Gamepad>/leftTrigger");

            // PROVISIONAL: heavy attack input is not decided yet. Q / right trigger is a placeholder.
            heavyAttack = CreateButton("HeavyAttack", "<Keyboard>/q", "<Gamepad>/rightTrigger");

            interact = CreateButton("Interact", "<Keyboard>/e", "<Gamepad>/buttonNorth");
            pause = CreateButton("Pause", "<Keyboard>/escape", "<Gamepad>/start");
            switchWeapon = CreateButton("SwitchWeapon", "<Keyboard>/tab", "<Gamepad>/rightShoulder");
            inventoryAction = CreateButton("Inventory", "<Keyboard>/i", "<Gamepad>/select");
            usePotion = CreateButton("UsePotion", "<Keyboard>/h", "<Gamepad>/dpad/up");

            // Wire events: 'performed' = button went down, 'canceled' = button released.
            jump.performed += _ => Raise(JumpPressed, "Jump pressed");
            jump.canceled += _ => Raise(JumpReleased, "Jump released");
            dodge.performed += _ => Raise(DodgePressed, "Dodge pressed");
            attack.performed += _ => Raise(AttackPressed, "Attack pressed");
            heavyAttack.performed += _ => Raise(HeavyAttackPressed, "Heavy attack pressed");
            block.performed += _ => Raise(BlockPressed, "Block pressed");
            block.canceled += _ => Raise(BlockReleased, "Block released");
            interact.performed += _ => Raise(InteractPressed, "Interact pressed");
            pause.performed += _ => Raise(PausePressed, "Pause pressed");
            switchWeapon.performed += _ => Raise(SwitchWeaponPressed, "Switch weapon pressed");
            inventoryAction.performed += _ => Raise(InventoryPressed, "Inventory pressed");
            usePotion.performed += _ => Raise(UsePotionPressed, "Use potion pressed");
        }

        private static InputAction CreateButton(string actionName, params string[] bindingPaths)
        {
            var action = new InputAction(actionName, InputActionType.Button);
            foreach (string path in bindingPaths)
            {
                action.AddBinding(path);
            }
            return action;
        }

        private void Raise(Action handler, string message)
        {
            if (logInputToConsole)
            {
                Debug.Log("[Input] " + message);
            }
            handler?.Invoke();
        }

        private void OnGUI()
        {
            if (!showDebugOverlay)
            {
                return;
            }

            Vector2 m = Move;
            string text =
                "Move: (" + m.x.ToString("0.00") + ", " + m.y.ToString("0.00") + ")\n" +
                "Up: " + UpHeld + "   Down: " + DownHeld + "\n" +
                "Jump held: " + JumpHeld + "   Block held: " + BlockHeld;
            GUI.Label(new Rect(10f, 10f, 400f, 80f), text);
        }
    }
}
