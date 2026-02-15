using UnityEngine;

namespace CharacterMotor
{
    public interface ICharacterMotorInputProvider
    {
        CharacterMotorInput GetMotorInput();
    }

    public struct CharacterMotorInput
    {
        public Vector2 Move;
        public bool Jump;
        public bool LongJump;
        public bool Sprint;
        public bool LongSprint;
    }
}
