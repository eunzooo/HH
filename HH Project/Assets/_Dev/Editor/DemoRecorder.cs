#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Input;
using UnityEngine;

// 개발용: 데모 영상 녹화 (Unity Recorder). 게임 코드와 무관, 에디터 전용.
public static class DemoRecorder
{
    static RecorderController controller;

    public static string Start(string outputFileNoExt, int width = 1920, int height = 1080)
    {
        if (!EditorApplication.isPlaying) return "플레이 모드가 아닙니다.";
        if (controller != null && controller.IsRecording()) return "이미 녹화 중";

        var ctrl = ScriptableObject.CreateInstance<RecorderControllerSettings>();
        var movie = ScriptableObject.CreateInstance<MovieRecorderSettings>();
        movie.name = "HH Demo";
        movie.Enabled = true;
        movie.OutputFormat = MovieRecorderSettings.VideoRecorderOutputFormat.MP4;
        movie.VideoBitRateMode = VideoBitrateMode.High;
        movie.ImageInputSettings = new GameViewInputSettings { OutputWidth = width, OutputHeight = height };
        movie.AudioInputSettings.PreserveAudio = true;
        movie.OutputFile = outputFileNoExt;
        ctrl.AddRecorderSettings(movie);
        ctrl.SetRecordModeToManual();
        ctrl.FrameRate = 30;
        ctrl.FrameRatePlayback = FrameRatePlayback.Constant;
        ctrl.CapFrameRate = true;

        controller = new RecorderController(ctrl);
        controller.PrepareRecording();
        bool ok = controller.StartRecording();
        return ok ? "녹화 시작: " + outputFileNoExt + ".mp4" : "녹화 시작 실패";
    }

    public static string Stop()
    {
        if (controller == null || !controller.IsRecording()) return "녹화 중 아님";
        controller.StopRecording();
        controller = null;
        return "녹화 종료";
    }

    // 플레이 중 UI 버튼 클릭 (경로: Canvas/UI/New Game Button). interactable 존중.
    public static string Click(string path)
    {
        var go = Find(path);
        if (go == null) return "없음: " + path;
        var btn = go.GetComponent<UnityEngine.UI.Button>();
        if (btn != null && !btn.IsInteractable()) return "비활성: " + path;
        var es = UnityEngine.EventSystems.EventSystem.current;
        UnityEngine.EventSystems.ExecuteEvents.Execute(go, new UnityEngine.EventSystems.PointerEventData(es), UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
        return "클릭: " + path;
    }

    // 부모 아래 활성 버튼 중 index번째 클릭 (대화 선택지 등)
    public static string ClickChild(string parentPath, int index)
    {
        var parent = Find(parentPath);
        if (parent == null) return "없음: " + parentPath;
        int i = 0;
        foreach (Transform c in parent.transform)
        {
            if (!c.gameObject.activeInHierarchy) continue;
            if (c.GetComponent<UnityEngine.UI.Button>() == null) continue;
            if (i++ == index) return Click(PathOf(c));
        }
        return "선택지 없음 (" + i + "개)";
    }

    public static GameObject Find(string path)
    {
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        foreach (var root in scene.GetRootGameObjects())
        {
            if (path == root.name) return root;
            if (path.StartsWith(root.name + "/"))
            {
                var t = root.transform.Find(path.Substring(root.name.Length + 1));
                if (t != null) return t.gameObject;
            }
        }
        return null;
    }

    static string PathOf(Transform t)
    {
        string p = t.name;
        while (t.parent != null) { t = t.parent; p = t.name + "/" + p; }
        return p;
    }

    public static bool IsRecording => controller != null && controller.IsRecording();
}
#endif
