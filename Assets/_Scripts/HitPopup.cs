using UnityEngine;
using TMPro;

public class HitPopup : MonoBehaviour
{
    public float moveSpeed = 2.6f; // Tốc độ bay lên
    public float lifetime = 0.55f; // Thời gian hiển thị

    private TextMeshPro textMesh;
    private Color startColor;
    private Vector3 baseScale;
    private float timer = 0f;

    public void Setup(string text, Color color)
    {
        textMesh = GetComponentInChildren<TextMeshPro>();
        if (textMesh == null)
        {
            textMesh = gameObject.AddComponent<TextMeshPro>();
            textMesh.alignment = TextAlignmentOptions.Center;
            textMesh.fontStyle = FontStyles.Bold;
            textMesh.fontSize = 3.2f;
        }

        textMesh.text = text;
        textMesh.color = color;
        textMesh.sortingOrder = 50;
        startColor = color;
        baseScale = transform.localScale;
        timer = 0f;

        // Tự động xóa sau khi hiển thị xong
        Destroy(gameObject, lifetime);
    }

    void Update()
    {
        // Hiệu ứng bay lên
        transform.Translate(Vector3.up * (moveSpeed * Time.deltaTime));

        timer += Time.deltaTime;
        float progress = Mathf.Clamp01(timer / lifetime);

        // Nảy nhẹ lúc mới xuất hiện (1.28x -> 1.0x)
        float popPhase = Mathf.Clamp01(progress / 0.22f);
        float scaleMult = Mathf.Lerp(1.28f, 1.0f, popPhase);
        transform.localScale = baseScale * scaleMult;

        // Hiệu ứng mờ dần ở nửa sau thời gian tồn tại
        if (textMesh != null)
        {
            float fadeProgress = Mathf.InverseLerp(0.35f, 1f, progress);
            float alpha = Mathf.Lerp(1f, 0f, fadeProgress);
            textMesh.color = new Color(startColor.r, startColor.g, startColor.b, alpha);
        }
    }
}
