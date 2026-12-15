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

    void Start()
    {
        startPos = transform.position;
    }

    void Update()
    {
        // Memutar koin secara horizontal (menggunakan Space.World agar tidak miring karena Rotation X = 90)
        transform.Rotate(Vector3.up * rotationSpeed * Time.deltaTime, Space.World);

        // Animasi melayang naik-turun halus
        if (enableFloat)
        {
            float newY = startPos.y + Mathf.Sin(Time.time * floatFrequency) * floatAmplitude;
            transform.position = new Vector3(transform.position.x, newY, transform.position.z);
        }
    }
}
