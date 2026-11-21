using System.Collections.Generic;
using UnityEngine;

namespace AuraCity.Gameplay
{
    /// <summary>
    /// Tracks the nearest safe road checkpoint around the mohalla loop so
    /// a stuck or flipped scooty recovers cleanly onto the road facing forward.
    /// </summary>
    public class CheckpointTracker : MonoBehaviour
    {
        public List<Transform> checkpoints = new List<Transform>();
        private int _lastCheckpointIndex;

        public void ResetTracker()
        {
            _lastCheckpointIndex = 0;
        }

        private void Update()
        {
            if (checkpoints == null || checkpoints.Count == 0) return;

            float bestDistSq = float.MaxValue;
            int bestIndex = _lastCheckpointIndex;
            Vector3 pos = transform.position;

            for (int i = 0; i < checkpoints.Count; i++)
            {
                if (checkpoints[i] == null) continue;
                float dSq = (checkpoints[i].position - pos).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    bestIndex = i;
                }
            }

            if (bestDistSq < 18f * 18f)
            {
                _lastCheckpointIndex = bestIndex;
            }
        }

        public bool TryGetLastSafeTransform(out Vector3 position, out Quaternion rotation)
        {
            if (checkpoints != null && checkpoints.Count > 0 && _lastCheckpointIndex < checkpoints.Count && checkpoints[_lastCheckpointIndex] != null)
            {
                position = checkpoints[_lastCheckpointIndex].position;
                rotation = checkpoints[_lastCheckpointIndex].rotation;
                return true;
            }

            position = transform.position;
            rotation = Quaternion.identity;
            return false;
        }
    }
}
