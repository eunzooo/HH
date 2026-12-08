using UnityEngine;
using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    public int currentDay = 1;
    public const int MaxDay = 10;

    [Header("업보 수치 (로드맵 1-4)")]
    public KarmaSlots karma = new KarmaSlots();
    public KarmaBalance balance = new KarmaBalance(); // 밸런싱 값은 여기서 조정

    // 마지막으로 판별된 엔딩 (엔딩 씬에서 참조용)
    public EndingResult lastEnding;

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

    // 새 게임 시작 시 Day·업보 수치 초기화
    public void ResetGame()
    {
        currentDay = 1;
        karma.Reset();
        lastEnding = null;
        Debug.Log("새 게임: Day 1, 업보 수치 초기화");
    }

    // 판정 버튼 → 업보 수치 반영 (로드맵 1-3, 1-4)
    public void ApplyVerdict(NPCData npc, Verdict playerVerdict)
    {
        if (npc == null) return;

        if (!npc.hasTrueVerdict)
        {
            // 정답 미지정(회색지대 NPC 포함 미기획) → 업보 변화 없음
            Debug.LogWarning("Day " + currentDay + " 판정: " + npc.name + " → " + playerVerdict
                             + " | 정답(true_verdict) 미지정이라 업보 수치 변화 없음");
            return;
        }

        var changes = JudgmentRules.Apply(karma, balance, npc.trueVerdict, playerVerdict);
        bool correct = JudgmentRules.IsCorrect(npc.trueVerdict, playerVerdict);
        Debug.Log("Day " + currentDay + " 판정: " + npc.name + " → " + playerVerdict
                  + " (정답 " + npc.trueVerdict + ", " + (correct ? "정답" : "오판정") + ") | "
                  + JudgmentRules.Describe(changes) + " | " + karma);
    }

    // 분류 업무 종료 → 휴게실 (Main 씬 업무 종료 버튼에 연결)
    public void OnFinishButton()
    {
        Debug.Log("Day " + currentDay + " 분류 업무 종료 → 휴게실");
        SceneManager.LoadScene(restRoomScene);
    }

    // 휴게실 종료(퇴근) → 다음 Day 또는 엔딩 (RestRoom 씬 버튼에 연결)
    // GDD v1.3 §1.3: 엔딩은 Day 10 휴게실 종료 후
    public void OnRestRoomFinishButton()
    {
        if (currentDay >= MaxDay)
        {
            EndGame();
            return;
        }

        currentDay++;
        Debug.Log("Day 증가: " + currentDay);
        SceneManager.LoadScene(classificationScene);
    }

    void EndGame()
    {
        lastEnding = EndingResolver.Resolve(karma);
        Debug.Log("Day " + MaxDay + " 종료 | " + karma + " | " + lastEnding + " 발동");
        SceneManager.LoadScene(endingScene);
    }
}
