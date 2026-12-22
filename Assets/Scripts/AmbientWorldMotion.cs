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
