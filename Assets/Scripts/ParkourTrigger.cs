using UnityEngine;

public sealed class ParkourTrigger : MonoBehaviour
{
    public enum Action { Checkpoint, Bounce, Hazard, Fall, PortalApproach, Portal, Vault, HangBar }

    [field: SerializeField] public Action Effect { private get; set; }
    [field: SerializeField] public Transform Spawn { private get; set; }
    [field: SerializeField] public int CheckpointNumber { private get; set; }
    [field: SerializeField] public Transform PadTop { private get; set; }
    [field: SerializeField] public float BounceSpeed { private get; set; } = 19.6f;
    [field: SerializeField] public float KnockbackForce { private get; set; } = 9.8f;
    [field: SerializeField] public Vector3 HangStart { private get; set; }
    [field: SerializeField] public Vector3 HangEnd { private get; set; }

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
                // Ninja Warrior rule: obstacles stagger & knock you back instead of resetting the run!
                // You only respawn if you actually fall off the building.
                Vector3 pushDir = other.transform.position - transform.position;
                pushDir.y = 0f;
                if (pushDir.sqrMagnitude < 0.001f) pushDir = -other.transform.forward;
                player.ApplyKnockback(pushDir.normalized * KnockbackForce, 4.4f);
                run.NotifyBump("Terkena rintangan! Tetap seimbang!");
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
            case Action.Vault:
                player.TriggerVault();
                break;
            case Action.HangBar:
                player.StartHang(transform.TransformPoint(HangStart), transform.TransformPoint(HangEnd));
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
