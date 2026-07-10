using UnityEngine;
using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    public int currentDay = 1;
    public const int MaxDay = 10;

    [Header("씬 이름")]
    public string classificationScene = "Main";
    public string restRoomScene = "RestRoom";
    public string endingScene = "Ending";

    void Awake()
    {
        // 씬 전환 시 싱글톤으로 중복 생성 방지
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject); // 씬 이동해도 파괴되지 않게 함, 변수 유지
    }

    // Main 씬 Finish 버튼 OnClick 이벤트에 연결
    public void OnFinishButton()
    {
        currentDay++;
        Debug.Log("Day 증가: " + currentDay);

        if (currentDay > MaxDay)
        {
            EndGame();
        }
        else
        {
            SceneManager.LoadScene(restRoomScene);
        }
    }

    void EndGame()
    {
        Debug.Log("Day " + MaxDay + " 종료 → 엔딩 씬 이동");
        SceneManager.LoadScene(endingScene);
    }
}