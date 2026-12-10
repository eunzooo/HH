using System.Collections.Generic;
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

    [Header("휴게실 (로드맵 2-9)")]
    public List<AcceptedRequest> acceptedRequests = new List<AcceptedRequest>(); // 수락한 청탁 → 휴게실 게시판
    public int lastOutsiderHandledDay = 0;   // 외부인 청탁을 처리한 마지막 Day (같은 Day 중복 처리 방지)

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

        // 타이틀에서 불러오기로 들어온 경우 저장 데이터 적용
        if (SaveSystem.Pending != null)
        {
            ApplySave(SaveSystem.Pending);
            SaveSystem.Pending = null;
        }
    }

    // 하루 종료(휴게실 퇴근) 시 자동 저장. 저장되는 Day는 다음에 시작할 Day.
    void AutoSave()
    {
        SaveSystem.Save(new SaveData
        {
            day = currentDay,
            karma = (float[])karma.values.Clone(),
            acceptedRequests = new List<AcceptedRequest>(acceptedRequests),
            lastOutsiderHandledDay = lastOutsiderHandledDay,
        });
    }

    // 저장 데이터 → 현재 상태
    public void ApplySave(SaveData data)
    {
        if (data == null) return;
        currentDay = data.day;
        karma.Reset();
        if (data.karma != null)
            for (int i = 0; i < data.karma.Length && i < karma.values.Length; i++)
                karma.values[i] = data.karma[i];
        acceptedRequests = data.acceptedRequests != null ? new List<AcceptedRequest>(data.acceptedRequests) : new List<AcceptedRequest>();
        lastOutsiderHandledDay = data.lastOutsiderHandledDay;
        lastEnding = null;
        Debug.Log("불러오기: Day " + currentDay + " | " + karma);
    }

    // 새 게임 시작 시 Day·업보 수치 초기화
    public void ResetGame()
    {
        currentDay = 1;
        karma.Reset();
        acceptedRequests.Clear();
        lastOutsiderHandledDay = 0;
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

    // 휴게실 외부인 청탁 수락/거절 → 업보 수치 반영 (로드맵 2-9)
    // 임시 규칙(2026-12-10): 수락 = 이행 보상(reward_karma) 즉시 반영, 거절 = reject_karma 반영.
    // 3-4 청탁 이행 판정이 들어오면 수락 시점에는 반영하지 않고 다음 Day 분류 결과로 판정한다.
    public void ApplyOutsiderChoice(OutsiderData outsider, bool accepted)
    {
        if (outsider == null || lastOutsiderHandledDay == currentDay) return;
        lastOutsiderHandledDay = currentDay;

        List<KarmaDelta> deltas = accepted ? outsider.reward : outsider.reject;
        List<KarmaChange> changes = new List<KarmaChange>();
        foreach (KarmaDelta d in deltas)
        {
            float applied = karma.Add(d.slot, d.amount, balance.minValue, balance.maxValue);
            changes.Add(new KarmaChange { slot = d.slot, amount = applied });
        }

        if (accepted)
        {
            acceptedRequests.Add(new AcceptedRequest
            {
                day = currentDay,
                extId = outsider.extId,
                outsiderName = outsider.name,
                summary = outsider.requestSummary,
            });
        }

        Debug.Log("Day " + currentDay + " 휴게실: " + outsider.name + " 청탁 " + (accepted ? "수락" : "거절")
                  + " | " + (changes.Count > 0 ? JudgmentRules.Describe(changes) : "업보 변화 없음") + " | " + karma);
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
        AutoSave(); // 하루가 끝날 때마다 자동 저장 → 불러오기 시 이 Day부터 시작
        SceneManager.LoadScene(classificationScene);
    }

    void EndGame()
    {
        lastEnding = EndingResolver.Resolve(karma);
        SaveSystem.Delete(); // 10일이 끝나 이어할 Day가 없으므로 저장 삭제 → 타이틀 불러오기 비활성화
        Debug.Log("Day " + MaxDay + " 종료 | " + karma + " | " + lastEnding + " 발동");
        SceneManager.LoadScene(endingScene);
    }
}
