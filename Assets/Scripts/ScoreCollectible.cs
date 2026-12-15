using UnityEngine;

public sealed class ScoreCollectible : MonoBehaviour
{
    [SerializeField, Min(1)] private int points = 100;
    [SerializeField] private GameObject collectibleRoot;

    public void BindRoot(GameObject root) => collectibleRoot = root;

    private void OnTriggerEnter(Collider other)
    {
        var root = collectibleRoot != null ? collectibleRoot : gameObject;
        if (!root.activeInHierarchy) return;

        var playerScore = other.GetComponentInParent<PlayerScore>();
        if (playerScore == null) return;

        root.SetActive(false);
        playerScore.RecordCollection(points, transform.position);
    }
}
