using Physics;
using UnityEngine;

public class RadialGravityProvider : MonoBehaviour, IGravityProvider
{
    [SerializeField] private float gravityStrength = 9.81f;
    [SerializeField] private Transform gravityCenter;

    public Vector3 GetGravity(Vector3 position)
    {
        var directionToCenter = (gravityCenter.position - position).normalized;
        return directionToCenter * gravityStrength;
    }
}
