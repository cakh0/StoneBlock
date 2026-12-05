using UnityEngine;
using UnityEditor;
using FMODUnity;

public static class HomeSceneSetupTool
{
    [MenuItem("Tools/HomeScene/Setup FMOD Listener & Verify")]
    public static void SetupHomeScene()
    {
        Camera mainCam = Camera.main;
        if (mainCam != null)
        {
            AudioListener oldListener = mainCam.GetComponent<AudioListener>();
            if (oldListener != null)
            {
                Undo.DestroyObjectImmediate(oldListener);
            }

            if (mainCam.GetComponent<StudioListener>() == null)
            {
                Undo.AddComponent<StudioListener>(mainCam.gameObject);
            }
        }

        Debug.Log("[HomeSceneSetupTool] Đã cấu hình FMOD Studio Listener cho Main Camera.");
    }
}