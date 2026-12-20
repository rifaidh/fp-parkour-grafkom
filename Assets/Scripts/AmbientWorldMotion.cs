using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Drives subtle, zero-GC ambient motion in the skyline so rooftops feel alive
/// without distracting visual clutter.
/// </summary>
public sealed class AmbientWorldMotion : MonoBehaviour
{
    [System.Serializable]
    public struct FanEntry
    {
        public Transform Transform;
        public float Speed;
    }

    [System.Serializable]
    public struct BeaconEntry
    {
        public Light Light;
        public float BaseIntensity;
        public float Speed;
        public float Phase;
    }

    [System.Serializable]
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

    [System.Serializable]
    public struct BirdEntry
    {
        public Transform Root;
        public Transform LeftWing;
        public Transform RightWing;
        public Vector3 Center;
        public float RadiusX;
        public float RadiusZ;
        public float Speed;
        public float Phase;
        public float FlapSpeed;
        public float BobAmp;
    }

    [System.Serializable]
    public struct PendulumEntry
    {
        public Transform Pivot;
        public float MaxAngle;
        public float Speed;
        public float Phase;
    }

    [System.Serializable]
    public struct SliderEntry
    {
        public Transform Transform;
        public Vector3 BaseLocalPos;
        public Vector3 Axis;
        public float Amplitude;
        public float Speed;
        public float Phase;
    }

    [SerializeField] private List<FanEntry> fans = new();
    [SerializeField] private List<BeaconEntry> beacons = new();
    [SerializeField] private List<DroneEntry> drones = new();
    [SerializeField] private List<BirdEntry> birds = new();
    [SerializeField] private List<PendulumEntry> pendulums = new();
    [SerializeField] private List<SliderEntry> sliders = new();
    private float elapsed;

    public void RegisterSlider(Transform target, Vector3 axis, float amplitude, float speed, float phase)
    {
        if (target != null)
            sliders.Add(new SliderEntry
            {
                Transform = target,
                BaseLocalPos = target.localPosition,
                Axis = axis,
                Amplitude = amplitude,
                Speed = speed,
                Phase = phase
            });
    }

    public void RegisterPendulum(Transform pivot, float maxAngle, float speed, float phase)
    {
        if (pivot != null)
            pendulums.Add(new PendulumEntry { Pivot = pivot, MaxAngle = maxAngle, Speed = speed, Phase = phase });
    }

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

    public void RegisterBird(Transform root, Transform leftWing, Transform rightWing, Vector3 center,
        float radiusX, float radiusZ, float speed, float phase, float flapSpeed = 7.5f, float bobAmp = 0.6f)
    {
        if (root != null)
            birds.Add(new BirdEntry
            {
                Root = root,
                LeftWing = leftWing,
                RightWing = rightWing,
                Center = center,
                RadiusX = radiusX,
                RadiusZ = radiusZ,
                Speed = speed,
                Phase = phase,
                FlapSpeed = flapSpeed,
                BobAmp = bobAmp
            });
    }

    private void Start()
    {
        for (int i = 0; i < sliders.Count; i++)
        {
            var slider = sliders[i];
            if (slider.Transform == null) continue;
            slider.BaseLocalPos = slider.Transform.localPosition;
            sliders[i] = slider;
        }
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

        for (int i = 0; i < birds.Count; i++)
        {
            var b = birds[i];
            if (b.Root == null) continue;
            float angle = elapsed * b.Speed + b.Phase;
            Vector3 next = new Vector3(
                b.Center.x + Mathf.Cos(angle) * b.RadiusX,
                b.Center.y + Mathf.Sin(angle * 1.7f + b.Phase) * b.BobAmp,
                b.Center.z + Mathf.Sin(angle) * b.RadiusZ);
            Vector3 forward = next - b.Root.localPosition;
            if (forward.sqrMagnitude > 0.0001f)
                b.Root.localRotation = Quaternion.LookRotation(forward.normalized, Vector3.up);
            b.Root.localPosition = next;

            float flap = Mathf.Sin(elapsed * b.FlapSpeed + b.Phase * 2f) * 34f;
            if (b.LeftWing != null) b.LeftWing.localRotation = Quaternion.Euler(0f, 0f, flap);
            if (b.RightWing != null) b.RightWing.localRotation = Quaternion.Euler(0f, 0f, -flap);
        }

        for (int i = 0; i < pendulums.Count; i++)
        {
            var p = pendulums[i];
            if (p.Pivot != null)
            {
                float angle = Mathf.Sin(elapsed * p.Speed + p.Phase) * p.MaxAngle;
                p.Pivot.localRotation = Quaternion.Euler(0f, 0f, angle);
            }
        }

        for (int i = 0; i < sliders.Count; i++)
        {
            var s = sliders[i];
            if (s.Transform != null)
            {
                float offset = Mathf.Sin(elapsed * s.Speed + s.Phase) * s.Amplitude;
                s.Transform.localPosition = s.BaseLocalPos + s.Axis * offset;
            }
        }
    }
}
