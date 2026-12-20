using UnityEngine;

[DefaultExecutionOrder(-100)]
public class MovingPlatform : MonoBehaviour
{
    public Transform pointA;
    public Transform pointB;
    [Min(0.01f)] public float speed = 3f;
    [Min(0f)] public float waitTime = 0.5f;
    public Vector3 PlatformDelta { get; private set; }

    private Transform target;
    private Transform origin;
    private float waitTimer;
    private float segmentProgress;
    private float segmentLength;

    private void Start()
    {
        if (pointA == null || pointB == null) return;
        transform.position = pointA.position;
        origin = pointA;
        target = pointB;
        segmentLength = Mathf.Max(0.01f, Vector3.Distance(origin.position, target.position));
        segmentProgress = 0f;
    }

    private void Update()
    {
        PlatformDelta = Vector3.zero;
        if (target == null || origin == null) return;
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (dt <= 0f) return;

        if (waitTimer > 0f)
        {
            waitTimer -= dt;
            return;
        }

        Vector3 previous = transform.position;
        float duration = segmentLength / Mathf.Max(0.01f, speed);
        segmentProgress = Mathf.Clamp01(segmentProgress + dt / duration);
        // Smooth ease-in / ease-out for natural docking without abrupt snaps
        float eased = segmentProgress * segmentProgress * (3f - 2f * segmentProgress);
        transform.position = Vector3.LerpUnclamped(origin.position, target.position, eased);
        PlatformDelta = transform.position - previous;

        if (segmentProgress >= 1f)
        {
            var prevOrigin = origin;
            origin = target;
            target = prevOrigin;
            segmentProgress = 0f;
            segmentLength = Mathf.Max(0.01f, Vector3.Distance(origin.position, target.position));
            waitTimer = waitTime;
        }

        // CharacterController.Move runs after this component and uses the updated collider pose.
        if (PlatformDelta != Vector3.zero)
            Physics.SyncTransforms();
    }
}
