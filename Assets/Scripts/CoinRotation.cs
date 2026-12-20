using UnityEngine;

public class CoinRotation : MonoBehaviour
{
    [Header("Pengaturan Rotasi")]
    public float rotationSpeed = 120f; // Kecepatan putar (derajat per detik)

    [Header("Efek Melayang (Opsional)")]
    public bool enableFloat = true;
    public float floatAmplitude = 0.15f; // Tinggi naik-turun
    public float floatFrequency = 2f;    // Kecepatan naik-turun

    private Vector3 startPos;
    private float phase;
    private float elapsed;

    void Start()
    {
        startPos = transform.position;
        phase = startPos.x * 0.43f + startPos.z * 0.31f;
    }

    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        elapsed += dt;

        // Memutar koin secara horizontal (menggunakan Space.World agar tidak miring karena Rotation X = 90)
        transform.Rotate(Vector3.up * rotationSpeed * dt, Space.World);

        // Animasi melayang naik-turun halus dengan phase offset agar membentuk gelombang natural
        if (enableFloat)
        {
            float newY = startPos.y + Mathf.Sin(elapsed * floatFrequency + phase) * floatAmplitude;
            transform.position = new Vector3(transform.position.x, newY, transform.position.z);
        }
    }
}
