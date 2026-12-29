using UnityEngine;
using UnityEngine.InputSystem;
using PickleballGame.Core;

namespace PickleballGame.InputSystemLayer
{
    /// <summary>
    /// Pure-keyboard Matchpoint-style input using Unity Input System.
    /// P1: WASD + F(Drive)/G(Dink)/R(Slice)/T(Lob) + LShift (plus J/K/L/I when solo vs Bot).
    /// P2: Arrows + Numpad 1/2/3/0 or , . / RCtrl + RShift.
    /// </summary>
    public class KeyboardPlayerInput : MonoBehaviour, IPlayerInputSource
    {
        [SerializeField] private int playerIndex = 0;
        [SerializeField] private bool allowAltKeysForSolo = true;

        private ShotType _prevHeld = ShotType.None;

        Technique lastKey;
        public void Configure(int index, bool allowSoloAlt)
        {
            playerIndex = index;
            allowAltKeysForSolo = allowSoloAlt;
            _prevHeld = ShotType.None;
        }

        public void ResetState()
        {
            _prevHeld = ShotType.None;
        }

        public PlayerInputState SampleInput(float dt)
        {
            var kb = Keyboard.current;
            var state = new PlayerInputState();
            if (kb == null) return state;

            if (playerIndex == 0)
            {
                float x = (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
                float y = (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f);
                state.MoveDir = Vector2.ClampMagnitude(new Vector2(x, y), 1f);
                state.SprintHeld = kb.leftShiftKey.isPressed;

                bool drive = kb.fKey.isPressed || (allowAltKeysForSolo && kb.jKey.isPressed);
                bool dink  = kb.gKey.isPressed || (allowAltKeysForSolo && kb.kKey.isPressed);
                bool slice = kb.rKey.isPressed || (allowAltKeysForSolo && kb.lKey.isPressed);
                bool lob   = kb.tKey.isPressed || (allowAltKeysForSolo && kb.iKey.isPressed);

                if (drive) state.HeldShot = ShotType.Drive;
                else if (dink) state.HeldShot = ShotType.Dink;
                else if (slice) state.HeldShot = ShotType.Slice;
                else if (lob) state.HeldShot = ShotType.Lob;

                state.ServePressed = kb.spaceKey.wasPressedThisFrame
                    || kb.fKey.wasPressedThisFrame
                    || kb.gKey.wasPressedThisFrame
                    || (allowAltKeysForSolo && (kb.jKey.wasPressedThisFrame || kb.kKey.wasPressedThisFrame));
            }
            else
            {
                float x = (kb.rightArrowKey.isPressed ? 1f : 0f) - (kb.leftArrowKey.isPressed ? 1f : 0f);
                float y = (kb.upArrowKey.isPressed ? 1f : 0f) - (kb.downArrowKey.isPressed ? 1f : 0f);
                state.MoveDir = Vector2.ClampMagnitude(new Vector2(x, y), 1f);
                // P2's camera looks along -Z. Screen right maps to world -X.
                state.MoveDir = -state.MoveDir;
                state.SprintHeld = kb.rightShiftKey.isPressed;

                bool drive = kb.numpad1Key.isPressed || kb.commaKey.isPressed;
                bool dink  = kb.numpad2Key.isPressed || kb.periodKey.isPressed;
                bool slice = kb.numpad3Key.isPressed || kb.slashKey.isPressed;
                bool lob   = kb.numpad0Key.isPressed || kb.rightCtrlKey.isPressed;

                if (drive) state.HeldShot = ShotType.Drive;
                else if (dink) state.HeldShot = ShotType.Dink;
                else if (slice) state.HeldShot = ShotType.Slice;
                else if (lob) state.HeldShot = ShotType.Lob;

                state.ServePressed = kb.enterKey.wasPressedThisFrame
                    || kb.numpad1Key.wasPressedThisFrame
                    || kb.commaKey.wasPressedThisFrame;
            }

            bool p1=playerIndex==0;
            var key=(p1?kb.qKey:kb.numpad4Key).isPressed ? Technique.Topspin :
                    (p1?kb.eKey:kb.numpad5Key).isPressed ? Technique.Reset :
                    (p1?kb.xKey:kb.numpad6Key).isPressed ? Technique.SpeedUp :
                    (p1?kb.zKey:kb.numpad7Key).isPressed ? Technique.Block :
                    (p1?kb.cKey:kb.numpad8Key).isPressed ? Technique.Erne : Technique.None;
            if(key!=Technique.None)
                state.HeldShot=key==Technique.Reset || key==Technique.Block ? ShotType.Dink : ShotType.Drive;
            state.Special=state.HeldShot==ShotType.None && _prevHeld!=ShotType.None ? lastKey : key;
            lastKey=key;
            if (_prevHeld != ShotType.None && state.HeldShot == ShotType.None)
            {
                state.ReleasedShot = _prevHeld;
            }
            _prevHeld = state.HeldShot;
            return state;
        }
    }
}
