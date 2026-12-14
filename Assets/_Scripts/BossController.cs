using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using FMODUnity;
using FMOD.Studio;

public class BossController : MonoBehaviour
{
    public static BossController ActiveMeleeBoss { get; private set; }
    public static bool IsAnyBossInMeleeRush => ActiveMeleeBoss != null && ActiveMeleeBoss.isInMeleeRush;

    [Header("Thông tin hiển thị Boss")]
    public string bossDisplayName = "KING PIGZILLA";
    public string bossThreatTitle = "THREAT LEVEL: KAIJU";
    [Tooltip("Tự động lật ngang Sprite để Boss quay mặt sang trái đối diện với Player")]
    public bool faceLeftTowardsPlayer = true;
    public Vector2 mouthOffset = new Vector2(-0.85f, 0.05f);
    public int shockwaveCount = 3;
    public Color shockwaveColor = new Color(1f, 0.88f, 0.35f, 0.95f);

    [Header("Bảng Result khi thắng Boss (Giống bảng Lost)")]
    [Tooltip("Thời gian chờ (giây) sau khi Boss nổ xong trước khi hiện bảng Result")]
    public float resultPanelDelay = 0.6f;
    public string stageClearTitle = "KNOCKOUT! STAGE CLEAR";

    [Header("Giao diện Warning & Tên Boss (Cuphead 1930s Style)")]
    [Tooltip("Tự động dựng giao diện Warning & Title Card phong cách Cuphead lên HUD Canvas")]
    public bool useCupheadStyleIntroUI = true;
    public string warningMainText = "WARNING!";
    public string warningSubText = "A KAIJU BRAWL IS BREWING!";
    [Tooltip("Font chữ cổ điển (tự lấy font trên HUD Canvas nếu để trống)")]
    public TMP_FontAsset customVintageFont;

    [Header("Di chuyển & Phase kiểu Cuphead")]
    [Tooltip("Tick chọn nếu Boss bay lơ lửng được ở Air Zone. Bỏ tick nếu Boss nhảy lên rồi rơi xuống.")]
    public bool flyable = false;
    public BossMoveStyle moveStyle = BossMoveStyle.CupheadDynamic;
    [Range(0.5f, 2.5f)] public float moveSpeedMultiplier = 1.0f;
    [Tooltip("Biên độ lượn ngang X kiểu Cuphead")]
    public float horizontalSwayRange = 1.15f;
    [Tooltip("Tốc độ lượn ngang X")]
    public float horizontalSwaySpeed = 2.1f;
    [Tooltip("Khoảng lùi lấy đà (Telegraph) trước khi tung đòn")]
    public float telegraphPullbackDistance = 0.85f;
    [Tooltip("Khoảng lao tới khi nhả đòn")]
    public float lungeForwardDistance = 1.1f;
    [Tooltip("Biên độ nhấp nhô khi Boss Flyable lơ lửng trên Air Zone")]
    public float airHoverAmplitude = 0.22f;
    [Tooltip("Tốc độ nhấp nhô khi Boss Flyable lơ lửng trên Air Zone")]
    public float airHoverFrequency = 3.2f;
    [Tooltip("Bật hiệu ứng Co giãn Rubber-hose 1930s")]
    public bool enableRubberHoseSquash = true;

    [Header("Cơ chế Boss lao lên đánh cận chiến (Muse Dash Rush)")]
    [Tooltip("Bật cơ chế Boss lao vút từ phải vào sát HitZone và tung chuỗi đòn liên hoàn theo nhịp")]
    public bool enableMeleeRush = true;
    [Tooltip("Số lượt bắn từ xa tối thiểu trước khi Boss lao lên áp sát")]
    [Range(1, 10)] public int minRangedShotsBeforeRush = 3;
    [Tooltip("Tỉ lệ Boss kích hoạt pha lao lên cận chiến sau khi đủ lượt bắn")]
    [Range(0f, 1f)] public float meleeRushChance = 0.55f;
    [Tooltip("Khoảng cách Boss đứng bên phải tâm HitZone khi áp sát cận chiến")]
    public float meleeEngageOffsetFromHitZone = 1.95f;
    [Tooltip("Thời gian Boss lao từ bên phải vào sát HitZone (giây)")]
    public float meleeDashInDuration = 0.28f;
    [Tooltip("Thời gian Boss bị đánh văng ngược về bên phải sau chuỗi đòn (giây)")]
    public float meleeKnockbackDuration = 0.36f;
    [Tooltip("Số nhát đánh tối thiểu trong 1 chuỗi cận chiến")]
    [Range(2, 10)] public int meleeStrikesMin = 3;
    [Tooltip("Số nhát đánh tối đa trong 1 chuỗi cận chiến")]
    [Range(2, 12)] public int meleeStrikesMax = 5;
    [Tooltip("Cửa sổ thời gian PERFECT khi đỡ đòn cận chiến (giây)")]
    public float meleePerfectWindow = 0.11f;
    [Tooltip("Cửa sổ thời gian GOOD khi đỡ đòn cận chiến (giây)")]
    public float meleeGoodWindow = 0.22f;
    [Tooltip("Cửa sổ thời gian MISS nếu bấm quá sớm trước nhát đánh (giây)")]
    public float meleeEarlyMissWindow = 0.34f;
    [Tooltip("Hiển thị vòng tròn thu nhỏ báo nhịp tại HitZone khi Boss lao lên đánh")]
    public bool showMeleeTimingRing = true;

    [Header("Chuyển Phase 2 khi còn <= 50% máu")]
    public bool enablePhase2Enrage = true;
    public Color phase2EnrageTint = new Color(1f, 0.45f, 0.35f, 1f);

    [Header("Căn chỉnh trục Y thẳng hàng với Player & HitZone")]
    public bool alignWithHitZoneLanes = true;
    public float bossGroundYOffset = 0f;

    [Header("Hàm phát triển chỉ số Boss (Số lần Parry để diệt)")]
    public bool useParryKillCount = true;
    public bool scaleParriesByWave = true;
    [Tooltip("Số lần Parry cần thiết để diệt Boss đầu tiên (Wave 1)")]
    public int parriesToKillBoss = 3;
    [Tooltip("Số lần Parry tăng thêm cho mỗi Wave Boss tiếp theo")]
    public int extraParriesPerWave = 2;
    [Tooltip("Trần số lần Parry tối đa cần để diệt Boss")]
    public int maxParriesToKillBoss = 12;
    public int maxBossHP = 3;
    public float bossRestX = 6.2f;

    [Header("Tốc độ bắn & Tốc độ đạn tăng dần (Endless Scaling)")]
    public bool enableEndlessBossScaling = true;
    [Tooltip("Đồng bộ thêm hệ số tốc độ Endless từ Spawner")]
    public bool syncWithSpawnerSpeed = true;
    [Tooltip("Giãn cách bắn khởi điểm của Boss (giây)")]
    public float fireInterval = 0.9f;
    [Tooltip("Giới hạn giãn cách bắn nhanh nhất (giây)")]
    public float minFireInterval = 0.38f;
    [Tooltip("Mức giảm thời gian giãn cách bắn mỗi giây giao chiến")]
    public float fireIntervalDropPerSecond = 0.015f;
    [Tooltip("Mức giảm thời gian giãn cách bắn qua mỗi Wave")]
    public float fireAccelerationPerWave = 0.06f;

    [Tooltip("Tốc độ bay khởi điểm của đạn Boss")]
    public float bulletSpeed = 8.0f;
    [Tooltip("Giới hạn tốc độ bay tối đa của đạn Boss")]
    public float maxBulletSpeed = 16.5f;
    [Tooltip("Mức tăng tốc độ đạn mỗi giây giao chiến")]
    public float bulletSpeedGainPerSecond = 0.14f;
    [Tooltip("Mức tăng tốc độ đạn qua mỗi Wave")]
    public float bulletSpeedBonusPerWave = 0.45f;

    [Header("Tỉ lệ đạn Parry & Bắn đồng thời cả 2 hàng")]
    [Tooltip("Tỉ lệ tạo đạn Parry khi bắn đơn từng hàng")]
    [Range(0f, 0.95f)] public float parryChance = 0.55f;
    [Tooltip("Tỉ lệ Boss bắn đạn ra cả 2 hàng Air và Ground cùng lúc")]
    [Range(0f, 1f)] public float doubleLaneAttackChance = 0.35f;
    [Tooltip("Khi bắn cả 2 hàng, tỉ lệ CẢ 2 VIÊN ĐẠN đều là đạn Parry")]
    [Range(0f, 1f)] public float dualParryChance = 0.5f;
    [Tooltip("Tích chọn để đòn bắn 2 lane luôn là 2 đạn Parry")]
    public bool doubleLaneAlwaysDualParry = false;

    [Header("Đạn riêng của Boss này")]
    public GameObject bossBulletPrefab;
    public Sprite normalBulletSprite;
    public Sprite parryBulletSprite;
    [Tooltip("Hệ số nhân kích thước đạn (1 = giữ nguyên, 0.5 = thu nhỏ còn 50%)")]
    [Range(0.05f, 4f)] public float bulletScaleMultiplier = 1.0f;
    [Tooltip("Tự động ép mọi Sprite đạn về đúng kích thước chuẩn bên dưới (tránh đạn to quá cỡ)")]
    public bool normalizeBulletWorldSize = true;
    [Tooltip("Đường kính chuẩn của viên đạn tính theo đơn vị Unity (World Units)")]
    public float targetBulletWorldSize = 1.15f;

    [Header("Nhạc nền (BGM) & SFX FMOD riêng của Boss này")]
    public EventReference bossBgmEvent;
    public EventReference warningSirenEvent;
    public EventReference roarEvent;
    public EventReference shootEvent;
    public EventReference parryEvent;
    public EventReference bossHitEvent;
    public EventReference bossDefeatEvent;

    [Header("Hiệu ứng Roar của Boss")]
    public float warningDuration = 2.0f;
    public float roarDuration = 1.35f;
    public float roarShakeMagnitude = 0.28f;

    [Header("Hiệu ứng nổ khi Boss chết")]
    public GameObject deathExplosionPrefab;
    public int deathExplosionBursts = 7;
    public float deathShakeMagnitude = 0.35f;

    [Header("Phím bấm Parry từng làn")]
    public KeyCode airParryKey = KeyCode.F;
    public KeyCode groundParryKey = KeyCode.J;

    [Header("Tham chiếu Scene (Tự tìm khi Prefab Spawn)")]
    public Spawner spawner;
    public Transform groundSpawnPoint;
    public Transform airSpawnPoint;
    public Transform playerTransform;
    public GameObject warningPanel;
    public CanvasGroup warningCanvasGroup;
    public GameObject bossIntroBanner;
    public CanvasGroup bossBannerCanvasGroup;
    public TextMeshProUGUI bossNameText;
    public TextMeshProUGUI bossSubtitleText;
    public GameObject bossHpContainer;
    public Slider bossHpSlider;
    public TextMeshProUGUI bossHpText;

    private int currentBossHP;
    private int currentWaveStep = 0;
    private int consecutiveNonParry = 0;
    private int lastSingleLane = -1;
    private int sameSingleLaneStreak = 0;
    private float fightElapsedTime = 0f;
    private bool isFighting = false;
    private bool isHitstopActive = false;
    private bool isPhase2Active = false;

    // Trạng thái Muse Dash Melee Rush
    private bool isInMeleeRush = false;
    private int rangedShotsSinceLastRush = 0;
    private BossMeleeTelegraphIndicator activeMeleeIndicator;

    private float dynamicActionOffsetX = 0f;
    private float squashImpulse = 0f;
    private Vector3 previousFramePos;
    private bool isStageBossEncounter = false;
    private BossData activeStageBossData;

    private SpriteRenderer bossSprite;
    private Animator bossAnimator;
    private Color originalColor = Color.white;
    private Vector3 prefabBaseScale;
    private bool initialFlipX = false;
    private EventInstance sirenInstance;
    private bool isInitialized = false;

    private Canvas mainHudCanvas;
    private GameObject runtimeWarningRoot;
    private CanvasGroup runtimeWarningGroup;
    private RectTransform runtimeWarningBadgeRect;
    private Image runtimeWarningBorderFlash;
    private TextMeshProUGUI runtimeWarningMainTmp;
    private TextMeshProUGUI runtimeWarningSubTmp;

    private GameObject runtimeBossBannerRoot;
    private CanvasGroup runtimeBossBannerGroup;
    private RectTransform runtimeBossCardRect;
    private Image runtimeBossBorderFlash;
    private TextMeshProUGUI runtimeBossNameTmp;
    private TextMeshProUGUI runtimeBossSubTmp;

    private static readonly Color InkSepia = new Color(0.11f, 0.06f, 0.04f, 1f);
    private static readonly Color VintageCream = new Color(0.96f, 0.91f, 0.78f, 1f);
    private static readonly Color VintageGold = new Color(0.95f, 0.76f, 0.26f, 1f);
    private static readonly Color VintageCrimson = new Color(0.74f, 0.12f, 0.11f, 1f);

    public bool IsInMeleeRush => isInMeleeRush;

    void Awake()
    {
        EnsureComponentsCached();
        EnsureSceneReferences();
        PreloadBossEvents();
    }

    private void PreloadBossEvents()
    {
        PreloadSingleEvent(bossBgmEvent);
        PreloadSingleEvent(warningSirenEvent);
        PreloadSingleEvent(roarEvent);
        PreloadSingleEvent(shootEvent);
        PreloadSingleEvent(parryEvent);
        PreloadSingleEvent(bossHitEvent);
        PreloadSingleEvent(bossDefeatEvent);
    }

    private void PreloadSingleEvent(EventReference eventRef)
    {
        if (eventRef.IsNull) return;
        try
        {
            EventDescription desc = RuntimeManager.GetEventDescription(eventRef);
            if (desc.isValid()) desc.loadSampleData();
        }
        catch { }
    }

    private void EnsureComponentsCached()
    {
        if (isInitialized) return;
        isInitialized = true;

        SpriteRenderer[] renderers = GetComponentsInChildren<SpriteRenderer>(true);
        foreach (SpriteRenderer sr in renderers)
        {
            if (sr != null && sr.sprite != null)
            {
                bossSprite = sr;
                break;
            }
        }
        if (bossSprite == null && renderers.Length > 0)
        {
            bossSprite = renderers[0];
        }

        bossAnimator = GetComponentInChildren<Animator>(true);

        if (bossSprite != null)
        {
            originalColor = bossSprite.color;
            initialFlipX = faceLeftTowardsPlayer ? true : bossSprite.flipX;
            bossSprite.flipX = initialFlipX;
        }

        prefabBaseScale = new Vector3(
            Mathf.Abs(transform.localScale.x) > 0.001f ? Mathf.Abs(transform.localScale.x) : 1f,
            Mathf.Abs(transform.localScale.y) > 0.001f ? Mathf.Abs(transform.localScale.y) : 1f,
            Mathf.Abs(transform.localScale.z) > 0.001f ? Mathf.Abs(transform.localScale.z) : 1f
        );
    }

    public void ApplyBossData(BossData data, bool applyBackground = true)
    {
        if (data == null) return;
        EnsureComponentsCached();

        activeStageBossData = data;
        isStageBossEncounter = true;
        bossDisplayName = string.IsNullOrEmpty(data.bossName) ? bossDisplayName : data.bossName;
        bossThreatTitle = string.IsNullOrEmpty(data.threatTitle) ? bossThreatTitle : data.threatTitle;
        warningSubText = string.IsNullOrEmpty(data.levelTitle) ? warningSubText : data.levelTitle;

        if (applyBackground)
        {
            Sprite bossBg = data.GetEffectiveBackground(true);
            if (bossBg != null)
            {
                LevelSessionState.ApplyStageBackground(bossBg);
            }
        }

        if (data.bossSprite != null && bossSprite != null)
        {
            if (bossAnimator != null)
            {
                bossAnimator.enabled = false;
            }
            bossSprite.sprite = data.bossSprite;
            bossSprite.flipX = faceLeftTowardsPlayer ? true : initialFlipX;
        }

        if (data.spriteScale != Vector3.zero)
        {
            prefabBaseScale = new Vector3(
                Mathf.Abs(data.spriteScale.x),
                Mathf.Abs(data.spriteScale.y),
                Mathf.Abs(data.spriteScale.z)
            );
            transform.localScale = prefabBaseScale;
        }

        mouthOffset = data.mouthOffset;
        shockwaveColor = data.shockwaveColor;

        flyable = data.flyableBoss;
        moveStyle = data.moveStyle;
        moveSpeedMultiplier = Mathf.Max(0.5f, data.moveSpeedMultiplier);
        enablePhase2Enrage = data.enablePhase2Enrage;
        phase2EnrageTint = data.phase2EnrageTint;

        enableMeleeRush = data.enableMeleeRush;
        minRangedShotsBeforeRush = Mathf.Max(1, data.shotsBeforeMeleeRush);
        meleeRushChance = Mathf.Clamp01(data.meleeRushChance);
        meleeStrikesMin = Mathf.Max(2, data.meleeStrikesMin);
        meleeStrikesMax = Mathf.Max(meleeStrikesMin, data.meleeStrikesMax);

        maxBossHP = Mathf.Max(1, data.maxHP);
        parriesToKillBoss = maxBossHP;
        fireInterval = Mathf.Max(minFireInterval, data.fireInterval);
        bulletSpeed = Mathf.Max(3f, data.bulletSpeed);
        parryChance = Mathf.Clamp01(data.parryChance);

        if (data.normalBulletSprite != null) normalBulletSprite = data.normalBulletSprite;
        if (data.parryBulletSprite != null) parryBulletSprite = data.parryBulletSprite;
        if (data.bulletScaleMultiplier > 0.01f) bulletScaleMultiplier = data.bulletScaleMultiplier;
        if (data.customBulletWorldSize > 0.01f) targetBulletWorldSize = data.customBulletWorldSize;
        if (!data.customRoarEvent.IsNull) roarEvent = data.customRoarEvent;
        if (!data.customBossHitEvent.IsNull) bossHitEvent = data.customBossHitEvent;
        if (!data.customDefeatEvent.IsNull) bossDefeatEvent = data.customDefeatEvent;
        if (!data.levelBgmEvent.IsNull) bossBgmEvent = data.levelBgmEvent;

        PreloadBossEvents();
    }

    void LateUpdate()
    {
        bool targetFlipX = faceLeftTowardsPlayer ? true : initialFlipX;
        if (bossSprite != null && bossSprite.flipX != targetFlipX)
        {
            bossSprite.flipX = targetFlipX;
        }

        Vector3 s = transform.localScale;
        if (s.x < 0f || s.y < 0f)
        {
            transform.localScale = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
        }

        Vector3 euler = transform.eulerAngles;
        if (Mathf.Abs(euler.x) > 0.01f || Mathf.Abs(euler.y) > 0.01f)
        {
            transform.rotation = Quaternion.Euler(0f, 0f, euler.z);
        }
    }

    private Canvas ResolveMainHudCanvas()
    {
        Canvas[] allCanvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        Canvas bestCanvas = null;
        int bestScore = int.MinValue;

        foreach (Canvas c in allCanvases)
        {
            if (c == null || !c.isRootCanvas) continue;
            if (c.gameObject.name == "CupheadFilmOverlayCanvas") continue;

            int score = 0;
            if (IsChildOfNamedObject(c.transform, "BG")) score -= 120;
            if (c.renderMode == RenderMode.ScreenSpaceOverlay) score += 25;
            if (FindChildCaseInsensitive(c.transform, "ScoreText") != null) score += 40;
            if (FindChildCaseInsensitive(c.transform, "GameOverPanel") != null) score += 30;
            if (FindChildCaseInsensitive(c.transform, "BossHpContainer") != null) score += 35;
            if (c.gameObject.name == "Canvas") score += 20;

            if (score > bestScore)
            {
                bestScore = score;
                bestCanvas = c;
            }
        }

        return bestCanvas;
    }

    private bool IsChildOfNamedObject(Transform target, string ancestorName)
    {
        Transform current = target.parent;
        while (current != null)
        {
            if (string.Equals(current.name, ancestorName, StringComparison.OrdinalIgnoreCase))
                return true;
            current = current.parent;
        }
        return false;
    }

    private Transform FindChildCaseInsensitive(Transform parent, string targetName)
    {
        if (parent == null) return null;
        foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
        {
            if (child != parent && string.Equals(child.name, targetName, StringComparison.OrdinalIgnoreCase))
                return child;
        }
        return null;
    }

    private void EnsureSceneReferences()
    {
        if (spawner == null)
            spawner = Spawner.Instance != null ? Spawner.Instance : FindFirstObjectByType<Spawner>();

        if (alignWithHitZoneLanes)
        {
            Transform hzGround = GameObject.Find("HitZone_Ground")?.transform;
            Transform hzAir = GameObject.Find("HitZone_Air")?.transform;
            if (hzGround != null) groundSpawnPoint = hzGround;
            if (hzAir != null) airSpawnPoint = hzAir;
        }

        if (groundSpawnPoint == null)
            groundSpawnPoint = GameObject.Find("Ground_Spawn")?.transform;

        if (airSpawnPoint == null)
            airSpawnPoint = GameObject.Find("Air_Spawn")?.transform;

        if (playerTransform == null)
            playerTransform = GameObject.Find("Player")?.transform;

        mainHudCanvas = ResolveMainHudCanvas();
        if (mainHudCanvas != null)
        {
            if (customVintageFont == null)
            {
                TextMeshProUGUI sampleTmp = mainHudCanvas.GetComponentInChildren<TextMeshProUGUI>(true);
                if (sampleTmp != null) customVintageFont = sampleTmp.font;
            }

            if (warningPanel == null)
                warningPanel = FindChildCaseInsensitive(mainHudCanvas.transform, "WarningPanel")?.gameObject;

            if (warningPanel != null && warningCanvasGroup == null)
            {
                warningCanvasGroup = warningPanel.GetComponent<CanvasGroup>();
                if (warningCanvasGroup == null)
                    warningCanvasGroup = warningPanel.AddComponent<CanvasGroup>();
            }

            if (bossIntroBanner == null)
                bossIntroBanner = FindChildCaseInsensitive(mainHudCanvas.transform, "BossIntroBanner")?.gameObject;

            if (bossIntroBanner != null)
            {
                if (bossBannerCanvasGroup == null)
                {
                    bossBannerCanvasGroup = bossIntroBanner.GetComponent<CanvasGroup>();
                    if (bossBannerCanvasGroup == null)
                        bossBannerCanvasGroup = bossIntroBanner.AddComponent<CanvasGroup>();
                }
                if (bossNameText == null)
                    bossNameText = FindChildCaseInsensitive(bossIntroBanner.transform, "BossNameText")?.GetComponent<TextMeshProUGUI>();
                if (bossSubtitleText == null)
                    bossSubtitleText = FindChildCaseInsensitive(bossIntroBanner.transform, "BossSubtitleText")?.GetComponent<TextMeshProUGUI>();
            }

            if (bossHpContainer == null)
                bossHpContainer = FindChildCaseInsensitive(mainHudCanvas.transform, "BossHpContainer")?.gameObject;

            if (bossHpContainer != null)
            {
                if (bossHpSlider == null)
                    bossHpSlider = bossHpContainer.GetComponentInChildren<Slider>(true);
                if (bossHpText == null)
                    bossHpText = bossHpContainer.GetComponentInChildren<TextMeshProUGUI>(true);
            }
        }
    }

    private float GetGroundLaneY()
    {
        if (groundSpawnPoint != null) return groundSpawnPoint.position.y;
        if (playerTransform != null) return playerTransform.position.y;
        return 0f;
    }

    private float GetAirLaneY()
    {
        if (airSpawnPoint != null) return airSpawnPoint.position.y;
        return GetGroundLaneY() + 2.5f;
    }

    private Vector3 GetLaneHitZoneWorldPos(bool isAirLane)
    {
        Transform hz = isAirLane
            ? (HitZone.ActiveAirZone != null ? HitZone.ActiveAirZone.transform : GameObject.Find("HitZone_Air")?.transform)
            : (HitZone.ActiveGroundZone != null ? HitZone.ActiveGroundZone.transform : GameObject.Find("HitZone_Ground")?.transform);

        if (hz != null) return hz.position;

        float baseX = playerTransform != null ? playerTransform.position.x + 1.1f : -4.4f;
        float baseY = isAirLane ? GetAirLaneY() : GetGroundLaneY();
        return new Vector3(baseX, baseY, 0f);
    }

    private float GetMeleeEngageX()
    {
        Vector3 groundZonePos = GetLaneHitZoneWorldPos(false);
        return groundZonePos.x + Mathf.Max(1.1f, meleeEngageOffsetFromHitZone);
    }

    private float GetBossAudioVolume()
    {
        return GameFlowManager.Instance != null ? GameFlowManager.Instance.EffectiveBossSfxVolume : 1f;
    }

    private void PlayBossEvent(EventReference eventRef)
    {
        float vol = GetBossAudioVolume();
        if (eventRef.IsNull || vol <= 0.001f) return;

        EventInstance inst = RuntimeManager.CreateInstance(eventRef);
        if (inst.isValid())
        {
            inst.setVolume(vol);
            inst.start();
            inst.release();
        }
    }

    public int CalculateRequiredParriesForWave(int waveIndex)
    {
        if (isStageBossEncounter && LevelSessionState.IsStageMode && LevelSessionState.CurrentStageData != null)
        {
            return Mathf.Max(1, LevelSessionState.CurrentStageData.maxHP);
        }

        int baseVal = Mathf.Max(1, useParryKillCount ? parriesToKillBoss : maxBossHP);
        if (!scaleParriesByWave) return baseVal;

        int step = extraParriesPerWave > 0 ? extraParriesPerWave : 2;
        int maxCap = Mathf.Max(baseVal + 15, maxParriesToKillBoss);
        return Mathf.Clamp(baseVal + (Mathf.Max(0, waveIndex) * step), 1, maxCap);
    }

    public void StartBossFight(int waveIndex = 0)
    {
        gameObject.SetActive(true);
        EnsureComponentsCached();
        EnsureSceneReferences();

        if (LevelSessionState.IsStageMode && LevelSessionState.CurrentStageData != null)
        {
            ApplyBossData(LevelSessionState.CurrentStageData, true);
        }
        else if (activeStageBossData != null)
        {
            bool applyBg = EndlessStageBossPool.Instance == null || EndlessStageBossPool.Instance.changeBackgroundByBossStage;
            ApplyBossData(activeStageBossData, applyBg);
        }
        else
        {
            isStageBossEncounter = false;
        }

        currentWaveStep = Mathf.Max(0, waveIndex);
        fightElapsedTime = 0f;
        isPhase2Active = false;
        isInMeleeRush = false;
        rangedShotsSinceLastRush = 0;
        dynamicActionOffsetX = 0f;
        squashImpulse = 0f;

        maxBossHP = CalculateRequiredParriesForWave(currentWaveStep);
        currentBossHP = maxBossHP;
        consecutiveNonParry = 0;
        lastSingleLane = -1;
        sameSingleLaneStreak = 0;
        isFighting = false;

        if (useCupheadStyleIntroUI)
        {
            BuildCupheadIntroOverlays();
        }

        ClearRemainingNormalEnemies();

        if (bossHpContainer != null) bossHpContainer.SetActive(false);
        if (bossIntroBanner != null) bossIntroBanner.SetActive(false);
        if (warningPanel != null) warningPanel.SetActive(false);
        if (runtimeWarningRoot != null) runtimeWarningRoot.SetActive(false);
        if (runtimeBossBannerRoot != null) runtimeBossBannerRoot.SetActive(false);
        UpdateBossUI();

        float startY = GetGroundLaneY() + bossGroundYOffset;
        transform.position = new Vector3(13.5f, startY, 0f);
        previousFramePos = transform.position;
        transform.localScale = prefabBaseScale;
        transform.rotation = Quaternion.identity;

        if (bossSprite != null)
        {
            bossSprite.enabled = true;
            bossSprite.color = originalColor;
            bossSprite.flipX = faceLeftTowardsPlayer ? true : initialFlipX;
        }

        bool hasCustomStageSprite = isStageBossEncounter
            && activeStageBossData != null
            && activeStageBossData.bossSprite != null;

        if (bossAnimator != null)
        {
            bossAnimator.enabled = !hasCustomStageSprite;
            if (bossAnimator.enabled)
            {
                bossAnimator.speed = 1f;
            }
        }

        StopAllCoroutines();
        StartCoroutine(BossBattleRoutine());
    }

    private void ClearRemainingNormalEnemies()
    {
        EnemyMovement[] leftoverEnemies = FindObjectsByType<EnemyMovement>(FindObjectsSortMode.None);
        foreach (EnemyMovement enemy in leftoverEnemies)
        {
            if (enemy != null) Destroy(enemy.gameObject);
        }
    }

    private void GetCurrentScaledCombatStats(out float currentInterval, out float currentSpeed)
    {
        if (isStageBossEncounter && activeStageBossData != null)
        {
            float waveBoost = LevelSessionState.IsStageMode ? 1f : (1f + currentWaveStep * 0.06f);
            currentInterval = Mathf.Max(minFireInterval, activeStageBossData.GetEffectiveBeatInterval(isPhase2Active) / waveBoost);
            currentSpeed = Mathf.Min(maxBulletSpeed, activeStageBossData.GetEffectiveBulletSpeed(isPhase2Active) * Mathf.Lerp(1f, waveBoost, 0.7f));
            return;
        }

        float phaseTempoMult = isPhase2Active ? 1.20f : 1.0f;

        if (!enableEndlessBossScaling)
        {
            currentInterval = Mathf.Max(minFireInterval, fireInterval / phaseTempoMult);
            currentSpeed = Mathf.Min(maxBulletSpeed, bulletSpeed * (isPhase2Active ? 1.12f : 1.0f));
            return;
        }

        float spawnerMult = (syncWithSpawnerSpeed && spawner != null)
            ? Mathf.Max(1f, spawner.CurrentEnemySpeedMultiplier)
            : 1f;

        float rawInterval = (fireInterval - (currentWaveStep * fireAccelerationPerWave) - (fightElapsedTime * fireIntervalDropPerSecond)) / (Mathf.Lerp(1f, spawnerMult, 0.55f) * phaseTempoMult);
        currentInterval = Mathf.Clamp(rawInterval, minFireInterval, fireInterval);

        float rawSpeed = (bulletSpeed + (currentWaveStep * bulletSpeedBonusPerWave) + (fightElapsedTime * bulletSpeedGainPerSecond)) * Mathf.Lerp(1f, spawnerMult, 0.45f) * (isPhase2Active ? 1.12f : 1.0f);
        currentSpeed = Mathf.Clamp(rawSpeed, bulletSpeed, maxBulletSpeed);
    }

    private float GetWaveProgressionRatio()
    {
        int baseVal = Mathf.Max(1, parriesToKillBoss);
        int maxCap = Mathf.Max(baseVal + 9, maxParriesToKillBoss);
        if (maxCap <= baseVal) return Mathf.Clamp01(currentWaveStep * 0.2f);
        return Mathf.Clamp01((float)(maxBossHP - baseVal) / (maxCap - baseVal));
    }

    private bool ChooseNextSingleLaneIsAir()
    {
        float airProb = (isStageBossEncounter && activeStageBossData != null)
            ? Mathf.Clamp(activeStageBossData.airNoteRatio, 0.1f, 0.9f)
            : 0.5f;

        int lane = UnityEngine.Random.value < airProb ? 1 : 0;
        if (lane == lastSingleLane)
        {
            sameSingleLaneStreak++;
            if (sameSingleLaneStreak >= 2)
            {
                lane = 1 - lane;
                sameSingleLaneStreak = 0;
            }
        }
        else
        {
            sameSingleLaneStreak = 0;
        }

        lastSingleLane = lane;
        return lane == 1;
    }

    private float ComputeCupheadBattleX()
    {
        if (moveStyle == BossMoveStyle.ClassicStaticX)
        {
            return bossRestX + dynamicActionOffsetX;
        }

        float speedScale = moveSpeedMultiplier * (isPhase2Active ? 1.25f : 1.0f);
        float sway = 0f;

        switch (moveStyle)
        {
            case BossMoveStyle.HoverFigureEight:
                sway = Mathf.Sin(fightElapsedTime * horizontalSwaySpeed * speedScale) * (horizontalSwayRange * 1.25f);
                break;

            case BossMoveStyle.AggressiveLunge:
                sway = Mathf.Sin(fightElapsedTime * horizontalSwaySpeed * 0.85f * speedScale) * (horizontalSwayRange * 0.7f);
                break;

            case BossMoveStyle.CupheadDynamic:
            default:
                sway = Mathf.Sin(fightElapsedTime * horizontalSwaySpeed * speedScale) * horizontalSwayRange;
                break;
        }

        return bossRestX + sway + dynamicActionOffsetX;
    }

    private void ApplyCupheadRubberHoseMotion(float dt)
    {
        if (!enableRubberHoseSquash) return;

        float safeDt = Mathf.Max(dt, 0.008f);
        Vector3 rawVelocity = (transform.position - previousFramePos) / safeDt;
        previousFramePos = transform.position;

        Vector3 clampedVel = new Vector3(
            Mathf.Clamp(rawVelocity.x, -12f, 12f),
            Mathf.Clamp(rawVelocity.y, -12f, 12f),
            0f
        );

        squashImpulse = Mathf.MoveTowards(squashImpulse, 0f, dt * 4.5f);

        float idleBreath = Mathf.Sin(fightElapsedTime * 7.5f) * 0.04f;
        float velocityStretchY = Mathf.Clamp(clampedVel.y * 0.01f, -0.12f, 0.14f);
        float totalStretchY = Mathf.Clamp(idleBreath + velocityStretchY - squashImpulse, -0.22f, 0.24f);

        float multX = Mathf.Clamp(1f - totalStretchY * 0.85f, 0.78f, 1.25f);
        float multY = Mathf.Clamp(1f + totalStretchY, 0.78f, 1.25f);

        transform.localScale = new Vector3(
            Mathf.Abs(prefabBaseScale.x) * multX,
            Mathf.Abs(prefabBaseScale.y) * multY,
            Mathf.Abs(prefabBaseScale.z)
        );

        float tiltZ = Mathf.Clamp(-clampedVel.x * 1.2f + clampedVel.y * 0.6f, -9f, 9f);
        transform.rotation = Quaternion.Lerp(transform.rotation, Quaternion.Euler(0f, 0f, tiltZ), dt * 14f);
    }

    private IEnumerator PlayPhase2EnrageTransition()
    {
        isPhase2Active = true;
        PlayBossEvent(roarEvent);

        Transform camTransform = Camera.main != null ? Camera.main.transform : null;
        Vector3 originalCamPos = camTransform != null ? camTransform.position : Vector3.zero;

        RoarShockwave.Spawn(transform.TransformPoint(mouthOffset), phase2EnrageTint, 18f, 0.7f);

        float duration = 0.52f;
        float elapsed = 0f;
        while (elapsed < duration && isFighting)
        {
            float dt = Time.deltaTime;
            elapsed += dt;

            if (bossSprite != null)
            {
                bossSprite.color = (Mathf.FloorToInt(elapsed * 24f) % 2 == 0) ? VintageGold : phase2EnrageTint;
            }

            float pulse = 1f + Mathf.Sin((elapsed / duration) * Mathf.PI) * 0.18f;
            transform.localScale = prefabBaseScale * pulse;

            if (camTransform != null)
            {
                camTransform.position = originalCamPos + new Vector3(UnityEngine.Random.Range(-0.22f, 0.22f), UnityEngine.Random.Range(-0.22f, 0.22f), 0f);
            }

            yield return null;
        }

        if (camTransform != null) camTransform.position = originalCamPos;
        if (bossSprite != null) bossSprite.color = phase2EnrageTint;
        transform.localScale = prefabBaseScale;
        previousFramePos = transform.position;
    }

    private IEnumerator BossBattleRoutine()
    {
        if (GameFlowManager.Instance != null)
        {
            GameFlowManager.Instance.SetBGMVolumeMultiplier(0.2f);
        }

        yield return StartCoroutine(PlayWarningSequence());

        if (GameFlowManager.Instance != null)
        {
            if (!bossBgmEvent.IsNull)
                GameFlowManager.Instance.SwitchToBossBGM(bossBgmEvent);
            GameFlowManager.Instance.SetBGMVolumeMultiplier(1f);
        }

        while (transform.position.x > bossRestX)
        {
            float dt = Time.deltaTime;
            transform.position = Vector3.MoveTowards(
                transform.position,
                new Vector3(bossRestX, transform.position.y, 0f),
                9.5f * dt
            );
            ApplyCupheadRubberHoseMotion(dt);
            yield return null;
        }

        yield return StartCoroutine(PlayRoarSequence());

        // Đã gỡ bỏ popup Tutorial riêng theo từng Boss trong gameplay

        if (bossHpContainer != null) bossHpContainer.SetActive(true);
        isFighting = true;
        previousFramePos = transform.position;
        yield return new WaitForSeconds(0.2f);

        while (isFighting && currentBossHP > 0)
        {
            if (enablePhase2Enrage && !isPhase2Active && maxBossHP >= 3 && currentBossHP <= Mathf.CeilToInt(maxBossHP * 0.5f))
            {
                yield return StartCoroutine(PlayPhase2EnrageTransition());
            }

            GetCurrentScaledCombatStats(out float activeFireInterval, out float activeBulletSpeed);

            if (enableMeleeRush && currentBossHP > 0 && rangedShotsSinceLastRush >= minRangedShotsBeforeRush)
            {
                float effectiveRushChance = isPhase2Active ? Mathf.Min(0.95f, meleeRushChance + 0.15f) : meleeRushChance;
                if (UnityEngine.Random.value < effectiveRushChance)
                {
                    rangedShotsSinceLastRush = 0;
                    yield return StartCoroutine(BossMeleeRushRoutine(activeFireInterval));
                    if (!isFighting || currentBossHP <= 0) break;
                    continue;
                }
            }

            float waveProgress = enableEndlessBossScaling ? GetWaveProgressionRatio() : 0f;
            float effectiveDoubleLaneChance = (isStageBossEncounter && activeStageBossData != null)
                ? activeStageBossData.GetEffectiveDoubleNoteChance(isPhase2Active)
                : Mathf.Clamp(doubleLaneAttackChance + (waveProgress * 0.25f) + (isPhase2Active ? 0.15f : 0f), 0f, 0.78f);

            bool shootBothLanes = (parryChance > 0f) && (UnityEngine.Random.value < effectiveDoubleLaneChance);
            float airY = GetAirLaneY();
            float groundY = GetGroundLaneY();
            float groundRestY = groundY + bossGroundYOffset;
            float airPeakY = airY + bossGroundYOffset;

            bool shootAirLane = ChooseNextSingleLaneIsAir();
            float pullbackTarget = (moveStyle == BossMoveStyle.ClassicStaticX)
                ? 0f
                : (moveStyle == BossMoveStyle.AggressiveLunge ? telegraphPullbackDistance * 1.3f : telegraphPullbackDistance);
            float lungeTarget = (moveStyle == BossMoveStyle.ClassicStaticX)
                ? 0f
                : (moveStyle == BossMoveStyle.AggressiveLunge ? -lungeForwardDistance * 1.35f : -lungeForwardDistance);

            if (flyable)
            {
                float targetLaneY = shootBothLanes
                    ? (airY + groundY) * 0.5f
                    : (shootAirLane ? airY : groundY);

                float targetBossY = targetLaneY + bossGroundYOffset;
                float telegraphTime = Mathf.Clamp(activeFireInterval * 0.34f, 0.14f, 0.32f);
                float moveElapsed = 0f;
                float initialY = transform.position.y;
                float startOffsetX = dynamicActionOffsetX;

                while (moveElapsed < telegraphTime && isFighting)
                {
                    float dt = Time.deltaTime;
                    moveElapsed += dt;
                    fightElapsedTime += dt;

                    float t = Mathf.Clamp01(moveElapsed / telegraphTime);
                    float smoothT = Mathf.SmoothStep(0f, 1f, t);
                    float newY = Mathf.Lerp(initialY, targetBossY, smoothT);
                    dynamicActionOffsetX = Mathf.Lerp(startOffsetX, pullbackTarget, smoothT);
                    squashImpulse = Mathf.Lerp(0f, 0.12f, smoothT);

                    transform.position = new Vector3(ComputeCupheadBattleX(), newY, 0f);
                    ApplyCupheadRubberHoseMotion(dt);
                    yield return null;
                }

                if (!isFighting) break;

                dynamicActionOffsetX = lungeTarget;
                squashImpulse = -0.14f;

                if (shootBothLanes)
                    FireDoubleLaneVolley(airY, groundY, activeBulletSpeed);
                else
                    FireSingleLaneBullet(shootAirLane, targetLaneY, activeBulletSpeed);

                rangedShotsSinceLastRush++;

                bool isInAir = targetBossY > groundRestY + 0.15f;
                float remainingCooldown = Mathf.Max(0.18f, activeFireInterval - telegraphTime);
                float cooldownElapsed = 0f;
                while (cooldownElapsed < remainingCooldown && isFighting)
                {
                    float dt = Time.deltaTime;
                    cooldownElapsed += dt;
                    fightElapsedTime += dt;

                    dynamicActionOffsetX = Mathf.Lerp(dynamicActionOffsetX, 0f, dt * 8f);

                    float hoverFreq = airHoverFrequency * moveSpeedMultiplier * (isPhase2Active ? 1.25f : 1f);
                    float hoverAmp = airHoverAmplitude * (moveStyle == BossMoveStyle.HoverFigureEight ? 1.45f : 1f);
                    float hoverOffset = isInAir
                        ? Mathf.Sin(fightElapsedTime * hoverFreq) * hoverAmp
                        : Mathf.Abs(Mathf.Sin(fightElapsedTime * 6f)) * 0.08f;

                    transform.position = new Vector3(ComputeCupheadBattleX(), targetBossY + hoverOffset, 0f);
                    ApplyCupheadRubberHoseMotion(dt);
                    yield return null;
                }
            }
            else
            {
                if (shootAirLane || shootBothLanes)
                {
                    float jumpUpTime = Mathf.Clamp(activeFireInterval * 0.36f, 0.16f, 0.32f);
                    float jumpElapsed = 0f;
                    float startOffsetX = dynamicActionOffsetX;

                    while (jumpElapsed < jumpUpTime && isFighting)
                    {
                        float dt = Time.deltaTime;
                        jumpElapsed += dt;
                        fightElapsedTime += dt;

                        float t = Mathf.Clamp01(jumpElapsed / jumpUpTime);
                        float easeOutJump = 1f - (1f - t) * (1f - t);
                        float newY = Mathf.Lerp(groundRestY, airPeakY, easeOutJump);
                        dynamicActionOffsetX = Mathf.Lerp(startOffsetX, pullbackTarget * 0.75f, easeOutJump);

                        transform.position = new Vector3(ComputeCupheadBattleX(), newY, 0f);
                        ApplyCupheadRubberHoseMotion(dt);
                        yield return null;
                    }

                    if (!isFighting) break;

                    dynamicActionOffsetX = lungeTarget;
                    squashImpulse = -0.14f;
                    transform.position = new Vector3(ComputeCupheadBattleX(), airPeakY, 0f);

                    if (shootBothLanes)
                        FireDoubleLaneVolley(airY, groundY, activeBulletSpeed);
                    else
                        FireSingleLaneBullet(true, airY, activeBulletSpeed);

                    rangedShotsSinceLastRush++;

                    float fallDownTime = Mathf.Clamp(activeFireInterval * 0.36f, 0.16f, 0.32f);
                    float fallElapsed = 0f;
                    while (fallElapsed < fallDownTime && isFighting)
                    {
                        float dt = Time.deltaTime;
                        fallElapsed += dt;
                        fightElapsedTime += dt;

                        float t = Mathf.Clamp01(fallElapsed / fallDownTime);
                        float easeInGravity = t * t;
                        float newY = Mathf.Lerp(airPeakY, groundRestY, easeInGravity);
                        dynamicActionOffsetX = Mathf.Lerp(dynamicActionOffsetX, 0f, dt * 7f);

                        transform.position = new Vector3(ComputeCupheadBattleX(), newY, 0f);
                        ApplyCupheadRubberHoseMotion(dt);
                        yield return null;
                    }

                    if (!isFighting) break;
                    squashImpulse = 0.16f;

                    float remainingCooldown = Mathf.Max(0.12f, activeFireInterval - jumpUpTime - fallDownTime);
                    float cooldownElapsed = 0f;
                    while (cooldownElapsed < remainingCooldown && isFighting)
                    {
                        float dt = Time.deltaTime;
                        cooldownElapsed += dt;
                        fightElapsedTime += dt;

                        dynamicActionOffsetX = Mathf.Lerp(dynamicActionOffsetX, 0f, dt * 8f);
                        transform.position = new Vector3(ComputeCupheadBattleX(), groundRestY, 0f);
                        ApplyCupheadRubberHoseMotion(dt);
                        yield return null;
                    }
                }
                else
                {
                    float telegraphTime = Mathf.Clamp(activeFireInterval * 0.34f, 0.14f, 0.3f);
                    float waitElapsed = 0f;
                    float startOffsetX = dynamicActionOffsetX;

                    while (waitElapsed < telegraphTime && isFighting)
                    {
                        float dt = Time.deltaTime;
                        waitElapsed += dt;
                        fightElapsedTime += dt;

                        float t = Mathf.Clamp01(waitElapsed / telegraphTime);
                        dynamicActionOffsetX = Mathf.Lerp(startOffsetX, pullbackTarget, Mathf.SmoothStep(0f, 1f, t));
                        squashImpulse = Mathf.Lerp(0f, 0.12f, t);

                        transform.position = new Vector3(ComputeCupheadBattleX(), groundRestY, 0f);
                        ApplyCupheadRubberHoseMotion(dt);
                        yield return null;
                    }

                    if (!isFighting) break;

                    dynamicActionOffsetX = lungeTarget;
                    squashImpulse = -0.15f;
                    FireSingleLaneBullet(false, groundY, activeBulletSpeed);
                    rangedShotsSinceLastRush++;

                    float remainingCooldown = Mathf.Max(0.18f, activeFireInterval - telegraphTime);
                    float cooldownElapsed = 0f;
                    while (cooldownElapsed < remainingCooldown && isFighting)
                    {
                        float dt = Time.deltaTime;
                        cooldownElapsed += dt;
                        fightElapsedTime += dt;

                        dynamicActionOffsetX = Mathf.Lerp(dynamicActionOffsetX, 0f, dt * 8f);
                        transform.position = new Vector3(ComputeCupheadBattleX(), groundRestY, 0f);
                        ApplyCupheadRubberHoseMotion(dt);
                        yield return null;
                    }
                }
            }
        }
    }

    private IEnumerator BossMeleeRushRoutine(float currentBeatInterval)
    {
        isInMeleeRush = true;
        ActiveMeleeBoss = this;

        int minStrikes = Mathf.Max(2, meleeStrikesMin);
        int maxStrikes = Mathf.Max(minStrikes, meleeStrikesMax);
        if (isPhase2Active) maxStrikes += 1;
        int strikeCount = UnityEngine.Random.Range(minStrikes, maxStrikes + 1);

        PlayBossEvent(roarEvent);
        RoarShockwave.Spawn(transform.TransformPoint(mouthOffset), VintageGold, 11f, 0.45f);

        Vector3 preDashPos = transform.position;
        Vector3 pullbackPos = new Vector3(preDashPos.x + 1.15f, GetGroundLaneY() + bossGroundYOffset, 0f);
        float windupPreDash = 0.24f;
        float tWindup = 0f;

        while (tWindup < windupPreDash && isFighting && currentBossHP > 0)
        {
            float dt = Time.deltaTime;
            tWindup += dt;
            fightElapsedTime += dt;

            float p = Mathf.Clamp01(tWindup / windupPreDash);
            transform.position = Vector3.Lerp(preDashPos, pullbackPos, Mathf.SmoothStep(0f, 1f, p));
            squashImpulse = Mathf.Lerp(0f, 0.16f, p);
            ApplyCupheadRubberHoseMotion(dt);
            yield return null;
        }

        float engageX = GetMeleeEngageX();
        float groundBossY = GetGroundLaneY() + bossGroundYOffset;
        Vector3 engageGroundPos = new Vector3(engageX, groundBossY, 0f);

        float dashElapsed = 0f;
        float safeDashDur = Mathf.Max(0.14f, meleeDashInDuration);
        Vector3 dashStartPos = transform.position;

        while (dashElapsed < safeDashDur && isFighting && currentBossHP > 0)
        {
            float dt = Time.deltaTime;
            dashElapsed += dt;
            fightElapsedTime += dt;

            float p = Mathf.Clamp01(dashElapsed / safeDashDur);
            float easeOut = 1f - Mathf.Pow(1f - p, 3f);
            transform.position = Vector3.Lerp(dashStartPos, engageGroundPos, easeOut);
            squashImpulse = -0.18f * (1f - p);
            ApplyCupheadRubberHoseMotion(dt);
            yield return null;
        }

        transform.position = engageGroundPos;
        RoarShockwave.Spawn(engageGroundPos + Vector3.left * 0.7f, shockwaveColor, 8.5f, 0.35f);

        int successfulParries = 0;
        float strikeCadence = Mathf.Clamp(currentBeatInterval * 0.92f, 0.48f, 1.15f);
        float windupLeadTime = Mathf.Clamp(strikeCadence * 0.68f, 0.34f, 0.72f);

        for (int i = 0; i < strikeCount; i++)
        {
            if (!isFighting || currentBossHP <= 0) break;

            bool isAirStrike = ChooseNextSingleLaneIsAir();
            Vector3 targetZonePos = GetLaneHitZoneWorldPos(isAirStrike);
            float targetBossY = (isAirStrike ? GetAirLaneY() : GetGroundLaneY()) + bossGroundYOffset;

            float strikeExactTime = Time.time + windupLeadTime;
            float strikeStartTime = Time.time;

            if (showMeleeTimingRing)
            {
                CleanupActiveMeleeIndicator();
                activeMeleeIndicator = BossMeleeTelegraphIndicator.Spawn(
                    targetZonePos,
                    transform.position,
                    isAirStrike,
                    windupLeadTime
                );
            }

            bool strikeResolved = false;
            float startStrikeY = transform.position.y;
            float recoilOffsetX = 0f;

            while (!strikeResolved && isFighting && currentBossHP > 0)
            {
                float dt = Time.deltaTime;
                fightElapsedTime += dt;

                float now = Time.time;
                float windupProgress = Mathf.Clamp01((now - strikeStartTime) / windupLeadTime);

                float currentBossY = Mathf.Lerp(startStrikeY, targetBossY, Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, windupProgress * 1.4f)));
                float swingPullback = Mathf.Sin(windupProgress * Mathf.PI * 0.85f) * 0.55f;
                recoilOffsetX = Mathf.MoveTowards(recoilOffsetX, 0f, dt * 4.5f);

                transform.position = new Vector3(engageX + swingPullback + recoilOffsetX, currentBossY, 0f);
                ApplyCupheadRubberHoseMotion(dt);

                if (activeMeleeIndicator != null)
                {
                    activeMeleeIndicator.UpdateTelegraph(now, strikeExactTime, windupLeadTime, transform.position);
                }

                if (GameFlowManager.Instance == null || GameFlowManager.Instance.isPlaying)
                {
                    bool airPressed = Input.GetKeyDown(airParryKey) || MobileTouchInput.GetLaneDown(true);
                    bool groundPressed = Input.GetKeyDown(groundParryKey) || MobileTouchInput.GetLaneDown(false);

                    if (airPressed || groundPressed)
                    {
                        bool pressedCorrectLane = (isAirStrike && airPressed) || (!isAirStrike && groundPressed);
                        float signedDiff = now - strikeExactTime;
                        float absDiff = Mathf.Abs(signedDiff);

                        if (pressedCorrectLane && absDiff <= meleeGoodWindow)
                        {
                            strikeResolved = true;
                            bool isPerfect = absDiff <= meleePerfectWindow;
                            successfulParries++;
                            recoilOffsetX = isPerfect ? 0.65f : 0.4f;

                            ResolveMeleeParrySuccess(targetZonePos, isPerfect);
                        }
                        else if (pressedCorrectLane && signedDiff < 0f && absDiff <= meleeEarlyMissWindow)
                        {
                            strikeResolved = true;
                            ResolveMeleeStrikeMissed(targetZonePos, engageX, targetBossY);
                        }
                        else if (!pressedCorrectLane && absDiff <= meleeGoodWindow)
                        {
                            strikeResolved = true;
                            ResolveMeleeStrikeMissed(targetZonePos, engageX, targetBossY);
                        }
                    }
                }

                if (!strikeResolved && now > strikeExactTime + meleeGoodWindow)
                {
                    strikeResolved = true;
                    ResolveMeleeStrikeMissed(targetZonePos, engageX, targetBossY);
                }

                yield return null;
            }

            CleanupActiveMeleeIndicator();

            if (!isFighting || currentBossHP <= 0) break;

            float postStrikeRest = Mathf.Max(0.12f, strikeCadence - windupLeadTime);
            float restElapsed = 0f;
            while (restElapsed < postStrikeRest && isFighting && currentBossHP > 0)
            {
                float dt = Time.deltaTime;
                restElapsed += dt;
                fightElapsedTime += dt;
                recoilOffsetX = Mathf.MoveTowards(recoilOffsetX, 0f, dt * 5f);
                transform.position = new Vector3(engageX + recoilOffsetX, transform.position.y, 0f);
                ApplyCupheadRubberHoseMotion(dt);
                yield return null;
            }
        }

        CleanupActiveMeleeIndicator();

        if (isFighting && currentBossHP > 0)
        {
            if (successfulParries > 0)
            {
                PlayBossEvent(parryEvent);
                RoarShockwave.Spawn(transform.position, VintageGold, 13f, 0.42f);
            }

            float kbElapsed = 0f;
            float safeKbDur = Mathf.Max(0.2f, meleeKnockbackDuration);
            Vector3 kbStart = transform.position;
            Vector3 kbEnd = new Vector3(bossRestX, groundBossY, 0f);

            while (kbElapsed < safeKbDur && isFighting && currentBossHP > 0)
            {
                float dt = Time.deltaTime;
                kbElapsed += dt;
                fightElapsedTime += dt;

                float p = Mathf.Clamp01(kbElapsed / safeKbDur);
                float easeOut = 1f - Mathf.Pow(1f - p, 3f);
                float arcY = Mathf.Sin(p * Mathf.PI) * 1.35f;

                Vector3 nextPos = Vector3.Lerp(kbStart, kbEnd, easeOut);
                nextPos.y += arcY;
                transform.position = nextPos;
                ApplyCupheadRubberHoseMotion(dt);
                yield return null;
            }

            transform.position = kbEnd;
            squashImpulse = 0.16f;
        }

        isInMeleeRush = false;
        if (ActiveMeleeBoss == this) ActiveMeleeBoss = null;
    }

    private void ResolveMeleeParrySuccess(Vector3 zonePos, bool isPerfect)
    {
        string label = isPerfect ? "PERFECT!" : "GOOD";
        Color popupColor = isPerfect
            ? new Color(1f, 0.85f, 0.1f, 1f)
            : new Color(0.2f, 0.95f, 0.45f, 1f);
        int points = isPerfect ? 150 : 80;

        HitZone.SpawnFloatingJudgement(zonePos + Vector3.up * 0.95f, label, popupColor);

        if (ScoreManager.Instance != null)
        {
            ScoreManager.Instance.RegisterHit(isPerfect ? HitJudgmentType.Perfect : HitJudgmentType.Good, points);
        }

        if (PlayerHealth.Instance != null)
        {
            PlayerHealth.Instance.NotifySuccessfulHit();
        }

        PlayBossEvent(parryEvent);
        if (isPerfect && currentBossHP > 1)
        {
            TriggerParryHitstop();
        }

        Vector3 clashPoint = Vector3.Lerp(zonePos, transform.position, 0.45f);
        RoarShockwave.Spawn(clashPoint, popupColor, isPerfect ? 8.5f : 6.0f, 0.3f);

        GameObject sparkObj = new GameObject("MeleeParrySpark");
        sparkObj.transform.position = clashPoint;
        BossExplosionBurstFX fx = sparkObj.AddComponent<BossExplosionBurstFX>();
        fx.Play(isPerfect ? 0.85f : 0.6f);

        TakeBossDamage(1);
    }

    private void ResolveMeleeStrikeMissed(Vector3 zonePos, float engageX, float targetBossY)
    {
        Color missColor = new Color(1f, 0.25f, 0.25f, 1f);
        HitZone.SpawnFloatingJudgement(zonePos + Vector3.up * 0.95f, "MISS", missColor);

        if (ScoreManager.Instance != null)
        {
            ScoreManager.Instance.RegisterMiss();
        }

        transform.position = new Vector3(engageX - 0.55f, targetBossY, 0f);
        squashImpulse = -0.2f;

        if (PlayerHealth.Instance != null)
        {
            PlayerHealth.Instance.TakeDamage(1);
        }
    }

    private void CleanupActiveMeleeIndicator()
    {
        if (activeMeleeIndicator != null)
        {
            Destroy(activeMeleeIndicator.gameObject);
            activeMeleeIndicator = null;
        }
    }

    private void BuildCupheadIntroOverlays()
    {
        if (mainHudCanvas == null)
            mainHudCanvas = ResolveMainHudCanvas();

        if (mainHudCanvas == null) return;

        if (runtimeWarningRoot != null) Destroy(runtimeWarningRoot);
        runtimeWarningRoot = CreateCupheadVintageCardOverlay(
            "CupheadWarningOverlay",
            warningMainText,
            warningSubText,
            -2.5f,
            out runtimeWarningGroup,
            out runtimeWarningBadgeRect,
            out runtimeWarningBorderFlash,
            out runtimeWarningMainTmp,
            out runtimeWarningSubTmp
        );
        runtimeWarningRoot.SetActive(false);

        if (runtimeBossBannerRoot != null) Destroy(runtimeBossBannerRoot);
        runtimeBossBannerRoot = CreateCupheadVintageCardOverlay(
            "CupheadBossIntroBanner",
            bossDisplayName,
            $"{bossThreatTitle} ({maxBossHP} PARRY)",
            2.2f,
            out runtimeBossBannerGroup,
            out runtimeBossCardRect,
            out runtimeBossBorderFlash,
            out runtimeBossNameTmp,
            out runtimeBossSubTmp
        );
        runtimeBossBannerRoot.SetActive(false);
    }

    private GameObject CreateCupheadVintageCardOverlay(
        string overlayName,
        string mainRibbonTitle,
        string subBottomTitle,
        float cardTiltDegrees,
        out CanvasGroup outGroup,
        out RectTransform outCardRect,
        out Image outBorderFlash,
        out TextMeshProUGUI outMainTmp,
        out TextMeshProUGUI outSubTmp)
    {
        GameObject rootObj = new GameObject(overlayName);
        rootObj.transform.SetParent(mainHudCanvas.transform, false);
        RectTransform rootRect = rootObj.AddComponent<RectTransform>();
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.offsetMin = Vector2.zero;
        rootRect.offsetMax = Vector2.zero;

        outGroup = rootObj.AddComponent<CanvasGroup>();
        outGroup.alpha = 0f;
        outGroup.blocksRaycasts = false;

        CreateCinemaBar(rootObj.transform, "TopCinemaBar", true, 92f);
        CreateCinemaBar(rootObj.transform, "BottomCinemaBar", false, 92f);

        GameObject badgeObj = new GameObject("VintageTitleCard");
        badgeObj.transform.SetParent(rootObj.transform, false);
        outCardRect = badgeObj.AddComponent<RectTransform>();
        outCardRect.anchorMin = new Vector2(0.5f, 0.5f);
        outCardRect.anchorMax = new Vector2(0.5f, 0.5f);
        outCardRect.sizeDelta = new Vector2(1140f, 285f);
        outCardRect.anchoredPosition = new Vector2(0f, 15f);
        outCardRect.localRotation = Quaternion.Euler(0f, 0f, cardTiltDegrees);

        Image outerGlowImg = badgeObj.AddComponent<Image>();
        outerGlowImg.color = new Color(0.95f, 0.22f, 0.14f, 0.95f);
        outerGlowImg.raycastTarget = false;
        outBorderFlash = outerGlowImg;

        Shadow badgeShadow = badgeObj.AddComponent<Shadow>();
        badgeShadow.effectColor = new Color(0f, 0f, 0f, 0.72f);
        badgeShadow.effectDistance = new Vector2(12f, -14f);

        GameObject inkFrameObj = CreateInsetPanel(badgeObj.transform, "InkFrame", new Vector2(10f, 10f), InkSepia);
        GameObject creamCardObj = CreateInsetPanel(inkFrameObj.transform, "CreamPaper", new Vector2(10f, 10f), VintageCream);
        GameObject innerRuleObj = CreateInsetPanel(creamCardObj.transform, "InnerRule", new Vector2(12f, 12f), InkSepia);
        GameObject innerFillObj = CreateInsetPanel(innerRuleObj.transform, "InnerPaper", new Vector2(4f, 4f), VintageCream);

        GameObject ribbonObj = new GameObject("TitleRedRibbon");
        ribbonObj.transform.SetParent(innerFillObj.transform, false);
        RectTransform ribRect = ribbonObj.AddComponent<RectTransform>();
        ribRect.anchorMin = new Vector2(0.06f, 0.44f);
        ribRect.anchorMax = new Vector2(0.94f, 0.88f);
        ribRect.offsetMin = Vector2.zero;
        ribRect.offsetMax = Vector2.zero;
        Image ribImg = ribbonObj.AddComponent<Image>();
        ribImg.color = VintageCrimson;
        ribImg.raycastTarget = false;
        Outline ribOutline = ribbonObj.AddComponent<Outline>();
        ribOutline.effectColor = InkSepia;
        ribOutline.effectDistance = new Vector2(4f, -4f);

        outMainTmp = CreateVintageTmp(
            ribbonObj.transform,
            "RibbonMainText",
            mainRibbonTitle,
            80f,
            VintageGold,
            InkSepia,
            4.5f,
            FontStyles.Bold | FontStyles.Italic
        );
        outMainTmp.characterSpacing = 5f;

        GameObject subHolder = new GameObject("CardSubHolder");
        subHolder.transform.SetParent(innerFillObj.transform, false);
        RectTransform subRect = subHolder.AddComponent<RectTransform>();
        subRect.anchorMin = new Vector2(0.05f, 0.08f);
        subRect.anchorMax = new Vector2(0.95f, 0.42f);
        subRect.offsetMin = Vector2.zero;
        subRect.offsetMax = Vector2.zero;

        outSubTmp = CreateVintageTmp(
            subHolder.transform,
            "CardSubText",
            subBottomTitle,
            40f,
            InkSepia,
            new Color(1f, 0.96f, 0.85f, 0.8f),
            2f,
            FontStyles.Bold | FontStyles.Italic
        );
        outSubTmp.characterSpacing = 3f;

        return rootObj;
    }

    private void CreateCinemaBar(Transform parent, string objName, bool isTop, float height)
    {
        GameObject barObj = new GameObject(objName);
        barObj.transform.SetParent(parent, false);
        RectTransform rect = barObj.AddComponent<RectTransform>();
        rect.anchorMin = isTop ? new Vector2(0f, 1f) : new Vector2(0f, 0f);
        rect.anchorMax = isTop ? new Vector2(1f, 1f) : new Vector2(1f, 0f);
        rect.pivot = isTop ? new Vector2(0.5f, 1f) : new Vector2(0.5f, 0f);
        rect.sizeDelta = new Vector2(0f, height);
        rect.anchoredPosition = Vector2.zero;

        Image img = barObj.AddComponent<Image>();
        img.color = InkSepia;
        img.raycastTarget = false;

        GameObject trimObj = new GameObject("GoldTrim");
        trimObj.transform.SetParent(barObj.transform, false);
        RectTransform trimRect = trimObj.AddComponent<RectTransform>();
        trimRect.anchorMin = isTop ? new Vector2(0f, 0f) : new Vector2(0f, 1f);
        trimRect.anchorMax = isTop ? new Vector2(1f, 0f) : new Vector2(1f, 1f);
        trimRect.pivot = new Vector2(0.5f, 0.5f);
        trimRect.sizeDelta = new Vector2(0f, 6f);
        trimRect.anchoredPosition = isTop ? new Vector2(0f, 8f) : new Vector2(0f, -8f);
        Image trimImg = trimObj.AddComponent<Image>();
        trimImg.color = VintageGold;
        trimImg.raycastTarget = false;
    }

    private GameObject CreateInsetPanel(Transform parent, string objName, Vector2 inset, Color bgColor)
    {
        GameObject obj = new GameObject(objName);
        obj.transform.SetParent(parent, false);
        RectTransform rect = obj.AddComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = inset;
        rect.offsetMax = -inset;

        Image img = obj.AddComponent<Image>();
        img.color = bgColor;
        img.raycastTarget = false;
        return obj;
    }

    private TextMeshProUGUI CreateVintageTmp(
        Transform parent,
        string objName,
        string content,
        float maxFontSize,
        Color fillColor,
        Color outlineColor,
        float outlineWidth,
        FontStyles style)
    {
        GameObject obj = new GameObject(objName);
        obj.transform.SetParent(parent, false);
        RectTransform rect = obj.AddComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(20f, 4f);
        rect.offsetMax = new Vector2(-20f, -4f);

        TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
        if (customVintageFont != null) tmp.font = customVintageFont;
        tmp.text = content;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 24f;
        tmp.fontSizeMax = maxFontSize;
        tmp.fontStyle = style;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.color = fillColor;
        tmp.raycastTarget = false;

        if (outlineWidth > 0.01f && outlineColor.a > 0.01f)
        {
            Outline outline = obj.AddComponent<Outline>();
            outline.effectColor = outlineColor;
            outline.effectDistance = new Vector2(outlineWidth, -outlineWidth);
        }

        return tmp;
    }

    private IEnumerator PlayWarningSequence()
    {
        if (useCupheadStyleIntroUI && runtimeWarningRoot != null)
        {
            if (runtimeWarningMainTmp != null) runtimeWarningMainTmp.text = warningMainText;
            if (runtimeWarningSubTmp != null) runtimeWarningSubTmp.text = warningSubText;

            runtimeWarningRoot.SetActive(true);
            runtimeWarningRoot.transform.SetAsLastSibling();
            if (runtimeWarningGroup != null) runtimeWarningGroup.alpha = 1f;
        }
        else if (warningPanel != null)
        {
            warningPanel.SetActive(true);
            warningPanel.transform.SetAsLastSibling();
            if (warningCanvasGroup != null) warningCanvasGroup.alpha = 1f;
        }

        if (!warningSirenEvent.IsNull)
        {
            sirenInstance = RuntimeManager.CreateInstance(warningSirenEvent);
            sirenInstance.setVolume(GetBossAudioVolume());
            sirenInstance.start();
        }

        float elapsed = 0f;
        float popInTime = 0.2f;
        float exitTime = 0.18f;
        float celTimer = 0f;
        Vector2 celOffset = Vector2.zero;

        while (elapsed < warningDuration)
        {
            float dt = Time.deltaTime;
            elapsed += dt;

            if (sirenInstance.isValid())
            {
                sirenInstance.setVolume(GetBossAudioVolume());
            }

            if (useCupheadStyleIntroUI && runtimeWarningRoot != null)
            {
                AnimateVintageCardFrame(
                    elapsed,
                    warningDuration,
                    popInTime,
                    exitTime,
                    dt,
                    ref celTimer,
                    ref celOffset,
                    runtimeWarningGroup,
                    runtimeWarningBadgeRect,
                    runtimeWarningBorderFlash
                );
            }
            else if (warningCanvasGroup != null)
            {
                float pulse = Mathf.PingPong(elapsed * 7f, 1f);
                warningCanvasGroup.alpha = Mathf.Lerp(0.3f, 1f, pulse);
            }

            yield return null;
        }

        StopSiren();
        if (runtimeWarningRoot != null) runtimeWarningRoot.SetActive(false);
        if (warningCanvasGroup != null) warningCanvasGroup.alpha = 1f;
        if (warningPanel != null) warningPanel.SetActive(false);
    }

    private void AnimateVintageCardFrame(
        float elapsed,
        float totalDuration,
        float popInTime,
        float exitTime,
        float dt,
        ref float celTimer,
        ref Vector2 celOffset,
        CanvasGroup group,
        RectTransform cardRect,
        Image borderFlash)
    {
        celTimer += dt;
        if (celTimer >= (1f / 24f))
        {
            celTimer = 0f;
            celOffset = new Vector2(UnityEngine.Random.Range(-2f, 2f), UnityEngine.Random.Range(-1.5f, 1.5f));
        }

        float pulse = Mathf.PingPong(elapsed * 6.5f, 1f);
        if (borderFlash != null)
        {
            borderFlash.color = Color.Lerp(VintageCrimson, VintageGold, pulse);
        }

        if (cardRect != null && group != null)
        {
            float scale = 1f;
            float alpha = 1f;

            if (elapsed <= popInTime)
            {
                float t = elapsed / popInTime;
                float overshoot = 1f + Mathf.Sin(t * Mathf.PI) * 0.15f;
                scale = Mathf.Lerp(0.4f, 1f, 1f - Mathf.Pow(1f - t, 3f)) * overshoot;
                alpha = Mathf.Clamp01(t * 3f);
            }
            else if (elapsed >= totalDuration - exitTime)
            {
                float t = (elapsed - (totalDuration - exitTime)) / exitTime;
                scale = Mathf.Lerp(1f, 1.18f, t);
                alpha = 1f - t;
            }
            else
            {
                scale = 1f + Mathf.Sin(elapsed * 12f) * 0.025f;
            }

            cardRect.localScale = Vector3.one * scale;
            cardRect.anchoredPosition = new Vector2(0f, 15f) + celOffset;
            group.alpha = alpha;
        }
    }

    private void StopSiren()
    {
        if (sirenInstance.isValid())
        {
            sirenInstance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
            sirenInstance.release();
        }
    }

    private IEnumerator PlayRoarSequence()
    {
        if (GameFlowManager.Instance != null)
        {
            GameFlowManager.Instance.SetBGMVolumeMultiplier(0.25f);
        }

        EventInstance bossRoarInst = default;
        if (!roarEvent.IsNull && GetBossAudioVolume() > 0.001f)
        {
            bossRoarInst = RuntimeManager.CreateInstance(roarEvent);
            if (bossRoarInst.isValid())
            {
                bossRoarInst.setVolume(GetBossAudioVolume());
                bossRoarInst.start();
            }
        }

        if (bossAnimator != null && bossAnimator.enabled && HasAnimatorParameter("Roar"))
        {
            bossAnimator.SetTrigger("Roar");
        }

        RectTransform fallbackBannerRect = null;
        CanvasGroup fallbackBannerGroup = null;
        GameObject activeBannerObj = null;

        string subTitleWithParry = $"{bossThreatTitle} ({maxBossHP} PARRY)";

        if (useCupheadStyleIntroUI && runtimeBossBannerRoot != null)
        {
            if (runtimeBossNameTmp != null) runtimeBossNameTmp.text = bossDisplayName;
            if (runtimeBossSubTmp != null) runtimeBossSubTmp.text = subTitleWithParry;

            runtimeBossBannerRoot.SetActive(true);
            runtimeBossBannerRoot.transform.SetAsLastSibling();
            activeBannerObj = runtimeBossBannerRoot;
            if (runtimeBossBannerGroup != null) runtimeBossBannerGroup.alpha = 1f;
        }
        else if (bossIntroBanner != null)
        {
            if (bossNameText != null) bossNameText.text = bossDisplayName;
            if (bossSubtitleText != null) bossSubtitleText.text = subTitleWithParry;

            bossIntroBanner.SetActive(true);
            bossIntroBanner.transform.SetAsLastSibling();
            activeBannerObj = bossIntroBanner;
            fallbackBannerRect = bossIntroBanner.GetComponent<RectTransform>();
            fallbackBannerGroup = bossBannerCanvasGroup;
            if (fallbackBannerRect != null) fallbackBannerRect.localScale = Vector3.one * 1.6f;
            if (fallbackBannerGroup != null) fallbackBannerGroup.alpha = 0f;
        }

        Transform camTransform = Camera.main != null ? Camera.main.transform : null;
        Vector3 originalCamPos = camTransform != null ? camTransform.position : Vector3.zero;

        int wavesSpawned = 0;
        float waveInterval = 0.2f;
        float elapsed = 0f;
        float popInTime = 0.2f;
        float exitTime = 0.18f;
        float celTimer = 0f;
        Vector2 celOffset = Vector2.zero;

        while (elapsed < roarDuration)
        {
            float dt = Time.deltaTime;
            elapsed += dt;
            float progress = elapsed / roarDuration;

            if (wavesSpawned < shockwaveCount && elapsed >= wavesSpawned * waveInterval)
            {
                Vector3 mouthWorldPos = transform.TransformPoint(mouthOffset);
                RoarShockwave.Spawn(mouthWorldPos, shockwaveColor, 16f, 0.75f);
                wavesSpawned++;
            }

            if (camTransform != null)
            {
                float currentMag = roarShakeMagnitude * (1f - progress * 0.4f);
                float offsetX = UnityEngine.Random.Range(-1f, 1f) * currentMag;
                float offsetY = UnityEngine.Random.Range(-1f, 1f) * currentMag;
                camTransform.position = originalCamPos + new Vector3(offsetX, offsetY, 0f);
            }

            float roarCurve = Mathf.Sin(progress * Mathf.PI);
            transform.localScale = prefabBaseScale * (1f + 0.18f * roarCurve);
            transform.rotation = Quaternion.Euler(0f, 0f, -10f * roarCurve);

            if (useCupheadStyleIntroUI && runtimeBossBannerRoot != null)
            {
                AnimateVintageCardFrame(
                    elapsed,
                    roarDuration,
                    popInTime,
                    exitTime,
                    dt,
                    ref celTimer,
                    ref celOffset,
                    runtimeBossBannerGroup,
                    runtimeBossCardRect,
                    runtimeBossBorderFlash
                );
            }
            else if (activeBannerObj != null)
            {
                if (elapsed <= 0.18f)
                {
                    float slamT = elapsed / 0.18f;
                    if (fallbackBannerRect != null)
                        fallbackBannerRect.localScale = Vector3.Lerp(Vector3.one * 1.6f, Vector3.one, 1f - Mathf.Pow(1f - slamT, 3f));
                    if (fallbackBannerGroup != null)
                        fallbackBannerGroup.alpha = slamT;
                }
                else if (elapsed >= roarDuration - 0.22f)
                {
                    float fadeT = (roarDuration - elapsed) / 0.22f;
                    if (fallbackBannerGroup != null)
                        fallbackBannerGroup.alpha = Mathf.Clamp01(fadeT);
                }
            }

            yield return null;
        }

        if (bossRoarInst.isValid())
        {
            float waitSafety = 0f;
            while (waitSafety < 4.0f)
            {
                bossRoarInst.getPlaybackState(out PLAYBACK_STATE state);
                if (state == PLAYBACK_STATE.STOPPED) break;

                if (camTransform != null)
                {
                    float offsetX = UnityEngine.Random.Range(-1f, 1f) * (roarShakeMagnitude * 0.45f);
                    float offsetY = UnityEngine.Random.Range(-1f, 1f) * (roarShakeMagnitude * 0.45f);
                    camTransform.position = originalCamPos + new Vector3(offsetX, offsetY, 0f);
                }

                waitSafety += Time.deltaTime;
                yield return null;
            }
            bossRoarInst.release();
        }

        if (camTransform != null) camTransform.position = originalCamPos;
        transform.localScale = prefabBaseScale;
        transform.rotation = Quaternion.identity;

        if (activeBannerObj != null) activeBannerObj.SetActive(false);

        if (GameFlowManager.Instance != null)
        {
            GameFlowManager.Instance.SetBGMVolumeMultiplier(1f);
        }
    }

    private bool HasAnimatorParameter(string paramName)
    {
        if (bossAnimator == null) return false;
        foreach (AnimatorControllerParameter param in bossAnimator.parameters)
        {
            if (param.name == paramName) return true;
        }
        return false;
    }

    private bool RollSingleBulletParry()
    {
        if (parryChance <= 0f) return false;

        float waveProgress = enableEndlessBossScaling ? GetWaveProgressionRatio() : 0f;
        float effectiveParryChance = Mathf.Clamp(parryChance + (waveProgress * 0.18f), 0f, 0.85f);

        bool isParry = (consecutiveNonParry >= 2) || (UnityEngine.Random.value < effectiveParryChance);
        if (isParry) consecutiveNonParry = 0;
        else consecutiveNonParry++;
        return isParry;
    }

    private void FireSingleLaneBullet(bool isAirLane, float exactLaneY, float currentBulletSpeed)
    {
        PlayBossEvent(shootEvent);
        bool isParry = RollSingleBulletParry();
        SpawnSingleProjectile(isAirLane, exactLaneY, currentBulletSpeed, isParry);
    }

    private void FireDoubleLaneVolley(float airLaneY, float groundLaneY, float currentBulletSpeed)
    {
        PlayBossEvent(shootEvent);

        float waveProgress = enableEndlessBossScaling ? GetWaveProgressionRatio() : 0f;
        float effectiveDualParry = Mathf.Clamp(dualParryChance + (waveProgress * 0.2f), 0f, 0.85f);

        bool forceBothParry = doubleLaneAlwaysDualParry || ((parryChance > 0f) && (UnityEngine.Random.value < effectiveDualParry));
        bool airIsParry;
        bool groundIsParry;

        if (forceBothParry)
        {
            airIsParry = true;
            groundIsParry = true;
        }
        else
        {
            bool airGetsParry = UnityEngine.Random.value < 0.5f;
            airIsParry = airGetsParry;
            groundIsParry = !airGetsParry;
        }

        consecutiveNonParry = 0;

        SpawnSingleProjectile(true, airLaneY, currentBulletSpeed, airIsParry);
        SpawnSingleProjectile(false, groundLaneY, currentBulletSpeed, groundIsParry);
    }

    private void SpawnSingleProjectile(bool isAirLane, float exactLaneY, float currentBulletSpeed, bool isParry)
    {
        Vector3 spawnPos = transform.TransformPoint(mouthOffset);
        spawnPos.y = exactLaneY;

        GameObject bulletObj;
        if (bossBulletPrefab != null)
        {
            bulletObj = Instantiate(bossBulletPrefab, spawnPos, Quaternion.identity);
        }
        else
        {
            bulletObj = new GameObject("BossBullet");
            bulletObj.transform.position = spawnPos;
            bulletObj.AddComponent<SpriteRenderer>();
        }

        BossProjectile projectile = bulletObj.GetComponent<BossProjectile>();
        if (projectile == null)
        {
            projectile = bulletObj.AddComponent<BossProjectile>();
        }

        KeyCode keyToUse = isAirLane ? airParryKey : groundParryKey;
        Sprite chosenSprite = isParry ? parryBulletSprite : normalBulletSprite;

        projectile.Initialize(
            currentBulletSpeed,
            isParry,
            chosenSprite,
            playerTransform,
            transform,
            this,
            keyToUse,
            parryEvent,
            isAirLane
        );

        ScaleBossBullet(bulletObj, isParry);
    }

    public void ScaleBossBullet(GameObject bulletObj, bool isParry = false)
    {
        if (bulletObj == null) return;

        SpriteRenderer sr = bulletObj.GetComponentInChildren<SpriteRenderer>();
        float safeMultiplier = Mathf.Max(0.05f, bulletScaleMultiplier);

        if (normalizeBulletWorldSize && sr != null && sr.sprite != null)
        {
            Vector2 spriteWorldSize = sr.sprite.bounds.size;
            float maxDimension = Mathf.Max(spriteWorldSize.x, spriteWorldSize.y);

            if (maxDimension > 0.001f)
            {
                float normalizedScale = (targetBulletWorldSize / maxDimension) * safeMultiplier;
                if (isParry) normalizedScale *= 1.12f;
                bulletObj.transform.localScale = Vector3.one * normalizedScale;
                return;
            }
        }

        bulletObj.transform.localScale *= safeMultiplier;
    }

    public void TakeBossDamage(int damage)
    {
        if (!isFighting) return;

        currentBossHP = Mathf.Max(0, currentBossHP - damage);
        UpdateBossUI();

        PlayBossEvent(bossHitEvent);

        if (currentBossHP <= 0)
        {
            isFighting = false;
            isInMeleeRush = false;
            isHitstopActive = false;
            if (ActiveMeleeBoss == this) ActiveMeleeBoss = null;
            CleanupActiveMeleeIndicator();
            StopAllCoroutines();

            if (Time.timeScale > 0f && Time.timeScale < 1f)
            {
                Time.timeScale = 1f;
            }

            if (bossSprite != null) bossSprite.color = originalColor;
            PrepareBossForKnockoutState();

            TriggerKnockoutSequence();
            return;
        }

        if (bossSprite != null)
        {
            StartCoroutine(FlashBossHit());
        }
    }

    private void TriggerKnockoutSequence()
    {
        if (CupheadKnockoutEffect.HoldBossForKnockout(this, () =>
        {
            this.enabled = true;
            if (Time.timeScale > 0f && Time.timeScale < 1f) Time.timeScale = 1f;
            if (bossAnimator != null && bossAnimator.enabled) bossAnimator.speed = 1f;
            if (bossSprite != null) bossSprite.color = originalColor;
            StartCoroutine(DefeatBossRoutine());
        }))
        {
            return;
        }

        if (Time.timeScale > 0f && Time.timeScale < 1f) Time.timeScale = 1f;
        StartCoroutine(DefeatBossRoutine());
    }

    private void PrepareBossForKnockoutState()
    {
        CleanupActiveMeleeIndicator();

        BossProjectile[] remainingBullets = FindObjectsByType<BossProjectile>(FindObjectsSortMode.None);
        foreach (var b in remainingBullets)
        {
            if (b != null) Destroy(b.gameObject);
        }

        if (bossHpContainer != null) bossHpContainer.SetActive(false);

        if (GameFlowManager.Instance != null)
        {
            GameFlowManager.Instance.StopBGMImmediate();
        }
    }

    public void TriggerParryHitstop()
    {
        if (!isFighting || currentBossHP <= 0) return;
        if (isHitstopActive) return;
        StartCoroutine(HitstopCoroutine());
    }

    private IEnumerator HitstopCoroutine()
    {
        isHitstopActive = true;
        Time.timeScale = 0.05f;
        yield return new WaitForSecondsRealtime(0.06f);
        if (Time.timeScale > 0f)
        {
            Time.timeScale = 1f;
        }
        isHitstopActive = false;
    }

    private IEnumerator FlashBossHit()
    {
        bossSprite.color = Color.red;
        yield return new WaitForSeconds(0.12f);
        if (bossSprite != null) bossSprite.color = isPhase2Active ? phase2EnrageTint : originalColor;
    }

    private EventReference ResolveEffectiveDefeatEvent()
    {
        if (activeStageBossData != null && !activeStageBossData.customDefeatEvent.IsNull)
        {
            return activeStageBossData.customDefeatEvent;
        }

        if (!bossDefeatEvent.IsNull)
        {
            return bossDefeatEvent;
        }

        Spawner spawner = Spawner.Instance != null ? Spawner.Instance : FindFirstObjectByType<Spawner>(FindObjectsInactive.Include);
        if (spawner != null && spawner.bossPrefabs != null)
        {
            for (int i = 0; i < spawner.bossPrefabs.Count; i++)
            {
                BossController bc = spawner.bossPrefabs[i];
                if (bc != null && !bc.bossDefeatEvent.IsNull)
                {
                    return bc.bossDefeatEvent;
                }
            }
        }

        if (!roarEvent.IsNull)
        {
            Debug.LogWarning($"[BossController] Boss '{bossDisplayName}' chưa gán 'Boss Defeat Event' trong Prefab hoặc BossData! Đang dùng tạm Roar Event.");
            return roarEvent;
        }

        Debug.LogWarning($"[BossController] Boss '{bossDisplayName}' bị thiếu 'Boss Defeat Event' (chưa gán âm thanh FMOD Defeat).");
        return default;
    }

    private IEnumerator DefeatBossRoutine()
    {
        isHitstopActive = false;
        if (Time.timeScale > 0f && Time.timeScale < 1f)
        {
            Time.timeScale = 1f;
        }

        PrepareBossForKnockoutState();

        EventReference effectiveDefeatRef = ResolveEffectiveDefeatEvent();
        EventInstance defeatInst = default;
        float defeatVol = GetBossAudioVolume();

        if (!effectiveDefeatRef.IsNull && defeatVol > 0.001f)
        {
            defeatInst = RuntimeManager.CreateInstance(effectiveDefeatRef);
            if (defeatInst.isValid())
            {
                defeatInst.setVolume(defeatVol);
                defeatInst.start();
            }
            else
            {
                RuntimeManager.PlayOneShot(effectiveDefeatRef, transform.position);
            }
        }

        Transform camTransform = Camera.main != null ? Camera.main.transform : null;
        Vector3 originalCamPos = camTransform != null ? camTransform.position : Vector3.zero;
        Vector3 baseBossPos = transform.position;

        int bursts = Mathf.Clamp(deathExplosionBursts, 3, 9);
        float intervalBetweenBursts = 0.16f;

        for (int i = 0; i < bursts; i++)
        {
            bool isFinalBlast = (i == bursts - 1);
            Vector2 randomOffset = isFinalBlast
                ? Vector2.zero
                : new Vector2(UnityEngine.Random.Range(-1.1f, 1.1f), UnityEngine.Random.Range(-1.1f, 1.1f));

            Vector3 blastPos = baseBossPos + (Vector3)randomOffset;
            SpawnExplosionBurstOnBoss(blastPos, isFinalBlast ? 2.6f : 1.45f);

            if (bossSprite != null)
            {
                bossSprite.color = (i % 2 == 0) ? Color.white : new Color(1f, 0.3f, 0.15f, 1f);
            }

            float subElapsed = 0f;
            while (subElapsed < intervalBetweenBursts)
            {
                float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                subElapsed += dt;
                transform.position = baseBossPos + new Vector3(UnityEngine.Random.Range(-0.18f, 0.18f), UnityEngine.Random.Range(-0.18f, 0.18f), 0f);

                if (camTransform != null)
                {
                    float mag = isFinalBlast ? deathShakeMagnitude : deathShakeMagnitude * 0.55f;
                    camTransform.position = originalCamPos + new Vector3(UnityEngine.Random.Range(-1f, 1f) * mag, UnityEngine.Random.Range(-1f, 1f) * mag, 0f);
                }
                yield return null;
            }
        }

        if (camTransform != null) camTransform.position = originalCamPos;
        transform.position = baseBossPos;
        if (bossSprite != null) bossSprite.enabled = false;

        if (defeatInst.isValid())
        {
            float maxWait = 2.5f;
            float waited = 0f;
            while (waited < maxWait)
            {
                defeatInst.getPlaybackState(out PLAYBACK_STATE state);
                if (state == PLAYBACK_STATE.STOPPED) break;

                waited += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                yield return null;
            }
            defeatInst.release();
        }

        if (isStageBossEncounter && LevelSessionState.IsStageMode)
        {
            LevelSessionState.MarkCurrentStageCleared();

            if (resultPanelDelay > 0f)
            {
                yield return new WaitForSecondsRealtime(resultPanelDelay);
            }

            ShowStageResultLikeLostPanel();
            Destroy(gameObject);
            yield break;
        }

        if (GameFlowManager.Instance != null)
        {
            GameFlowManager.Instance.RestoreCommonBGM();
        }

        if (EndlessStageBossPool.Instance != null)
        {
            EndlessStageBossPool.Instance.RestoreInitialEndlessBackground();
        }

        if (spawner != null)
        {
            spawner.OnBossDefeated();
        }

        Destroy(gameObject);
    }

    private void ShowStageResultLikeLostPanel()
    {
        if (GameFlowManager.Instance != null)
        {
            BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            Type gfmType = GameFlowManager.Instance.GetType();
            string[] winMethods = { "TriggerWin", "ShowStageResult", "ShowVictoryResult", "OnStageVictory" };

            foreach (string mName in winMethods)
            {
                MethodInfo m = gfmType.GetMethod(mName, flags);
                if (m != null && m.GetParameters().Length == 0)
                {
                    m.Invoke(GameFlowManager.Instance, null);
                    return;
                }
            }
        }

        if (mainHudCanvas == null)
            mainHudCanvas = ResolveMainHudCanvas();

        if (mainHudCanvas != null)
        {
            Transform lostPanelTf = FindChildCaseInsensitive(mainHudCanvas.transform, "GameOverPanel");
            if (lostPanelTf != null)
            {
                GameObject resultPanel = Instantiate(lostPanelTf.gameObject, lostPanelTf.parent);
                resultPanel.name = "StageResultPanel";
                resultPanel.SetActive(true);
                resultPanel.transform.SetAsLastSibling();

                string stageLabel = (activeStageBossData != null && !string.IsNullOrEmpty(activeStageBossData.levelTitle))
                    ? activeStageBossData.levelTitle.ToUpperInvariant()
                    : bossDisplayName;

                TextMeshProUGUI[] tmps = resultPanel.GetComponentsInChildren<TextMeshProUGUI>(true);
                foreach (TextMeshProUGUI t in tmps)
                {
                    if (t == null) continue;
                    string upper = t.text.ToUpperInvariant();
                    if (upper.Contains("GAME OVER") || upper.Contains("YOU DIED") || upper.Contains("LOSE") || upper.Contains("LOST") || upper.Contains("THUA"))
                    {
                        t.text = $"{stageClearTitle}\n<size=65%>{stageLabel}</size>";
                    }
                }

                Time.timeScale = 0f;
            }
        }
    }

    private void SpawnExplosionBurstOnBoss(Vector3 worldPos, float scaleMultiplier)
    {
        if (deathExplosionPrefab != null)
        {
            GameObject customFx = Instantiate(deathExplosionPrefab, worldPos, Quaternion.identity);
            customFx.transform.localScale *= scaleMultiplier;
            Destroy(customFx, 2f);
        }

        RoarShockwave.Spawn(worldPos, new Color(1f, 0.65f, 0.15f, 0.95f), 11f * scaleMultiplier, 0.45f);

        GameObject burstObj = new GameObject("BossExplosionBurst");
        burstObj.transform.position = worldPos;
        BossExplosionBurstFX fx = burstObj.AddComponent<BossExplosionBurstFX>();
        fx.Play(scaleMultiplier);
    }

    private void UpdateBossUI()
    {
        if (bossHpSlider != null)
        {
            bossHpSlider.maxValue = maxBossHP;
            bossHpSlider.value = currentBossHP;
        }
        if (bossHpText != null)
        {
            string prefix = isStageBossEncounter && LevelSessionState.CurrentStageData != null
                ? LevelSessionState.CurrentStageData.levelTitle
                : $"BOSS #{currentWaveStep + 1}";
            bossHpText.text = $"{prefix} | PARRY: {currentBossHP}/{maxBossHP}";
        }
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.TransformPoint(mouthOffset), 0.25f);
    }

    void OnDestroy()
    {
        if (ActiveMeleeBoss == this) ActiveMeleeBoss = null;
        CleanupActiveMeleeIndicator();
        StopSiren();
        if (runtimeWarningRoot != null) Destroy(runtimeWarningRoot);
        if (runtimeBossBannerRoot != null) Destroy(runtimeBossBannerRoot);
    }
}

/// <summary>
/// Vòng tròn thu nhỏ báo nhịp đòn cận chiến của Boss ngay trên HitZone (kiểu Muse Dash)
/// </summary>
public class BossMeleeTelegraphIndicator : MonoBehaviour
{
    private static Sprite cachedRingSprite;
    private static Sprite cachedCoreSprite;

    private Transform shrinkingRing;
    private SpriteRenderer shrinkingSr;
    private SpriteRenderer targetSr;
    private LineRenderer slashLine;

    public static BossMeleeTelegraphIndicator Spawn(Vector3 zonePos, Vector3 bossPos, bool isAirLane, float leadDuration)
    {
        GameObject obj = new GameObject("BossMeleeTelegraph");
        obj.transform.position = new Vector3(zonePos.x, zonePos.y, 0f);
        BossMeleeTelegraphIndicator indicator = obj.AddComponent<BossMeleeTelegraphIndicator>();
        indicator.Init(zonePos, bossPos, isAirLane);
        return indicator;
    }

    private void Init(Vector3 zonePos, Vector3 bossPos, bool isAirLane)
    {
        Color laneBaseColor = isAirLane
            ? new Color(1f, 0.35f, 0.85f, 0.9f)
            : new Color(1f, 0.65f, 0.15f, 0.9f);

        GameObject targetObj = new GameObject("TargetBeatRing");
        targetObj.transform.SetParent(transform, false);
        targetObj.transform.localScale = Vector3.one * 1.15f;
        targetSr = targetObj.AddComponent<SpriteRenderer>();
        targetSr.sprite = GetRingSprite();
        targetSr.color = new Color(laneBaseColor.r, laneBaseColor.g, laneBaseColor.b, 0.55f);
        targetSr.sortingOrder = 30;

        GameObject shrinkObj = new GameObject("ShrinkingBeatRing");
        shrinkObj.transform.SetParent(transform, false);
        shrinkObj.transform.localScale = Vector3.one * 2.75f;
        shrinkingRing = shrinkObj.transform;
        shrinkingSr = shrinkObj.AddComponent<SpriteRenderer>();
        shrinkingSr.sprite = GetRingSprite();
        shrinkingSr.color = laneBaseColor;
        shrinkingSr.sortingOrder = 31;

        GameObject dotObj = new GameObject("CenterDot");
        dotObj.transform.SetParent(transform, false);
        dotObj.transform.localScale = Vector3.one * 0.38f;
        SpriteRenderer dotSr = dotObj.AddComponent<SpriteRenderer>();
        dotSr.sprite = GetCoreSprite();
        dotSr.color = new Color(1f, 0.92f, 0.35f, 0.95f);
        dotSr.sortingOrder = 32;

        slashLine = gameObject.AddComponent<LineRenderer>();
        slashLine.positionCount = 2;
        slashLine.startWidth = 0.08f;
        slashLine.endWidth = 0.16f;
        slashLine.useWorldSpace = true;
        slashLine.sortingOrder = 29;
        slashLine.material = new Material(Shader.Find("Sprites/Default"));
        slashLine.startColor = new Color(1f, 0.25f, 0.25f, 0.25f);
        slashLine.endColor = new Color(1f, 0.85f, 0.2f, 0.85f);
        slashLine.SetPosition(0, bossPos);
        slashLine.SetPosition(1, zonePos);
    }

    public void UpdateTelegraph(float currentTime, float strikeTime, float leadDuration, Vector3 currentBossPos)
    {
        float remaining = strikeTime - currentTime;
        float progress = 1f - Mathf.Clamp01(remaining / Mathf.Max(0.05f, leadDuration));

        if (shrinkingRing != null)
        {
            float scale = remaining >= 0f
                ? Mathf.Lerp(2.75f, 1.15f, progress)
                : Mathf.Lerp(1.15f, 0.75f, Mathf.Clamp01(-remaining / 0.18f));
            shrinkingRing.localScale = Vector3.one * scale;
        }

        if (shrinkingSr != null)
        {
            if (Mathf.Abs(remaining) <= 0.13f)
            {
                shrinkingSr.color = new Color(1f, 0.9f, 0.15f, 1f);
            }
        }

        if (slashLine != null)
        {
            slashLine.SetPosition(0, currentBossPos);
            slashLine.SetPosition(1, transform.position);
        }
    }

    private static Sprite GetRingSprite()
    {
        if (cachedRingSprite != null) return cachedRingSprite;

        int size = 128;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float center = size * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dist = Vector2.Distance(new Vector2(x, y), new Vector2(center, center)) / center;
                float ringAlpha = Mathf.Clamp01(1f - Mathf.Abs(dist - 0.86f) / 0.12f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, ringAlpha));
            }
        }
        tex.Apply();
        cachedRingSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 64f);
        return cachedRingSprite;
    }

    private static Sprite GetCoreSprite()
    {
        if (cachedCoreSprite != null) return cachedCoreSprite;

        int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float center = size * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dist = Vector2.Distance(new Vector2(x, y), new Vector2(center, center)) / center;
                float alpha = Mathf.Clamp01(1f - dist);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }
        tex.Apply();
        cachedCoreSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 64f);
        return cachedCoreSprite;
    }
}

public class BossExplosionBurstFX : MonoBehaviour
{
    private static Sprite cachedCircleSprite;

    private static Sprite GetCircleSprite()
    {
        if (cachedCircleSprite != null) return cachedCircleSprite;

        int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float center = size * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dist = Vector2.Distance(new Vector2(x, y), new Vector2(center, center)) / center;
                float alpha = Mathf.Clamp01(1f - Mathf.Pow(dist, 2.2f));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }
        tex.Apply();
        cachedCircleSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 32f);
        return cachedCircleSprite;
    }

    public void Play(float scaleMultiplier)
    {
        StartCoroutine(AnimateBurst(scaleMultiplier));
    }

    private IEnumerator AnimateBurst(float scaleMultiplier)
    {
        Sprite circle = GetCircleSprite();

        SpriteRenderer outerSr = gameObject.AddComponent<SpriteRenderer>();
        outerSr.sprite = circle;
        outerSr.sortingOrder = 25;

        GameObject coreObj = new GameObject("Core");
        coreObj.transform.SetParent(transform, false);
        SpriteRenderer coreSr = coreObj.AddComponent<SpriteRenderer>();
        coreSr.sprite = circle;
        coreSr.sortingOrder = 26;

        float duration = 0.42f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float t = elapsed / duration;

            float outerScale = Mathf.Lerp(0.3f, 2.4f, Mathf.Sin(t * Mathf.PI * 0.5f)) * scaleMultiplier;
            transform.localScale = Vector3.one * outerScale;

            float coreScale = Mathf.Lerp(0.25f, 1.35f, t);
            coreObj.transform.localScale = Vector3.one * coreScale;

            outerSr.color = Color.Lerp(new Color(1f, 0.55f, 0.1f, 0.95f), new Color(0.85f, 0.12f, 0.05f, 0f), t);
            coreSr.color = Color.Lerp(new Color(1f, 1f, 0.85f, 1f), new Color(1f, 0.75f, 0.1f, 0f), t);

            yield return null;
        }

        Destroy(gameObject);
    }
}
