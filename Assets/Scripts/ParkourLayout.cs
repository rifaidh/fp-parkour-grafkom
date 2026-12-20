using UnityEngine;

public sealed class ParkourLayout : MonoBehaviour
{
    public Transform spawn;
    public Animator gate;
    public Light portalLight;
    public ParticleSystem portalAura;
    public ParticleSystem clouds;
    public GameObject skylinePrefab;
    public ParticleSystem cloudPrefab;
    public Material portalEnergy;
    public GameObject[] coins;
}
