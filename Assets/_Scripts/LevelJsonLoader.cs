using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

[Serializable]
public class BossJsonConfig
{
    public string bossName;
    public string threatTitle;
    public string bossSpriteName;
    public float[] spriteScale;
    public float[] mouthOffset;
    public float[] shockwaveColor;
    public int maxHP;
    public float fireInterval;
    public float bulletSpeed;
    public float parryChance;
    public string normalBulletSpriteName;
    public string parryBulletSpriteName;
    public string roarEventPath;
}

[Serializable]
public class LevelJsonConfig
{
    public int levelIndex;
    public string levelTitle;
    public string backgroundName;
    public string bgmEventPath;
    public float enemySpawnInterval;
    public float timeBeforeBoss;
    public BossJsonConfig boss;
}

[Serializable]
public class LevelCollectionWrapper
{
    public List<LevelJsonConfig> levels;
}

public static class LevelJsonLoader
{
    public static List<LevelJsonConfig> LoadFromStreamingAssets(string fileName = "levels_config.json")
    {
        string fullPath = Path.Combine(Application.streamingAssetsPath, fileName);
        if (!File.Exists(fullPath))
        {
            Debug.LogError($"Không tìm thấy file cấu hình tại: {fullPath}");
            return new List<LevelJsonConfig>();
        }

        string jsonContent = File.ReadAllText(fullPath);
        LevelCollectionWrapper wrapper = JsonUtility.FromJson<LevelCollectionWrapper>(jsonContent);
        return wrapper != null && wrapper.levels != null ? wrapper.levels : new List<LevelJsonConfig>();
    }
}