using UnityEngine;
using Physics;

public class ConstantGravityProvider : MonoBehaviour, IGravityProvider
{
    [SerializeField] private Vector3 gravity = new Vector3(0, -9.81f, 0);

    public Vector3 GetGravity(Vector3 position)
    {
        return gravity;
    }
}
