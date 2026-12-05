using UnityEngine;

[RequireComponent(typeof(LineRenderer))]
public class RoarShockwave : MonoBehaviour
{
    private LineRenderer lineRenderer;
    private float duration;
    private float startRadius;
    private float endRadius;
    private float startWidth;
    private Color baseColor;
    private float elapsed;

    private const int SEGMENTS = 64;

    public static void Spawn(Vector3 worldPos, Color color, float maxRadius = 15f, float expandDuration = 0.7f)
    {
        GameObject ringObj = new GameObject("RoarShockwaveRing");
        ringObj.transform.position = worldPos;

        RoarShockwave wave = ringObj.AddComponent<RoarShockwave>();
        wave.Initialize(color, maxRadius, expandDuration);
    }

    private void Initialize(Color color, float maxRadius, float expandDuration)
    {
        baseColor = color;
        startRadius = 0.25f;
        endRadius = maxRadius;
        duration = expandDuration;
        startWidth = 0.28f;

        lineRenderer = GetComponent<LineRenderer>();
        lineRenderer.useWorldSpace = false;
        lineRenderer.loop = true;
        lineRenderer.positionCount = SEGMENTS;
        lineRenderer.sortingOrder = 25;

        Shader defaultShader = Shader.Find("Sprites/Default");
        if (defaultShader != null)
        {
            lineRenderer.material = new Material(defaultShader);
        }

        UpdateCircle(startRadius, 1f);
    }

    void Update()
    {
        elapsed += Time.deltaTime;
        float progress = Mathf.Clamp01(elapsed / duration);

        float eased = 1f - Mathf.Pow(1f - progress, 2.5f);
        float currentRadius = Mathf.Lerp(startRadius, endRadius, eased);
        float alpha = 1f - progress;

        UpdateCircle(currentRadius, alpha);

        if (progress >= 1f)
        {
            Destroy(gameObject);
        }
    }

    private void UpdateCircle(float radius, float alpha)
    {
        Color currentColor = new Color(baseColor.r, baseColor.g, baseColor.b, baseColor.a * alpha);
        lineRenderer.startColor = currentColor;
        lineRenderer.endColor = currentColor;
        lineRenderer.widthMultiplier = startWidth * Mathf.Lerp(0.25f, 1f, alpha);

        float angleStep = 360f / SEGMENTS;
        for (int i = 0; i < SEGMENTS; i++)
        {
            float rad = Mathf.Deg2Rad * (i * angleStep);
            lineRenderer.SetPosition(i, new Vector3(Mathf.Cos(rad) * radius, Mathf.Sin(rad) * radius, 0f));
        }
    }
}