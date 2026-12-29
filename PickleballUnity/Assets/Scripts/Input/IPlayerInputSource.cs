using UnityEngine;
using PickleballGame.Core;

namespace PickleballGame.InputSystemLayer
{
    public struct PlayerInputState
    {
        public Vector2 MoveDir;
        public ShotType HeldShot;
        public Technique Special;
        public ShotType ReleasedShot;
        public bool SprintHeld;
        public bool ServePressed;
    }

    /// <summary>
    /// Decoupled input contract so Local Keyboard, Bot AI, and future
    /// Online Multiplayer (NetworkInputSource) all share identical gameplay.
    /// </summary>
    public interface IPlayerInputSource
    {
        PlayerInputState SampleInput(float dt);
        void ResetState();
    }
}
