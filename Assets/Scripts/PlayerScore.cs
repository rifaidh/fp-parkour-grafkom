using System;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class PlayerScore : MonoBehaviour
{
    [SerializeField] private TMP_Text scoreLabel;
    public int Score { get; private set; }
    public int Collected { get; private set; }
    public int TotalCollectibles { get; private set; }
    public bool HasAllCoins => TotalCollectibles > 0 && Collected == TotalCollectibles;
    public event Action<Vector3> CoinCollected;

    private bool initialized;

    public void Initialize(int totalCollectibles)
    {
        TotalCollectibles = totalCollectibles;
        initialized = true;
        UpdateLabel();
    }

    public void BindLabel(TMP_Text label)
    {
        scoreLabel = label;
        UpdateLabel();
    }

    private void Awake()
    {
        if (!initialized)
        {
            foreach (var collectible in FindObjectsByType<ScoreCollectible>())
            {
                if (collectible.gameObject.scene == gameObject.scene)
                    TotalCollectibles++;
            }
        }

        UpdateLabel();
    }

    public void RecordCollection(int points, Vector3 position)
    {
        Score += points;
        Collected++;
        UpdateLabel();
        CoinCollected?.Invoke(position);
    }

    public void RestartLevel()
    {
        SceneManager.LoadScene(gameObject.scene.path);
    }

    private void UpdateLabel()
    {
        if (scoreLabel != null)
            scoreLabel.SetText("SKOR  {0:000}\nKOLEKTIBEL  {1}/{2}", Score, Collected, TotalCollectibles);
    }
}
