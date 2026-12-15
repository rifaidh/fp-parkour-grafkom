using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public sealed class ParkourSweeper : MonoBehaviour
{
    [SerializeField] private float degreesPerSecond = 72f;
    private Rigidbody body;

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
    }

    private void FixedUpdate()
    {
        body.MoveRotation(body.rotation * Quaternion.Euler(0f, degreesPerSecond * Time.fixedDeltaTime, 0f));
    }
}
