using UnityEngine;

[DefaultExecutionOrder(-100)]
public class FloatingEffect : MonoBehaviour
{
    [Header("Cài đặt hiệu ứng trôi nổi")]
    public float floatSpeed = 3.2f;
    public float floatAmplitude = 0.25f;

    private float appliedOffsetY = 0f;
    private float randomPhase;
    private bool hasAppliedOffset = false;

    void Start()
    {
        randomPhase = Random.Range(0f, Mathf.PI * 2f);
    }

    // Chạy TRƯỚC các script di chuyển để giữ nguyên tọa độ gốc của làn
    void Update()
    {
        if (hasAppliedOffset)
        {
            transform.position -= new Vector3(0f, appliedOffsetY, 0f);
            hasAppliedOffset = false;
        }
    }

    // Chạy SAU các script di chuyển để cộng hiệu ứng trôi nổi trước khi vẽ khung hình
    void LateUpdate()
    {
        appliedOffsetY = Mathf.Sin((Time.time * floatSpeed) + randomPhase) * floatAmplitude;
        transform.position += new Vector3(0f, appliedOffsetY, 0f);
        hasAppliedOffset = true;
    }

    void OnDisable()
    {
        if (hasAppliedOffset)
        {
            transform.position -= new Vector3(0f, appliedOffsetY, 0f);
            hasAppliedOffset = false;
            appliedOffsetY = 0f;
        }
    }
}