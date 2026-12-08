using UnityEngine;

// 씬 버튼 OnClick에서 GameManager(DontDestroyOnLoad) 함수를 부르기 위한 중계 컴포넌트.
// 각 씬의 Manager 오브젝트에 붙이고 버튼 OnClick에 연결한다.
public class GameFlowButtons : MonoBehaviour
{
    // Title: 새 게임
    public void NewGame()
    {
        if (!Check()) { UnityEngine.SceneManagement.SceneManager.LoadScene("Main"); return; }
        GameManager.Instance.ResetGame();
        UnityEngine.SceneManagement.SceneManager.LoadScene(GameManager.Instance.classificationScene);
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

    bool Check()
    {
        if (GameManager.Instance != null) return true;
        Debug.LogWarning("GameManager가 없습니다. Main 씬부터 실행했는지 확인하세요.");
        return false;
    }
}
