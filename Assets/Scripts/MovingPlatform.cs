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
    private float waitTimer;

    private void Start()
    {
        if (pointA == null || pointB == null) return;
        transform.position = pointA.position;
        target = pointB;
    }

    private void Update()
    {
        PlatformDelta = Vector3.zero;
        if (target == null || Time.deltaTime <= 0f) return;

        if (waitTimer > 0f)
        {
            waitTimer -= Time.deltaTime;
            return;
        }

        Vector3 previous = transform.position;
        transform.position = Vector3.MoveTowards(previous, target.position, speed * Time.deltaTime);
        PlatformDelta = transform.position - previous;
        if (transform.position == target.position)
        {
            target = target == pointA ? pointB : pointA;
            waitTimer = waitTime;
        }

        // CharacterController.Move runs after this component and uses the updated collider pose.
        if (PlatformDelta != Vector3.zero)
            Physics.SyncTransforms();
    }
}
