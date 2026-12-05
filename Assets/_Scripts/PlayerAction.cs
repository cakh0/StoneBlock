using System.Collections;
using UnityEngine;

public class PlayerAction : MonoBehaviour
{
    private enum PlayerMoveState
    {
        Idle,
        GroundAttack,
        AirHang,
        AirFall,
        ReturningToRest,
        Roar
    }

    [Header("4 Sprite trạng thái của Player")]
    public Sprite normalSprite;
    public Sprite groundAttackSprite;
    public Sprite airAttackSprite;
    public Sprite roarSprite;

    [Header("Cài đặt hiển thị Sprite")]
    public SpriteRenderer targetSpriteRenderer;
    [Tooltip("Thời gian nhân vật ở trong ô HitZone_Ground khi bấm J")]
    public float attackSpriteDuration = 0.22f;

    [Header("Vị trí 2 ô tròn HitZone")]
    public Transform airHitZone;
    public Transform groundHitZone;
    [Tooltip("Tinh chỉnh lệch X, Y nếu muốn dịch nhẹ vị trí nhân vật trong vòng tròn")]
    public Vector2 centerOffset = Vector2.zero;

    [Header("Cài đặt Trọng lực & Quay về vị trí gốc")]
    [Tooltip("Thời gian lơ lửng tại HitZone_Air lúc tung đòn trước khi rơi")]
    public float airHangTime = 0.14f;
    [Tooltip("Gia tốc trọng lực kéo nhân vật rơi từ HitZone_Air về vị trí gốc")]
    public float gravity = 42f;
    [Tooltip("Tốc độ rơi tối đa")]
    public float maxFallSpeed = 22f;
    [Tooltip("Tốc độ lùi từ HitZone_Ground về vị trí gốc sau khi đánh xong")]
    public float returnSpeed = 28f;

    [Header("Phím tắt dự phòng (Tự đồng bộ từ HitZone)")]
    public KeyCode airKey = KeyCode.F;
    public KeyCode groundKey = KeyCode.J;

    private Transform rootPlayerTransform;
    private Vector3 restingPosition;
    private Vector3 baseVisualScale;
    private Vector2 cachedVisualDelta;

    private PlayerMoveState currentState = PlayerMoveState.Idle;
    private Sprite currentDisplaySprite;

    private float currentX;
    private float currentY;
    private float stateTimer = 0f;
    private float verticalVelocity = 0f;
    private Vector2 airStartPos;
    private int lastActionFrame = -1;
    private float punchScaleTimer = 0f;

    void Awake()
    {
        rootPlayerTransform = transform.parent != null ? transform.parent : transform;
        restingPosition = rootPlayerTransform.position;

        ResolveSpriteRenderer();
        ResolveHitZones();

        if (targetSpriteRenderer != null)
        {
            baseVisualScale = targetSpriteRenderer.transform.localScale;
            if (normalSprite == null)
            {
                normalSprite = targetSpriteRenderer.sprite;
            }
        }
        else
        {
            baseVisualScale = transform.localScale;
        }

        currentDisplaySprite = normalSprite;
    }

    void Start()
    {
        restingPosition = rootPlayerTransform.position;
        currentX = restingPosition.x;
        currentY = restingPosition.y;

        if (targetSpriteRenderer != null && targetSpriteRenderer.sprite != null)
        {
            cachedVisualDelta = (Vector2)(targetSpriteRenderer.bounds.center - rootPlayerTransform.position);
        }

        SyncKeysFromHitZones();
    }

    private void SyncKeysFromHitZones()
    {
        if (airHitZone != null)
        {
            HitZone hzAir = airHitZone.GetComponent<HitZone>();
            if (hzAir != null && hzAir.hitKey != KeyCode.None) airKey = hzAir.hitKey;
        }

        if (groundHitZone != null)
        {
            HitZone hzGround = groundHitZone.GetComponent<HitZone>();
            if (hzGround != null && hzGround.hitKey != KeyCode.None) groundKey = hzGround.hitKey;
        }
    }

    private void ResolveSpriteRenderer()
    {
        if (targetSpriteRenderer != null) return;

        targetSpriteRenderer = GetComponent<SpriteRenderer>();
        if (targetSpriteRenderer != null) return;

        foreach (SpriteRenderer sr in rootPlayerTransform.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (sr != null)
            {
                targetSpriteRenderer = sr;
                break;
            }
        }
    }

    private void ResolveHitZones()
    {
        if (airHitZone == null || airHitZone.name.ToLower().Contains("spawn"))
        {
            GameObject airObj = GameObject.Find("HitZone_Air");
            if (airObj != null) airHitZone = airObj.transform;
        }

        if (groundHitZone == null || groundHitZone.name.ToLower().Contains("spawn"))
        {
            GameObject groundObj = GameObject.Find("HitZone_Ground");
            if (groundObj != null) groundHitZone = groundObj.transform;
        }
    }

    private Vector2 GetAlignedZonePosition(Transform zoneTransform)
    {
        if (zoneTransform == null) return restingPosition;

        SpriteRenderer zoneSr = zoneTransform.GetComponentInChildren<SpriteRenderer>();
        Collider2D zoneCol = zoneTransform.GetComponentInChildren<Collider2D>();

        Vector3 zoneCenter = zoneTransform.position;
        if (zoneSr != null && zoneSr.sprite != null)
            zoneCenter = zoneSr.bounds.center;
        else if (zoneCol != null)
            zoneCenter = zoneCol.bounds.center;

        return new Vector2(
            zoneCenter.x - cachedVisualDelta.x + centerOffset.x,
            zoneCenter.y - cachedVisualDelta.y + centerOffset.y
        );
    }

    void Update()
    {
        // Bắt phím trực tiếp làm lớp dự phòng nếu HitZone chưa nối kịp
        if (GameFlowManager.Instance == null || GameFlowManager.Instance.isPlaying)
        {
            if (Input.GetKeyDown(airKey))
            {
                AttackAir();
            }
            else if (Input.GetKeyDown(groundKey))
            {
                AttackGround();
            }
        }

        if (punchScaleTimer > 0f)
        {
            punchScaleTimer = Mathf.Max(0f, punchScaleTimer - Time.deltaTime);
        }

        switch (currentState)
        {
            case PlayerMoveState.Idle:
            case PlayerMoveState.Roar:
                currentX = restingPosition.x;
                currentY = restingPosition.y;
                break;

            case PlayerMoveState.GroundAttack:
                stateTimer -= Time.deltaTime;
                if (stateTimer <= 0f)
                {
                    currentDisplaySprite = normalSprite;
                    currentState = PlayerMoveState.ReturningToRest;
                }
                break;

            case PlayerMoveState.AirHang:
                stateTimer -= Time.deltaTime;
                if (stateTimer <= 0f)
                {
                    verticalVelocity = 0f;
                    currentState = PlayerMoveState.AirFall;
                }
                break;

            case PlayerMoveState.AirFall:
                if (airStartPos.y > restingPosition.y + 0.05f)
                {
                    verticalVelocity -= gravity * Time.deltaTime;
                    verticalVelocity = Mathf.Max(verticalVelocity, -maxFallSpeed);
                    currentY += verticalVelocity * Time.deltaTime;

                    float fallProgress = Mathf.InverseLerp(airStartPos.y, restingPosition.y, currentY);
                    currentX = Mathf.Lerp(airStartPos.x, restingPosition.x, fallProgress);

                    if (currentY <= restingPosition.y)
                    {
                        ReturnToIdleImmediate();
                    }
                }
                else
                {
                    currentState = PlayerMoveState.ReturningToRest;
                }
                break;

            case PlayerMoveState.ReturningToRest:
                Vector2 nextPos = Vector2.MoveTowards(
                    new Vector2(currentX, currentY),
                    new Vector2(restingPosition.x, restingPosition.y),
                    returnSpeed * Time.deltaTime
                );
                currentX = nextPos.x;
                currentY = nextPos.y;

                if (Vector2.Distance(nextPos, restingPosition) <= 0.02f)
                {
                    ReturnToIdleImmediate();
                }
                break;
        }
    }

    void LateUpdate()
    {
        if (targetSpriteRenderer != null)
        {
            if (currentDisplaySprite != null)
            {
                targetSpriteRenderer.sprite = currentDisplaySprite;
            }

            float punchFactor = punchScaleTimer > 0f ? (1f + 0.16f * (punchScaleTimer / 0.14f)) : 1f;
            targetSpriteRenderer.transform.localScale = baseVisualScale * punchFactor;
        }

        if (rootPlayerTransform != null)
        {
            rootPlayerTransform.position = new Vector3(currentX, currentY, restingPosition.z);
        }
    }

    private void ReturnToIdleImmediate()
    {
        currentX = restingPosition.x;
        currentY = restingPosition.y;
        verticalVelocity = 0f;
        currentDisplaySprite = normalSprite;
        currentState = PlayerMoveState.Idle;
    }

    // Khi ấn HitZone_Air (F): lao vào giữa ô tròn HitZone_Air, đổi Sprite Air, lóe hiệu ứng rồi rơi về vị trí gốc
    public void AttackAir()
    {
        if (currentState == PlayerMoveState.Roar) return;
        if (lastActionFrame == Time.frameCount) return;
        lastActionFrame = Time.frameCount;

        ResolveHitZones();
        airStartPos = GetAlignedZonePosition(airHitZone);

        currentX = airStartPos.x;
        currentY = airStartPos.y;
        verticalVelocity = 0f;
        stateTimer = airHangTime;
        punchScaleTimer = 0.14f;
        currentDisplaySprite = airAttackSprite != null ? airAttackSprite : normalSprite;
        currentState = PlayerMoveState.AirHang;

        SpawnAttackBurst(airStartPos + cachedVisualDelta, new Color(0.35f, 0.9f, 1f, 0.9f));
    }

    // Khi ấn HitZone_Ground (J): lao vào giữa ô tròn HitZone_Ground, đổi Sprite Ground, lóe hiệu ứng rồi lùi về vị trí gốc
    public void AttackGround()
    {
        if (currentState == PlayerMoveState.Roar) return;
        if (lastActionFrame == Time.frameCount) return;
        lastActionFrame = Time.frameCount;

        ResolveHitZones();
        Vector2 groundPos = GetAlignedZonePosition(groundHitZone);

        currentX = groundPos.x;
        currentY = groundPos.y;
        verticalVelocity = 0f;
        stateTimer = attackSpriteDuration;
        punchScaleTimer = 0.14f;
        currentDisplaySprite = groundAttackSprite != null ? groundAttackSprite : normalSprite;
        currentState = PlayerMoveState.GroundAttack;

        SpawnAttackBurst(groundPos + cachedVisualDelta, new Color(1f, 0.8f, 0.25f, 0.9f));
    }

    // Khi Player Roar đáp trả Boss
    public void StartRoar()
    {
        currentX = restingPosition.x;
        currentY = restingPosition.y;
        verticalVelocity = 0f;
        punchScaleTimer = 0.2f;
        currentDisplaySprite = roarSprite != null ? roarSprite : normalSprite;
        currentState = PlayerMoveState.Roar;
    }

    // Khi kết thúc Roar
    public void StopRoar()
    {
        ReturnToIdleImmediate();
    }

    private void SpawnAttackBurst(Vector2 worldPos, Color burstColor)
    {
        GameObject fxObj = new GameObject("PlayerHitVFX");
        fxObj.transform.position = new Vector3(worldPos.x, worldPos.y, 0f);
        PlayerAttackSlashVFX vfx = fxObj.AddComponent<PlayerAttackSlashVFX>();
        vfx.Play(burstColor);
    }
}

public class PlayerAttackSlashVFX : MonoBehaviour
{
    private static Sprite cachedRingSprite;

    private static Sprite GetRingSprite()
    {
        if (cachedRingSprite != null) return cachedRingSprite;

        int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float center = size * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dist = Vector2.Distance(new Vector2(x, y), new Vector2(center, center)) / center;
                float ringAlpha = Mathf.Clamp01(1f - Mathf.Abs(dist - 0.72f) / 0.22f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, ringAlpha));
            }
        }
        tex.Apply();
        cachedRingSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 32f);
        return cachedRingSprite;
    }

    public void Play(Color color)
    {
        StartCoroutine(AnimateRoutine(color));
    }

    private IEnumerator AnimateRoutine(Color color)
    {
        SpriteRenderer sr = gameObject.AddComponent<SpriteRenderer>();
        sr.sprite = GetRingSprite();
        sr.color = color;
        sr.sortingOrder = 22;

        float duration = 0.18f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;
            transform.localScale = Vector3.one * Mathf.Lerp(0.4f, 1.9f, t);
            sr.color = new Color(color.r, color.g, color.b, (1f - t) * color.a);
            yield return null;
        }

        Destroy(gameObject);
    }
}