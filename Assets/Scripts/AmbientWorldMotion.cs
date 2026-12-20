using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Drives subtle, zero-GC ambient motion in the skyline so rooftops feel alive
/// without distracting visual clutter.
/// </summary>
public sealed class AmbientWorldMotion : MonoBehaviour
{
    public struct FanEntry
    {
        public Transform Transform;
        public float Speed;
    }

    public struct BeaconEntry
    {
        public Light Light;
        public float BaseIntensity;
        public float Speed;
        public float Phase;
    }

    public struct DroneEntry
    {
        public Transform Transform;
        public Vector3 Center;
        public float RadiusX;
        public float RadiusZ;
        public float Speed;
        public float Phase;
        public float BobAmp;
    }

    private readonly List<FanEntry> fans = new();
    private readonly List<BeaconEntry> beacons = new();
    private readonly List<DroneEntry> drones = new();
    private float elapsed;

    public void RegisterFan(Transform fan, float degreesPerSecond)
    {
        if (fan != null)
            fans.Add(new FanEntry { Transform = fan, Speed = degreesPerSecond });
    }

    public void RegisterBeacon(Light light, float baseIntensity, float speed, float phase)
    {
        if (light != null)
            beacons.Add(new BeaconEntry { Light = light, BaseIntensity = baseIntensity, Speed = speed, Phase = phase });
    }

    public void RegisterDrone(Transform drone, Vector3 center, float radiusX, float radiusZ, float speed, float phase, float bobAmp = 0.8f)
    {
        if (drone != null)
            drones.Add(new DroneEntry
            {
                Transform = drone,
                Center = center,
                RadiusX = radiusX,
                RadiusZ = radiusZ,
                Speed = speed,
                Phase = phase,
                BobAmp = bobAmp
            });
    }

    private void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        elapsed += dt;

        for (int i = 0; i < fans.Count; i++)
        {
            var f = fans[i];
            if (f.Transform != null)
                f.Transform.Rotate(0f, f.Speed * dt, 0f, Space.Self);
        }

        for (int i = 0; i < beacons.Count; i++)
        {
            var b = beacons[i];
            if (b.Light != null)
                b.Light.intensity = b.BaseIntensity * (0.55f + 0.45f * Mathf.Sin(elapsed * b.Speed + b.Phase));
        }

        for (int i = 0; i < drones.Count; i++)
        {
            var d = drones[i];
            if (d.Transform == null) continue;
            float angle = elapsed * d.Speed + d.Phase;
            Vector3 next = new Vector3(
                d.Center.x + Mathf.Cos(angle) * d.RadiusX,
                d.Center.y + Mathf.Sin(angle * 2.1f) * d.BobAmp,
                d.Center.z + Mathf.Sin(angle) * d.RadiusZ);
            Vector3 forward = next - d.Transform.localPosition;
            if (forward.sqrMagnitude > 0.0001f)
                d.Transform.localRotation = Quaternion.LookRotation(forward.normalized, Vector3.up);
            d.Transform.localPosition = next;
        }
    }
}
