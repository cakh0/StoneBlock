using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class PlayerController : MonoBehaviour
{
    public static PlayerController Instance { get; private set; }

    [Header("Phím Điều Khiển (Phải giống HitZone)")]
    public KeyCode groundKey = KeyCode.F; // Phím chém dưới đất
    public KeyCode airKey = KeyCode.J;    // Phím chém trên không

    [Header("Vị trí 2 làn (Lấy toạ độ Y)")]
    public Transform groundLane; // Kéo object Vạch Đất vào đây
    public Transform airLane;    // Kéo object Vạch Không vào đây

    [Header("Tốc độ bay (Càng lớn càng nhanh)")]
    public float moveSpeed = 25f;

    public bool IsInAirLane { get; private set; }

    private Vector3 targetPos;
    private float lastAppliedY;

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        if (groundLane != null)
        {
            // Bắt đầu game, nhân vật mặc định đứng ở mặt đất
            IsInAirLane = false;
            targetPos = new Vector3(transform.position.x, groundLane.position.y, transform.position.z);
            lastAppliedY = transform.position.y;
        }
    }

    public void MoveToAirLane()
    {
        if (airLane == null) return;
        IsInAirLane = true;
        targetPos = new Vector3(transform.position.x, airLane.position.y, transform.position.z);
    }

    public void MoveToGroundLane()
    {
        if (groundLane == null) return;
        IsInAirLane = false;
        targetPos = new Vector3(transform.position.x, groundLane.position.y, transform.position.z);
    }

    private bool WasKeyPressed(KeyCode key)
    {
        if (key == KeyCode.None) return false;
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null)
        {
            if (key == KeyCode.F && Keyboard.current.fKey.wasPressedThisFrame) return true;
            if (key == KeyCode.J && Keyboard.current.jKey.wasPressedThisFrame) return true;
            if (key == KeyCode.Space && Keyboard.current.spaceKey.wasPressedThisFrame) return true;
            if (key == KeyCode.UpArrow && Keyboard.current.upArrowKey.wasPressedThisFrame) return true;
            if (key == KeyCode.DownArrow && Keyboard.current.downArrowKey.wasPressedThisFrame) return true;
            if (key == KeyCode.W && Keyboard.current.wKey.wasPressedThisFrame) return true;
            if (key == KeyCode.S && Keyboard.current.sKey.wasPressedThisFrame) return true;
        }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(key)) return true;
#endif
        return false;
    }

    void Update()
    {
        if (groundLane == null || airLane == null) return;

        bool airPressed = WasKeyPressed(airKey) || MobileTouchInput.GetLaneDown(true);
        bool groundPressed = WasKeyPressed(groundKey) || MobileTouchInput.GetLaneDown(false);

        // Bấm phím/chạm đánh trên -> Gán mục tiêu bay lên làn Air
        if (airPressed)
        {
            MoveToAirLane();
        }
        // Bấm phím/chạm đánh dưới -> Gán mục tiêu bay xuống làn Ground
        else if (groundPressed)
        {
            MoveToGroundLane();
        }
        else if (Mathf.Abs(transform.position.y - lastAppliedY) > 0.05f)
        {
            // Đồng bộ nếu script khác (PlayerAction / HitZone) dịch chuyển trực tiếp Y của nhân vật
            bool closerToAir = Mathf.Abs(transform.position.y - airLane.position.y) <
                               Mathf.Abs(transform.position.y - groundLane.position.y);
            IsInAirLane = closerToAir;
            targetPos = new Vector3(
                transform.position.x,
                closerToAir ? airLane.position.y : groundLane.position.y,
                transform.position.z
            );
        }

        // Lệnh Lerp giúp nhân vật lướt đi cực kỳ mượt mà thay vì giật cục (Teleport)
        Vector3 nextPos = Vector3.Lerp(transform.position, targetPos, Time.deltaTime * moveSpeed);
        transform.position = nextPos;
        lastAppliedY = nextPos.y;
    }
}