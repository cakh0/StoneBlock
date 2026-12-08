using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public class UICameraClickFixer : MonoBehaviour
{
    void Awake()
    {
        FixEventSystem();
        FixCanvasesForCameraClick();
    }

    IEnumerator Start()
    {
        // Đợi 1 frame để các script khác khởi tạo xong Canvas trong DontDestroyOnLoad
        yield return null;
        FixEventSystem();
        FixCanvasesForCameraClick();
    }

    void LateUpdate()
    {
        FixCanvasesForCameraClick();
    }

    private void FixEventSystem()
    {
        EventSystem[] systems = FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        EventSystem primaryEs = null;

        foreach (EventSystem es in systems)
        {
            if (es == null) continue;
            if (primaryEs == null)
            {
                primaryEs = es;
                es.gameObject.SetActive(true);
            }
            else
            {
                // Xóa EventSystem trùng lặp mang theo từ scene khác
                Destroy(es.gameObject);
            }
        }

        if (primaryEs == null) return;

        Behaviour newInputModule = primaryEs.GetComponent("InputSystemUIInputModule") as Behaviour;
        Behaviour oldInputModule = primaryEs.GetComponent("StandaloneInputModule") as Behaviour;

        if (newInputModule != null)
        {
            newInputModule.enabled = true;
            if (oldInputModule != null) Destroy(oldInputModule);
        }
        else if (oldInputModule != null)
        {
            oldInputModule.enabled = true;
        }
    }

    private void FixCanvasesForCameraClick()
    {
        Camera mainCam = Camera.main;
        if (mainCam != null && mainCam.nearClipPlane > 0.05f)
        {
            mainCam.nearClipPlane = 0.01f;
        }

        Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (Canvas c in canvases)
        {
            if (c == null) continue;

            if (c.renderMode == RenderMode.ScreenSpaceOverlay)
            {
                // Nếu Canvas Overlay không chứa nút bấm tương tác nào (như lớp phim, màn mờ chuyển cảnh),
                // tắt chặn chuột để không đè lên Canvas Screen Space - Camera
                Selectable[] activeControls = c.GetComponentsInChildren<Selectable>(false);
                if (activeControls.Length == 0)
                {
                    GraphicRaycaster gr = c.GetComponent<GraphicRaycaster>();
                    if (gr != null && gr.enabled) gr.enabled = false;

                    CanvasGroup cg = c.GetComponent<CanvasGroup>();
                    if (cg == null) cg = c.gameObject.AddComponent<CanvasGroup>();
                    cg.blocksRaycasts = false;
                }
            }
            else if (c.renderMode == RenderMode.ScreenSpaceCamera)
            {
                if (c.worldCamera == null && mainCam != null)
                    c.worldCamera = mainCam;

                GraphicRaycaster gr = c.GetComponent<GraphicRaycaster>();
                if (gr == null) gr = c.gameObject.AddComponent<GraphicRaycaster>();
                gr.enabled = true;
            }
        }
    }
}