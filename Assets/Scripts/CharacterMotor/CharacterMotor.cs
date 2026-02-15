using System;
using System.Collections.Generic;
using Physics;
using UnityEngine;

namespace  CharacterMotor
{
    [RequireComponent(typeof(CharacterController))]
    public class CharacterMotor : MonoBehaviour
    {
        [Header("Move")]

        [Tooltip("The speed at which the character aligns with gravity.")]
        [Range(0f, 1f)]
        [SerializeField] private float gravityAlignmentSpeed = 0.1f;

        [Tooltip("The move settings used when there is no movement input.")]
        [SerializeField] private MoveSettings idleMoveSettings = new MoveSettings
        {
            Force = 10f,
            SpeedLimit = 0f
        };

        [Tooltip("The move settings used when the character is walking.")]
        [SerializeField] private MoveSettings walkMoveSettings = new MoveSettings
        {
            Force = 5f,
            SpeedLimit = 5f
        };

        [Tooltip("The move settings used when the character starts sprinting.")]
        [SerializeField] private MoveSettings sprintMoveSettings = new MoveSettings
        {
            Force = 20f,
            SpeedLimit = 20f
        };

        [Tooltip("The move settings used when the character continues sprinting.")]
        [SerializeField] private MoveSettings longSprintMoveSettings = new MoveSettings
        {
            Force = 10f,
            SpeedLimit = 10f
        };

        [Tooltip("The move settings used when the character is midair.")]
        [SerializeField] private MoveSettings midairMoveSettings = new MoveSettings
        {
            Force = 3f,
            SpeedLimit = 3f
        };

        [Header("Jump")]

        [Tooltip("The time before touching the ground within which a grounded jump can be buffered for the character to perform upon landing.")]
        [Min(0f)]
        [SerializeField] private float groundedJumpBufferPeriod = 0.5f;

        [Tooltip("The time after leaving the ground (without jumping) within which the character is still allowed to perform a grounded jump.")]
        [Min(0f)]
        [SerializeField] private float groundedJumpGracePeriod = 0.5f;

        [Tooltip("The jump settings used for a grounded jump and then any consecutive air jumps.")]
        [SerializeField] private List<JumpSettings> consecutiveJumpSettings = new List<JumpSettings>()
        {
            new JumpSettings
            {
                Force = 7.5f,
                GravityDamping = 0.2f,
            },
            new JumpSettings()
            {
                Force = 5f,
                GravityDamping = 0.1f,
            },
        };

        private ICharacterMotorInputProvider inputProvider;
        private IGravityProvider gravityProvider;
        private CharacterController controller;

        private Vector3 targetVelocity;
        private bool isGrounded;
        private float timeSinceGroundedChanged;
        private float timeSinceGroundedJumpInputBuffered;
        private int nextJumpIndex;

        private void Awake()
        {
            inputProvider = GetComponent<ICharacterMotorInputProvider>();
            gravityProvider = GetComponent<IGravityProvider>();
            controller = GetComponent<CharacterController>();
        }

        private void OnEnable()
        {
            targetVelocity = controller.velocity;
            isGrounded = controller.isGrounded;
            timeSinceGroundedChanged = float.PositiveInfinity;
            timeSinceGroundedJumpInputBuffered = float.PositiveInfinity;
            nextJumpIndex = 0;
        }

        private void Update()
        {
            // Synchronise the grounded state with the character controller's grounded state.
            if (controller.isGrounded != isGrounded)
            {
                isGrounded = controller.isGrounded;
                timeSinceGroundedChanged = 0f;

                // Reset the jump index to the grounded jump if now grounded.
                if (isGrounded) nextJumpIndex = 0;
            }
            else
            {
                timeSinceGroundedChanged += Time.deltaTime;
            }

            // Get the provided gravity for the current position.
            var gravity = gravityProvider != null ? gravityProvider.GetGravity(transform.position) : Vector3.zero;
            var gravityDirection = gravity.normalized;

            // Align the character's up vector with gravity.
            if (gravityAlignmentSpeed > 0f && gravity.sqrMagnitude > 0f)
            {
                var alignedUp = Vector3.Slerp(transform.up, -gravityDirection, gravityAlignmentSpeed);
                var rotationCorrection = Quaternion.FromToRotation(transform.up, alignedUp);
                transform.rotation = rotationCorrection * transform.rotation;
            }

            // Prevent velocity from gravity from accumulating indefinitely when grounded.
            if (isGrounded)
            {
                var accumulatedFallVelocity = Vector3.Dot(targetVelocity, gravityDirection) * gravityDirection;
                targetVelocity -= accumulatedFallVelocity;
            }

            // Add continuous gravity force, regardless of whether grounded or not (to handle slopes correctly).
            targetVelocity += gravity * Time.deltaTime;

            // Get the provided input for the current frame.
            var input = inputProvider != null ? inputProvider.GetMotorInput() : new CharacterMotorInput();

            // Add continuous move force.
            var moveSettings = DetermineMoveSettings(input);
            var moveForce = CalculateMoveForce(input.Move, moveSettings);
            targetVelocity.x += moveForce.x * Time.deltaTime;
            targetVelocity.z += moveForce.z * Time.deltaTime;

            // Check for a grounded jump if the character is grounded or hasn't been in midair for too long.
            if (nextJumpIndex == 0 && (isGrounded || timeSinceGroundedChanged <= groundedJumpGracePeriod))
            {
                // Update the grounded jump input buffer to allow for imprecise jump inputs shortly before landing.
                if (input.Jump) timeSinceGroundedJumpInputBuffered = 0f;
                else timeSinceGroundedJumpInputBuffered += Time.deltaTime;

                // Add instant grounded jump force if the grounded jump input was buffered recently enough.
                if (timeSinceGroundedJumpInputBuffered <= groundedJumpBufferPeriod)
                {
                    Debug.Log($"{name} {typeof(CharacterMotor)} add grounded jump.");
                    var jumpForce = CalculateJumpForce(consecutiveJumpSettings[nextJumpIndex], gravityDirection);
                    targetVelocity += jumpForce;
                    ++nextJumpIndex;
                    timeSinceGroundedJumpInputBuffered = float.PositiveInfinity;
                }
            }
            else
            {
                // Bypass the grounded jump entirely so that the character is restricted to air jumps until grounded again.
                if (nextJumpIndex == 0)
                {
                    Debug.Log($"{name} {typeof(CharacterMotor)} bypass grounded jump.");
                    ++nextJumpIndex;
                    timeSinceGroundedJumpInputBuffered = float.PositiveInfinity;
                }

                // Add instant air jump force if there are any consecutive jumps left.
                if (input.Jump && nextJumpIndex < consecutiveJumpSettings.Count)
                {
                    Debug.Log($"{name} {typeof(CharacterMotor)} add air jump {nextJumpIndex}.");
                    var jumpForce = CalculateJumpForce(consecutiveJumpSettings[nextJumpIndex], gravityDirection);
                    targetVelocity += jumpForce;
                    ++nextJumpIndex;
                }
            }

            // Add continuous long jump damping.
            if (nextJumpIndex > 0 && input.LongJump)
            {
                var longJumpDamping = CalculateLongJumpDamping(consecutiveJumpSettings[nextJumpIndex - 1], gravity);
                targetVelocity += longJumpDamping * Time.deltaTime;
            }

            // Apply the target velocity to the character controller.
            controller.Move(targetVelocity * Time.deltaTime);
        }

        private Vector3 CalculateJumpForce(JumpSettings jumpSettings, Vector3 gravityDirection) {
            // Jump immediately through the vertical axis.
            var upForce = transform.up * jumpSettings.Force;

            // Counteract the current velocity through the gravity direction so the jump is consistent regardless of whether the character is falling or rising.
            var counteractForce = transform.up * Vector3.Dot(targetVelocity, gravityDirection);

            Debug.Log($"{name} {typeof(CharacterMotor)} add jump force {upForce} and counter force {counteractForce}");
            return upForce + counteractForce;
        }

        private Vector3 CalculateLongJumpDamping(JumpSettings jumpSettings, Vector3 gravity)
        {
            // Don't damp if the character is falling.
            var isDescending = Vector3.Dot(targetVelocity, gravity) > 0f;
            if (isDescending) return Vector3.zero;

            // Damp against gravity to partially counteract it and cause a longer jump.
            var damping = -gravity * jumpSettings.GravityDamping;
            Debug.Log($"{name} {typeof(CharacterMotor)} add long jump damping {damping}");
            return damping;
        }

        private MoveSettings DetermineMoveSettings(CharacterMotorInput input)
        {
            if (!isGrounded) return midairMoveSettings;
            if (input.Sprint) return sprintMoveSettings;
            if (input.LongSprint) return longSprintMoveSettings;
            if (input.Move.sqrMagnitude > 0f) return walkMoveSettings;
            return idleMoveSettings;
        }

        private Vector3 CalculateMoveForce(Vector2 moveInput, MoveSettings moveSettings)
        {
            // Normalise the move input if its magnitude is greater than 1 to prevent faster diagonals.
            moveInput = moveInput.sqrMagnitude > 1f ? moveInput.normalized : moveInput;

            // Transform the move input to the character's local space.
            var moveDirection = transform.right * moveInput.x + transform.forward * moveInput.y;

            // Calculate the target velocity in the move direction.
            var moveVelocity = moveDirection * moveSettings.SpeedLimit;

            // Calculate the current velocity projected onto the character's local horizontal plane.
            var verticalVelocity = Vector3.Dot(targetVelocity, transform.up) * transform.up;
            var currentVelocity = targetVelocity - verticalVelocity;

            // Calculate the required force to reach the target velocity.
            var force = (moveVelocity - currentVelocity) * moveSettings.Force;
            return force;
        }

        [Serializable]
        public struct MoveSettings
        {
            [Tooltip("The force with which the character will move.")]
            [Min(0f)]
            public float Force;

            [Tooltip("The maximum speed the character will reach when moving.")]
            [Min(0f)]
            public float SpeedLimit;
        }

        [Serializable]
        public struct JumpSettings
        {
            [Tooltip("The force with which the character will jump.")]
            [Min(0f)]
            public float Force;

            [Tooltip("The multiplier applied to gravity while long jumping to allow for variable jump height.")]
            [Range(0f, 1f)]
            public float GravityDamping;
        }
    }
}
