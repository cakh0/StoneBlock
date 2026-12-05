using System.Collections.Generic;
using UnityEngine;
using TMPro;

public class Spawner : MonoBehaviour
{
    public static Spawner Instance { get; private set; }

    [Header("Danh sách Prefab Boss (Kéo các Prefab Boss vào đây)")]
    public List<BossController> bossPrefabs = new List<BossController>();
    public bool randomBossSelection = true;
    public bool avoidSameBossTwice = true;

    [Header("Tham chiếu Prefab Creeps & Vị trí Spawn")]
    public GameObject normalEnemyPrefab;
    public GameObject holdEnemyPrefab;
    public Transform groundSpawnPoint;
    public Transform airSpawnPoint;

    [Header("Cài đặt Spawn Creeps (Endless)")]
    public bool useAutoGenerate = true;
    [Range(0f, 1f)] public float holdNoteChance = 0.25f;
    [Range(0f, 0.6f)] public float doubleLaneChance = 0.28f;

    [Header("Tăng tốc độ di chuyển của quái (Endless Scaling)")]
    public bool enableEndlessSpeedScaling = true;
    [Tooltip("Mức tăng hệ số tốc độ mỗi giây (VD: 0.012 = sau 50 giây quái nhanh hơn +60%)")]
    public float speedIncreasePerSecond = 0.012f;
    [Tooltip("Mức cộng thêm hệ số tốc độ mỗi khi hạ xong 1 Boss sang Wave mới")]
    public float speedIncreasePerWave = 0.12f;
    [Tooltip("Giới hạn trần hệ số tốc độ tối đa (VD: 2.3 = nhanh tối đa gấp 2.3 lần gốc)")]
    public float maxSpeedMultiplier = 2.3f;
    [Tooltip("Tích chọn để cả quái đang chạy trên màn hình cũng tăng tốc tức thì")]
    public bool updateActiveEnemiesRealtime = true;
    [Tooltip("Hiển thị thêm chỉ số tốc độ (SPD x1.25) lên thanh thông báo Wave")]
    public bool showSpeedOnWaveUI = true;

    [Header("Cân bằng nhịp độ & Số Creeps gọi Boss")]
    public float startDelay = 0.8f;
    public float initialSpawnInterval = 0.62f;
    public float minSpawnInterval = 0.26f;
    public float spawnAccelerationPerWave = 0.08f;
    public float holdNoteExtraDelay = 0.35f;
    public int enemiesToBoss = 15;
    public int extraEnemiesPerWave = 4;
    public int healOnBossDefeat = 1;

    [Header("UI Hiển thị tiến độ Wave")]
    public TextMeshProUGUI levelText;

    public float CurrentEnemySpeedMultiplier { get; private set; } = 1f;

    private int currentWaveIndex = 0;
    private int lastBossPrefabIndex = -1;
    private float currentBaseInterval;
    private int currentEnemiesRequired;
    private int enemiesKilledCount = 0;
    private float spawnTimer;
    private float activeEndlessTime = 0f;
    private float lastUiSpeedDisplayed = 1f;
    private bool isSpawning = false;
    private bool isBossWaveActive = false;

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        if (groundSpawnPoint == null)
        {
            GameObject gObj = GameObject.Find("Ground_Spawn");
            if (gObj != null) groundSpawnPoint = gObj.transform;
        }
        if (airSpawnPoint == null)
        {
            GameObject aObj = GameObject.Find("Air_Spawn");
            if (aObj != null) airSpawnPoint = aObj.transform;
        }

        currentWaveIndex = 0;
        lastBossPrefabIndex = -1;
        activeEndlessTime = 0f;
        CurrentEnemySpeedMultiplier = 1f;
        lastUiSpeedDisplayed = 1f;
        spawnTimer = startDelay;
        isSpawning = true;
        isBossWaveActive = false;

        PrepareNextWave(currentWaveIndex);
    }

    void Update()
    {
        if (!isSpawning || !useAutoGenerate) return;
        if (GameFlowManager.Instance != null && !GameFlowManager.Instance.isPlaying) return;
        if (isBossWaveActive) return;

        activeEndlessTime += Time.deltaTime;
        UpdateEndlessSpeedScaling();

        spawnTimer -= Time.deltaTime;
        if (spawnTimer <= 0f)
        {
            SpawnRandomWave();
            // Tự rút ngắn nhẹ khoảng cách sinh quái khi tốc độ tăng cao để giữ nhịp đều
            float intervalScale = Mathf.Lerp(1f, 0.72f, Mathf.InverseLerp(1f, maxSpeedMultiplier, CurrentEnemySpeedMultiplier));
            spawnTimer = currentBaseInterval * intervalScale * Random.Range(0.82f, 1.08f);
        }
    }

    private void UpdateEndlessSpeedScaling()
    {
        if (!enableEndlessSpeedScaling)
        {
            CurrentEnemySpeedMultiplier = 1f;
            return;
        }

        float timeBonus = activeEndlessTime * speedIncreasePerSecond;
        float waveBonus = currentWaveIndex * speedIncreasePerWave;
        CurrentEnemySpeedMultiplier = Mathf.Clamp(1f + timeBonus + waveBonus, 1f, maxSpeedMultiplier);

        if (showSpeedOnWaveUI && Mathf.Abs(CurrentEnemySpeedMultiplier - lastUiSpeedDisplayed) >= 0.05f)
        {
            lastUiSpeedDisplayed = CurrentEnemySpeedMultiplier;
            UpdateWaveUI();
        }
    }

    private void PrepareNextWave(int waveIdx)
    {
        enemiesKilledCount = 0;
        currentEnemiesRequired = enemiesToBoss + (waveIdx * extraEnemiesPerWave);
        currentBaseInterval = Mathf.Max(minSpawnInterval, initialSpawnInterval - (waveIdx * spawnAccelerationPerWave));
        UpdateEndlessSpeedScaling();
        UpdateWaveUI();
    }

    public void RegisterEnemyKill()
    {
        if (isBossWaveActive) return;

        enemiesKilledCount++;
        UpdateWaveUI();

        if (enemiesKilledCount >= currentEnemiesRequired)
        {
            SpawnRandomBoss();
        }
    }

    private void SpawnRandomBoss()
    {
        if (bossPrefabs == null || bossPrefabs.Count == 0)
        {
            Debug.LogWarning("Chưa kéo Prefab Boss nào vào danh sách Boss Prefabs trên GameManager!");
            return;
        }

        isBossWaveActive = true;
        if (levelText != null)
        {
            levelText.text = $"WAVE {currentWaveIndex + 1} - BOSS FIGHT!";
        }

        int chosenIndex = 0;
        if (bossPrefabs.Count > 1)
        {
            if (randomBossSelection)
            {
                chosenIndex = Random.Range(0, bossPrefabs.Count);
                if (avoidSameBossTwice && chosenIndex == lastBossPrefabIndex)
                {
                    chosenIndex = (chosenIndex + Random.Range(1, bossPrefabs.Count)) % bossPrefabs.Count;
                }
            }
            else
            {
                chosenIndex = currentWaveIndex % bossPrefabs.Count;
            }
        }

        lastBossPrefabIndex = chosenIndex;
        BossController selectedPrefab = bossPrefabs[chosenIndex];

        if (selectedPrefab != null)
        {
            BossController activeBoss = Instantiate(selectedPrefab, new Vector3(13.5f, 0f, 0f), Quaternion.identity);
            activeBoss.spawner = this;
            activeBoss.StartBossFight(currentWaveIndex);
        }
    }

    private void UpdateWaveUI()
    {
        if (levelText == null) return;

        if (showSpeedOnWaveUI && enableEndlessSpeedScaling)
        {
            levelText.text = $"WAVE {currentWaveIndex + 1} | CREEPS: {enemiesKilledCount}/{currentEnemiesRequired} | SPD x{CurrentEnemySpeedMultiplier:F2}";
        }
        else
        {
            levelText.text = $"WAVE {currentWaveIndex + 1} | CREEPS: {enemiesKilledCount}/{currentEnemiesRequired}";
        }
    }

    private void SpawnRandomWave()
    {
        if (normalEnemyPrefab == null) return;

        if (Random.value < doubleLaneChance)
        {
            SpawnAtLane(groundSpawnPoint, false);
            SpawnAtLane(airSpawnPoint, false);
            return;
        }

        Transform chosenLane = (Random.value < 0.5f) ? groundSpawnPoint : airSpawnPoint;
        bool spawnHold = (holdEnemyPrefab != null) && (Random.value < holdNoteChance);

        SpawnAtLane(chosenLane, spawnHold);

        if (spawnHold)
        {
            spawnTimer += holdNoteExtraDelay;
        }
    }

    private void SpawnAtLane(Transform spawnPoint, bool isHold)
    {
        if (spawnPoint == null) return;

        GameObject prefabToSpawn = (isHold && holdEnemyPrefab != null) ? holdEnemyPrefab : normalEnemyPrefab;
        if (prefabToSpawn == null) return;

        GameObject enemyObj = Instantiate(prefabToSpawn, spawnPoint.position, Quaternion.identity);
        EnemyMovement movement = enemyObj.GetComponent<EnemyMovement>();
        if (movement != null)
        {
            movement.ApplySpeedMultiplier(CurrentEnemySpeedMultiplier, updateActiveEnemiesRealtime);
        }
    }

    public void OnBossDefeated()
    {
        isBossWaveActive = false;
        spawnTimer = 1.0f;

        if (healOnBossDefeat > 0 && PlayerHealth.Instance != null)
        {
            PlayerHealth.Instance.Heal(healOnBossDefeat);
        }

        currentWaveIndex++;
        PrepareNextWave(currentWaveIndex);
    }

    public void StopSpawning()
    {
        isSpawning = false;
    }
}