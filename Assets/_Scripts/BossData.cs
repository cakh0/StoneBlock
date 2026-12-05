using UnityEngine;
using FMODUnity;

[CreateAssetMenu(fileName = "Level_01_Boss", menuName = "EatItBeatIt/Level & Boss Data")]
public class BossData : ScriptableObject
{
    [Header("1. Thiết lập Màn chơi (Level Environment)")]
    public string levelTitle = "STAGE 1: CANDYLAND";
    public Sprite levelBackground;             // Hình nền riêng của Level này
    public EventReference levelBgmEvent;       // Nhạc nền FMOD riêng của Level này
    public float enemySpawnInterval = 1.1f;    // Tốc độ sinh quái thường ở Level này
    public float timeBeforeBoss = 25f;         // Thời gian đánh quái trước khi Boss màn này ra

    [Header("2. Nhận diện & Ngoại hình Boss của Level")]
    public string bossName = "KING PIGZILLA";
    public string threatTitle = "THREAT LEVEL: KAIJU";
    public Sprite bossSprite;
    public Vector3 spriteScale = new Vector3(2.3f, 2.5f, 1f);
    public Vector2 mouthOffset = new Vector2(-0.9f, 0.35f);
    public Color shockwaveColor = new Color(1f, 0.88f, 0.35f, 0.95f);

    [Header("3. Chỉ số chiến đấu của Boss")]
    public int maxHP = 6;
    public float fireInterval = 1.25f;
    public float bulletSpeed = 9.5f;
    [Range(0.1f, 0.8f)] public float parryChance = 0.35f;

    [Header("4. Đạn & Tiếng gầm riêng của Boss")]
    public Sprite normalBulletSprite;
    public Sprite parryBulletSprite;
    public EventReference customRoarEvent;
}