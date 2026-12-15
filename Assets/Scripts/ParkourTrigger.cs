using UnityEngine;

public sealed class ParkourTrigger : MonoBehaviour
{
    public enum Action { Checkpoint, Bounce, Hazard, Fall, PortalApproach, Portal }

    public Action Effect { private get; set; }
    public Transform Spawn { private get; set; }
    public int CheckpointNumber { private get; set; }
    public Transform PadTop { private get; set; }
    public float BounceSpeed { private get; set; } = 17.6f;

    private Vector3 padScale;
    private float pulse;

    private void OnTriggerEnter(Collider other)
    {
        if (!other.TryGetComponent(out ParkourRun run) ||
            !other.TryGetComponent(out PlayerController player) || !player.AcceptsInput)
            return;

        switch (Effect)
        {
            case Action.Checkpoint:
                run.SetCheckpoint(CheckpointNumber, Spawn);
                break;
            case Action.Bounce:
                player.Bounce(BounceSpeed);
                if (pulse <= 0f) padScale = PadTop.localScale;
                pulse = 0.38f;
                break;
            case Action.Hazard:
                run.RequestRespawn("Kamu terkena palang.");
                break;
            case Action.Fall:
                run.RequestRespawn("Kamu jatuh ke awan.");
                break;
            case Action.PortalApproach:
                run.ApproachFinish();
                break;
            case Action.Portal:
                run.EnterFinish();
                break;
        }
    }

    private void Update()
    {
        if (pulse <= 0f) return;
        pulse = Mathf.Max(0, pulse - Time.deltaTime);
        float impact = Mathf.Sin(pulse / 0.38f * Mathf.PI);
        PadTop.localScale = Vector3.Scale(padScale, new Vector3(1f + 0.20f * impact, 1f - 0.52f * impact, 1f + 0.20f * impact));
    }
}
