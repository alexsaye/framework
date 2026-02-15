using UnityEngine;

namespace Physics
{
    public interface IGravityProvider
    {
        public Vector3 GetGravity(Vector3 position);
    }
}