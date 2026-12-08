using System.Collections.Generic;
using UnityEngine;

public class EndlessBackgroundScroller : MonoBehaviour
{
    [Tooltip("Tốc độ cuộn nền sang trái")]
    public float scrollSpeed = 4.0f;

    [Header("Tự động Scale, Căn giữa & Nhân bản đủ tấm")]
    public bool autoFitCameraHeight = true;
    public bool alignCenterYWithCamera = true;
    public float verticalOffset = 0f;
    [Tooltip("Tự động nhân bản đủ 4 tấm nền để phủ kín mọi màn hình siêu rộng và giữ khớp lật đối xứng")]
    public bool autoEnsureFourTiles = true;

    private Transform[] tiles;
    private SpriteRenderer[] tileRenderers;
    private float baseSpriteWidth;
    private float baseSpriteHeight;
    private float scaledTileWidth;
    private Camera mainCam;
    private float lastCamHeight = -1f;

    void Start()
    {
        mainCam = Camera.main;
        InitAndExpandTiles();
        FitAndArrangeTiles(true);
    }

    private void InitAndExpandTiles()
    {
        int initialCount = transform.childCount;
        if (initialCount == 0) return;

        List<Transform> tileList = new List<Transform>();
        for (int i = 0; i < initialCount; i++)
        {
            tileList.Add(transform.GetChild(i));
        }

        // Tự động nhân bản từ cặp gốc (BG, BG (2)) thành 4 tấm để luôn đủ chiều rộng và giữ đúng chu kỳ lật đối xứng
        if (autoEnsureFourTiles && tileList.Count < 4)
        {
            int sourceCount = tileList.Count;
            int idx = 0;
            while (tileList.Count < 4)
            {
                Transform template = tileList[idx % sourceCount];
                GameObject clone = Instantiate(template.gameObject, transform);
                clone.name = $"BG_AutoTile_{tileList.Count}";
                tileList.Add(clone.transform);
                idx++;
            }
        }

        tiles = tileList.ToArray();
        tileRenderers = new SpriteRenderer[tiles.Length];

        for (int i = 0; i < tiles.Length; i++)
        {
            tileRenderers[i] = tiles[i].GetComponentInChildren<SpriteRenderer>();
        }

        if (tileRenderers[0] != null && tileRenderers[0].sprite != null)
        {
            baseSpriteWidth = tileRenderers[0].sprite.bounds.size.x;
            baseSpriteHeight = tileRenderers[0].sprite.bounds.size.y;
        }
    }

    private void FitAndArrangeTiles(bool resetHorizontalChain)
    {
        if (tiles == null || tiles.Length == 0 || baseSpriteWidth <= 0f || baseSpriteHeight <= 0f) return;
        if (mainCam == null) mainCam = Camera.main;

        float camHeight = mainCam != null ? mainCam.orthographicSize * 2f : 10f;
        float camWidth = mainCam != null ? camHeight * mainCam.aspect : 17.78f;
        float camCenterX = mainCam != null ? mainCam.transform.position.x : 0f;
        float camCenterY = mainCam != null ? mainCam.transform.position.y : 0f;

        lastCamHeight = camHeight;

        float scaleFactor = autoFitCameraHeight ? (camHeight / baseSpriteHeight) : Mathf.Abs(tiles[0].localScale.y);
        if (scaleFactor <= 0.001f) scaleFactor = 1f;
        scaledTileWidth = baseSpriteWidth * scaleFactor;

        for (int i = 0; i < tiles.Length; i++)
        {
            float signX = tiles[i].localScale.x < 0f ? -1f : 1f;
            tiles[i].localScale = new Vector3(signX * scaleFactor, scaleFactor, 1f);

            if (alignCenterYWithCamera)
            {
                Vector3 pos = tiles[i].position;
                pos.y = camCenterY + verticalOffset;
                tiles[i].position = pos;
            }
        }

        if (resetHorizontalChain)
        {
            float startLeftCenterX = camCenterX - (camWidth * 0.5f) + (scaledTileWidth * 0.5f) - 0.5f;
            for (int i = 0; i < tiles.Length; i++)
            {
                Vector3 pos = tiles[i].position;
                pos.x = startLeftCenterX + (i * scaledTileWidth);
                tiles[i].position = pos;
            }
        }
    }

    void Update()
    {
        if (tiles == null || tiles.Length == 0 || scaledTileWidth <= 0f) return;
        if (mainCam == null) mainCam = Camera.main;

        float currentCamHeight = mainCam != null ? mainCam.orthographicSize * 2f : 10f;
        if (Mathf.Abs(currentCamHeight - lastCamHeight) > 0.01f)
        {
            FitAndArrangeTiles(true);
        }

        float camLeftEdge = mainCam != null
            ? mainCam.transform.position.x - (mainCam.orthographicSize * mainCam.aspect)
            : -18f;

        float moveDelta = scrollSpeed * Time.deltaTime;
        for (int i = 0; i < tiles.Length; i++)
        {
            tiles[i].position += Vector3.left * moveDelta;
        }

        for (int i = 0; i < tiles.Length; i++)
        {
            float tileRightEdge = tiles[i].position.x + (scaledTileWidth * 0.5f);
            if (tileRightEdge < camLeftEdge - 0.1f)
            {
                float rightmostX = GetRightmostTileCenterX();
                Vector3 pos = tiles[i].position;
                pos.x = rightmostX + scaledTileWidth;
                tiles[i].position = pos;
            }
        }
    }

    private float GetRightmostTileCenterX()
    {
        float maxX = float.MinValue;
        for (int i = 0; i < tiles.Length; i++)
        {
            if (tiles[i].position.x > maxX)
            {
                maxX = tiles[i].position.x;
            }
        }
        return maxX;
    }
}