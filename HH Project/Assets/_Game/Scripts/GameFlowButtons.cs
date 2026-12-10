using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 씬 버튼 OnClick에서 GameManager(DontDestroyOnLoad) 함수를 부르기 위한 중계 컴포넌트.
// 각 씬의 Manager 오브젝트에 붙이고 버튼 OnClick에 연결한다.
public class GameFlowButtons : MonoBehaviour
{
    [Header("씬 이름")]
    public string titleScene = "Title";
    public string classificationScene = "Main";

    [Header("Title 전용 (다른 씬에서는 비워 둠)")]
    public Button loadButton;   // 저장이 없으면 비활성화

    void Start()
    {
        if (loadButton != null) loadButton.interactable = SaveSystem.HasSave;
    }

    // Title: 새 게임
    public void NewGame()
    {
        // 타이틀에서 처음 시작하면 GameManager가 아직 없다.
        // Main 씬에 있는 GameManager가 새로 생성되므로 그 자체가 새 게임(Day 1, 업보 0)이다.
        if (GameManager.Instance == null)
        {
            SceneManager.LoadScene(classificationScene);
            return;
        }

        // 엔딩 후 타이틀로 돌아온 경우: 남아 있는 GameManager를 초기화하고 시작
        GameManager.Instance.ResetGame();
        SceneManager.LoadScene(GameManager.Instance.classificationScene);
    }

    // Title: 불러오기 → 마지막 자동 저장(하루 종료 시점)의 다음 Day 분류 업무부터 시작
    public void LoadGame()
    {
        SaveData data = SaveSystem.Load();
        if (data == null)
        {
            Debug.LogWarning("저장된 게임이 없습니다.");
            return;
        }

        if (GameManager.Instance != null) GameManager.Instance.ApplySave(data);
        else SaveSystem.Pending = data; // Main 씬의 GameManager가 생성될 때 적용

        SceneManager.LoadScene(classificationScene);
    }

    // Title: 나가기 (에디터에서는 플레이 모드 종료)
    public void QuitGame()
    {
        Debug.Log("게임 종료");
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // Main: 분류 업무 종료 → 휴게실
    public void FinishClassification()
    {
        if (Check()) GameManager.Instance.OnFinishButton();
    }

    // RestRoom: 업무 시작(퇴근) → 다음 Day 또는 엔딩
    public void FinishRestRoom()
    {
        if (Check()) GameManager.Instance.OnRestRoomFinishButton();
    }

    // Ending: 타이틀로 복귀 (GDD v1.3 §1.3 "엔딩 후 복귀", 갤러리 화면은 TBD라 생략)
    // GameManager는 유지되고, 타이틀에서 새 게임을 누르면 ResetGame()으로 초기화된다.
    public void BackToTitle()
    {
        SceneManager.LoadScene(titleScene);
    }

    bool Check()
    {
        if (GameManager.Instance != null) return true;
        Debug.LogWarning("GameManager가 없습니다. Title 또는 Main 씬부터 실행했는지 확인하세요.");
        return false;
    }
}
