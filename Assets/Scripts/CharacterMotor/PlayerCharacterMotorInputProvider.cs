using UnityEngine;

namespace CharacterMotor
{
    public class PlayerCharacterMotorInputProvider : MonoBehaviour, ICharacterMotorInputProvider
    {
        private InputSystemActions inputActions;

        private void Awake()
        {
            inputActions = new InputSystemActions();
        }

        private void OnEnable()
        {
            inputActions.Player.Enable();
        }

        private void OnDisable()
        {
            inputActions.Player.Disable();
        }

        public CharacterMotorInput GetMotorInput()
        {
            return new CharacterMotorInput()
            {
                Move = inputActions.Player.Move.ReadValue<Vector2>(),
                Jump = inputActions.Player.Jump.WasPressedThisFrame(),
                LongJump = inputActions.Player.Jump.IsPressed(),
                Sprint = inputActions.Player.Sprint.WasPressedThisFrame(),
                LongSprint = inputActions.Player.Sprint.IsPressed()
            };
        }
    }

}