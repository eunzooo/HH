using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class NPCUI : MonoBehaviour
{
    public CSVLoader csvLoader;

    public TMP_Text nameText;
    public TMP_Text ageText;
    public TMP_Text jobText;
    public TMP_Text deathText;
    public TMP_Text criminalText;
    public TMP_Text historyText;
    public TMP_Text noteText;
    public Image portraitImage;
    public Image documentPortrait;          // 서류 패널 안의 초상화
    public DialogueUI dialogue;             // 망자가 바뀌면 대화 새로 시작

    [Header("하루 업무 종료 안내 (기획서 §5.4.5)")]
    [TextArea] public string dayLimitMessage = "오늘 업무는 여기까지입니다. 업무 종료 버튼을 눌러 퇴근하세요.";
    [TextArea] public string noMoreSoulsMessage = "오늘 판정할 망자가 더 없습니다. 업무 종료 버튼을 눌러 퇴근하세요.";

    [System.Serializable]
    public class DayDifficulty
    {
        public int fromDay;
        public int toDay;
        public string difficulty;
        public DayDifficulty(int fromDay, int toDay, string difficulty)
        {
            this.fromDay = fromDay; this.toDay = toDay; this.difficulty = difficulty;
        }
    }

    [Header("Day별 망자 난이도 (2026-12-13 은주 요청: 1~3일 쉬움, 4~7일 보통 / 기획서: 8~10일 어려움)")]
    public List<DayDifficulty> dayDifficulties = new List<DayDifficulty>
    {
        new DayDifficulty(1, 3, "쉬움"),
        new DayDifficulty(4, 7, "보통"),
        new DayDifficulty(8, 10, "어려움"),
    };
    // ❓ 미정: 망자가 모자랄 때 어떻게 할지 기획이 안 정해져 임시로 둔 개발용 대체 규칙
    [Tooltip("❓ 미정 (임시, 개발용): 오늘 난이도의 안 나온 망자가 없으면 → 다른 난이도의 안 나온 망자 → 그것도 없으면 이미 나온 망자를 다시 쓴다. 끄면 망자 없이 바로 업무 종료")]
    public bool fallbackWhenShort = true;

    private int currentIndex = 0;
    private List<int> npcIdList = new List<int>();


    public RectTransform portraitTransform;

    public float moveDistance = 500f;
    public float moveDuration = 0.5f;

    private Vector2 originalPos;

    private NPCData currentNpc;
    private bool isMoving; // 이동 중 버튼 중복 입력 방지 (업보 중복 반영 방지)
    private bool dayOver;


    string DifficultyForDay(int day)
    {
        foreach (var rule in dayDifficulties)
            if (rule != null && day >= rule.fromDay && day <= rule.toDay) return rule.difficulty;
        return null;
    }

    // "쉬움(임시)" 같은 표기도 "쉬움"으로 맞춘다
    static string NormalizeDifficulty(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        s = s.Trim();
        int paren = s.IndexOf('(');
        if (paren >= 0) s = s.Substring(0, paren).Trim();
        return s;
    }

    // difficulty가 null이면 난이도 무관. excludeUsed면 이번 회차에 나온 망자는 뺀다
    List<int> CollectSouls(string difficulty, List<int> used, bool excludeUsed)
    {
        var list = new List<int>();
        foreach (var pair in csvLoader.npcDict)
        {
            if (pair.Value == null) continue;
            if (difficulty != null && NormalizeDifficulty(pair.Value.difficulty) != difficulty) continue;
            if (excludeUsed && used.Contains(pair.Key)) continue;
            list.Add(pair.Key);
        }
        return list;
    }

    List<int> BuildTodayList()
    {
        int day = GameManager.Instance != null ? GameManager.Instance.currentDay : 1;
        string want = NormalizeDifficulty(DifficultyForDay(day));

        List<int> used = GameManager.Instance != null ? GameManager.Instance.usedSoulIds : new List<int>();

        // 한 회차에 같은 망자는 다시 나오지 않는다 (기획서 §11.1)
        List<int> list = CollectSouls(want, used, true);

        // ❓ 미정 (임시, 개발용 대체 규칙)
        if (list.Count == 0 && fallbackWhenShort)
        {
            list = CollectSouls(null, used, true);
            if (list.Count > 0)
                Debug.LogWarning("Day " + day + " 난이도 '" + want + "'의 안 나온 망자가 없어 다른 난이도의 안 나온 망자를 씁니다 (임시).");
            else
            {
                list = CollectSouls(want, used, false);
                if (list.Count == 0) list = CollectSouls(null, used, false);
                Debug.LogWarning("Day " + day + " 안 나온 망자가 더 없어 이미 나온 망자를 다시 씁니다 (테스트용 재등장, 임시).");
            }
        }

        for (int i = list.Count - 1; i > 0; i--)   // 섞기 (Fisher-Yates)
        {
            int j = Random.Range(0, i + 1);
            int t = list[i]; list[i] = list[j]; list[j] = t;
        }
        InsertTargetSouls(list);
        return list;
    }

    // ── 휴게실 청탁 대상 망자 (저승사자 파란머리 등, 2026-12-13 은주 결정) ──
    // 기간 안에 대상 망자가 한 번은 나와야 한다: 기간 첫날 오늘 목록 앞쪽(targetSlots 안 랜덤 자리)에 넣는다.
    // 그날 못 만났으면(판정 전에 하루가 끝남 등) 다음 날에도 넣는다. 난이도는 무시, 이미 판정한 망자면 넣지 않는다(이행 불가 → 기한 뒤 불이행).
    [Header("휴게실 청탁 대상 망자 (❓ 임시)")]
    public int targetSlots = 2;             // 대상 망자를 넣을 자리: 오늘 1~N번째 중 랜덤

    void InsertTargetSouls(List<int> list)
    {
        GameManager gm = GameManager.Instance;
        if (gm == null) return;
        foreach (AcceptedRequest r in gm.acceptedRequests)
        {
            if (r.IsPhone || r.resolved || r.hidden || gm.currentDay < r.StartDay || gm.currentDay > r.EndDay) continue;
            OutsiderData o = OutsiderDatabase.Get(r.extId);
            if (o == null || !o.HasTarget) continue;
            int id = FindSoulByAppearance(o.targetAppearance);
            if (id < 0) { Debug.LogWarning(o.name + " 청탁 대상 '" + o.targetAppearance + "' 망자가 데이터에 없음"); continue; }
            if (gm.usedSoulIds.Contains(id)) continue;
            list.Remove(id);
            int slot = Random.Range(0, Mathf.Min(list.Count, Mathf.Max(1, targetSlots) - 1) + 1);
            list.Insert(slot, id);
            Debug.Log("Day " + gm.currentDay + " " + o.name + " 청탁 대상 '" + o.targetAppearance + "' 망자를 오늘 " + (slot + 1) + "번째로 배치 (기간 Day " + r.StartDay + "~" + r.EndDay + ")");
        }
    }

    int FindSoulByAppearance(string appearance)
    {
        foreach (var pair in csvLoader.npcDict)
            if (pair.Value != null && pair.Value.appearance == appearance) return pair.Key;
        return -1;
    }

    // 연락처에서 청탁으로 생긴 상대(저승사자)를 불렀을 때. 지금 앞의 망자가 대상이면 데려가고 true
    public bool TryCallForTarget(PhoneContact contact)
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || contact == null || string.IsNullOrEmpty(contact.unlock) || !contact.unlock.StartsWith("accepted:")) return false;
        string ext = contact.unlock.Substring("accepted:".Length).Trim();
        AcceptedRequest req = gm.ActiveTargetRequest(ext);
        OutsiderData o = OutsiderDatabase.Get(ext);
        if (req == null || o == null || !o.HasTarget) return false;
        if (currentNpc == null || isMoving || dayOver || RioterActive || currentNpc.appearance != o.targetAppearance) return false;

        NPCData soul = currentNpc;
        int questions = dialogue != null ? dialogue.QuestionsAsked : 0;
        currentNpc = null;                                  // 판정 막기
        if (dialogue != null) dialogue.ShowInterruption(soul.name, null);   // 대화·질문·업경·서류 막기
        System.Action take = () =>
        {
            gm.FulfillTargetRequest(req, soul, questions);
            RequestNotes notes = FindObjectOfType<RequestNotes>();
            if (notes != null) notes.Refresh();
            StartCoroutine(TakeAwaySoul(soul));
        };
        if (phoneCall != null) phoneCall.PlayInfo(contact.name, contact.actionLines, take);
        else take();
        return true;
    }

    System.Collections.IEnumerator TakeAwaySoul(NPCData soul)
    {
        isMoving = true;
        Vector2 start = portraitTransform.anchoredPosition;
        Vector2 target = start + Vector2.left * moveDistance;
        Color c0 = portraitImage.color;
        float time = 0f;
        while (time < moveDuration)
        {
            time += Time.deltaTime;
            float t = time / moveDuration;
            portraitTransform.anchoredPosition = Vector2.Lerp(start, target, t);
            portraitImage.color = new Color(c0.r, c0.g, c0.b, 1f - t);
            yield return null;
        }
        portraitTransform.anchoredPosition = originalPos;
        portraitImage.color = Color.white;
        isMoving = false;
        if (dialogue != null) dialogue.EndInterruption();
        Debug.Log("저승사자가 " + soul.name + "을(를) 데려감 → 다음 망자");
        ShowNextNPC();
    }

    void Start()
    {
        npcIdList = BuildTodayList();   // 오늘 난이도의 망자를 랜덤 순서로. 같은 날 재등장 없음, 다른 날에는 다시 나올 수 있음
        if (GameManager.Instance != null) GameManager.Instance.BeginWorkDay();

        originalPos = portraitTransform.anchoredPosition;

        // Day 1 전화기 튜토리얼이 있으면 첫 망자의 대화는 튜토리얼이 끝난 뒤 시작
        bool waitTutorial = tutorial != null && tutorial.WillRun;
        // 근무 중 전화(심판부장·신·악마 청탁, timing=day_start)가 있으면 첫 망자의 대화는 전화가 끝난 뒤 시작
        if (phoneCall == null && tutorial != null)
        {
            phoneCall = tutorial.GetComponent<PhoneCall>();
            if (phoneCall == null) phoneCall = tutorial.gameObject.AddComponent<PhoneCall>();
            phoneCall.visuals = tutorial;
        }
        // 전화기를 눌러 거는 전화 (연락처). 씬 수정 없이 튜토리얼 오브젝트에 붙인다
        if (tutorial != null && tutorial.GetComponent<PhoneDialer>() == null)
        {
            dialer = tutorial.gameObject.AddComponent<PhoneDialer>();
            dialer.visuals = tutorial;
            dialer.phoneCall = phoneCall;
            dialer.npcUI = this;
        }
        // 판정 정정 요청(전날 오판 안내)이 먼저, 그다음 그날 업무 시작 청탁 전화
        // 업무 시작 전화 순서: 판정 정정·상사 경고(심판부장 한 통) → 청탁(day_start) → 첫 망자 대화
        bool waitCalls = !waitTutorial && phoneCall != null
                         && (phoneCall.WillRunMorningCall() || phoneCall.WillRun("day_start"));
        holdDialogue = waitTutorial || waitCalls;
        if (npcIdList.Count == 0) { EndDay(noMoreSoulsMessage); return; }
        ShowNPC(npcIdList[currentIndex]);
        if (waitTutorial) tutorial.Finished += ReleaseDialogue;
        if (waitCalls) RunDayStartCalls(0);
    }

    void RunDayStartCalls(int stage)
    {
        // 심판부장 아침 전화 (판정 정정 + 상사 경고 + 심판부장 청탁을 한 통으로)
        if (stage <= 0 && phoneCall.WillRunMorningCall()) { phoneCall.BeginMorningCall(() => RunDayStartCalls(2)); return; }
        if (stage <= 2 && phoneCall.WillRun("day_start")) { phoneCall.Begin("day_start", () => RunDayStartCalls(2)); return; }   // 신·악마 청탁 (여러 통이면 차례로)
        ReleaseDialogue();
    }

    void ReleaseDialogue()
    {
        holdDialogue = false;
        if (dialogue != null && currentNpc != null && !dayOver) dialogue.StartDialogue(currentNpc);
    }

    public PhoneCall phoneCall;             // Day 2~ 근무 중 전화 (비우면 튜토리얼 오브젝트에 자동으로 붙임)

    public PhoneTutorial tutorial;          // Day 1 전화기 튜토리얼
    private bool holdDialogue;

    public void ShowNPC(int id)
    {
        NPCData npc = csvLoader.GetNPC(id);

        if (npc == null) return;

        currentNpc = npc;
        portraitImage.enabled = true;

        // 서류 패널: "항목명 + 값" 형태. 여러 개인 기록(| 로 구분)은 한 줄에 하나씩
        nameText.text = Field("이름", npc.name);
        ageText.text = Field("나이", npc.age > 0 ? npc.age + "세" : "-");
        jobText.text = Field("직업", npc.job);
        deathText.text = Field("사인", npc.cause_of_death);
        criminalText.text = ListField("범죄 이력", npc.criminal_history);
        historyText.text = ListField("선행 이력", npc.preceding_history);
        noteText.text = Field("비고", npc.note);
        portraitImage.sprite = npc.portrait;
        if (documentPortrait != null) documentPortrait.sprite = npc.portrait;

        if (dialogue != null && !holdDialogue) dialogue.StartDialogue(npc);
        else if (dialogue != null)
        {
            // 전화가 끝날 때까지 대화를 미루는 동안, 앞 망자의 말풍선이 남아 보이지 않게 비운다
            if (dialogue.npcBubbleText != null) dialogue.npcBubbleText.text = "";
            if (dialogue.playerBubble != null) dialogue.playerBubble.SetActive(false);
        }
    }

    static string Field(string label, string value)
    {
        return Label(label) + (string.IsNullOrEmpty(value) ? "-" : value);
    }

    static string ListField(string label, string[] values)
    {
        if (values == null || values.Length == 0) return Field(label, "");
        return Label(label) + "- " + string.Join("\n- ", values);
    }

    // 항목명: 작게 + 색 구분 (임시 스타일)
    static string Label(string label)
    {
        return "<size=80%><color=#6B5323>" + label + "</color></size>\n";
    }

    // 다음 망자 (같은 날 재등장 없음). 이름은 예전 버튼 연결을 위해 유지.
    public void ShowRandomNPC()
    {
        ShowNextNPC();
    }

    void ShowNextNPC()
    {
        // 하루 질문 한도(비공개) 또는 하루 망자 수 상한(4명)에 닿으면 업무 종료
        if (GameManager.Instance != null
            && (GameManager.Instance.DayQuestionLimitReached || GameManager.Instance.DaySoulLimitReached))
        {
            EndDayAfterGuaranteedRioter(dayLimitMessage);
            return;
        }
        currentIndex++;
        if (currentIndex >= npcIdList.Count)
        {
            EndDayAfterGuaranteedRioter(noMoreSoulsMessage);
            return;
        }

        // 판정 직후 ~ 다음 망자 대화 전 사이: ① 걸려 오는 전화(timing=after_soul_N) → ② 난동 망자 → ③ 다음 망자
        string when = "after_soul_" + (GameManager.Instance != null ? GameManager.Instance.dayJudgedCount : currentIndex);
        bool waitCall = phoneCall != null && phoneCall.WillRun(when);
        if (waitCall)
        {
            // 전화 중에는 빈 자리 (다음 망자는 전화·난동이 끝난 뒤 나온다)
            currentNpc = null;
            portraitImage.enabled = false;
            ClearBubbles();
            phoneCall.Begin(when, AfterGapCall);
        }
        else AfterGapCall();
    }

    // Day 2 난동 망자는 반드시 나온다 (튜토리얼에서 보안팀을 안내하므로, 2026-12-13 은주 확정).
    // 다음 망자가 없어 하루가 끝나는 경우에도 아직 안 나왔으면 난동 망자를 먼저 보여 주고, 보안팀이 데려간 뒤 업무 종료 안내.
    // Day 3부터는 다음 망자가 없으면 난동 망자도 나오지 않는다.
    void EndDayAfterGuaranteedRioter(string message)
    {
        int day = GameManager.Instance != null ? GameManager.Instance.currentDay : 1;
        bool guaranteedPending = day == guaranteedRioterDay && day >= rioterStartDay
                                 && riotersToday == 0 && RioterDatabase.All.Count > 0;
        if (guaranteedPending) ShowRioter(PickRioter(), () => EndDay(message));
        else EndDay(message);
    }

    void AfterGapCall()
    {
        if (dayOver) return;
        if (RollRioter()) ShowRioter(PickRioter(), ShowCurrentSoul);
        else ShowCurrentSoul();
    }

    void ShowCurrentSoul()
    {
        holdDialogue = false;
        if (currentIndex < npcIdList.Count) ShowNPC(npcIdList[currentIndex]);
    }

    void ClearBubbles()
    {
        if (dialogue == null) return;
        if (dialogue.npcBubbleText != null) dialogue.npcBubbleText.text = "";
        if (dialogue.playerBubble != null) dialogue.playerBubble.SetActive(false);
        if (dialogue.continueMark != null) dialogue.continueMark.SetActive(false);
    }

    // ── 난동 망자 (2026-12-13 은주 요청) ──
    // Day 2: 첫 판정 뒤 반드시 1명. Day 3부터: 판정과 다음 망자 사이마다 확률로, 하루 0~2명.
    // 판정 수·하루 망자 상한·질문 한도·정정 전화·청탁 판정에 들어가지 않는다. 전화기 → 연락처 → [보안팀]으로 내보낸다.
    [Header("난동 망자 (❓ 확률·최대 수 임시값)")]
    public int rioterStartDay = 2;
    public int guaranteedRioterDay = 2;     // 이 Day에는 첫 판정 뒤 반드시 1명 (그날은 1명만)
    [Range(0f, 1f)] public float rioterChance = 0.3f;   // Day 3부터 판정 사이마다 나올 확률
    public int maxRiotersPerDay = 2;
    public Color rioterTint = new Color(1f, 0.7f, 0.7f);   // 임시 그림 구분용 (전용 그림이 없을 때)

    int riotersToday;
    RioterData currentRioter;
    System.Action afterRioter;
    PhoneDialer dialer;

    public bool RioterActive { get { return currentRioter != null; } }
    public int RiotersToday { get { return riotersToday; } }

    bool RollRioter()
    {
        int day = GameManager.Instance != null ? GameManager.Instance.currentDay : 1;
        if (day < rioterStartDay || RioterDatabase.All.Count == 0) return false;
        if (day == guaranteedRioterDay) return riotersToday == 0;
        if (riotersToday >= maxRiotersPerDay) return false;
        return Random.value < rioterChance;
    }

    RioterData PickRioter()
    {
        var all = RioterDatabase.All;
        return all[Random.Range(0, all.Count)];
    }

    void ShowRioter(RioterData r, System.Action done)
    {
        currentRioter = r;
        afterRioter = done;
        riotersToday++;
        currentNpc = null;                  // 판정 버튼 막기 (Judge가 currentNpc를 확인)
        portraitImage.enabled = true;
        Sprite s = string.IsNullOrEmpty(r.portrait) ? null : Resources.Load<Sprite>("Images/" + r.portrait);
        if (s != null) { portraitImage.sprite = s; portraitImage.color = Color.white; }
        else portraitImage.color = rioterTint;
        if (dialogue != null) dialogue.ShowInterruption(r.name, r.riotLines);
        Debug.Log("Day " + (GameManager.Instance != null ? GameManager.Instance.currentDay : 0) + " 난동 망자 등장: " + r.name
                  + " (오늘 " + riotersToday + "번째) → 전화기로 보안팀을 불러야 함");
    }

    // 연락처에서 보안팀을 불렀을 때 (PhoneDialer)
    public void CallSecurity(string contactName)
    {
        if (currentRioter == null) return;
        if (phoneCall != null) phoneCall.PlayInfo(contactName, currentRioter.securityLines, () => StartCoroutine(RemoveRioter()));
        else StartCoroutine(RemoveRioter());
    }

    System.Collections.IEnumerator RemoveRioter()
    {
        if (dialogue != null) dialogue.EndInterruption();
        isMoving = true;
        Vector2 start = portraitTransform.anchoredPosition;
        Vector2 target = start + Vector2.left * moveDistance;
        Color c0 = portraitImage.color;
        float time = 0f;
        while (time < moveDuration)
        {
            time += Time.deltaTime;
            float t = time / moveDuration;
            portraitTransform.anchoredPosition = Vector2.Lerp(start, target, t);
            portraitImage.color = new Color(c0.r, c0.g, c0.b, 1f - t);
            yield return null;
        }
        portraitTransform.anchoredPosition = originalPos;
        portraitImage.color = Color.white;
        isMoving = false;
        Debug.Log("난동 망자 퇴장: " + currentRioter.name + " (보안팀)");
        currentRioter = null;
        System.Action done = afterRioter;
        afterRioter = null;
        if (done != null) done();
    }

    void EndDay(string message)
    {
        dayOver = true;
        currentNpc = null;
        portraitImage.enabled = false;
        if (dialogue != null) dialogue.ShowDayOver(message);
    }

    public void OnHeavenButton()
    {
        Judge(Verdict.Heaven, Vector2.up);
    }

    public void OnHellButton()
    {
        Judge(Verdict.Hell, Vector2.down);
    }

    void Judge(Verdict verdict, Vector2 direction)
    {
        if (isMoving || dayOver || currentNpc == null) return;
        if (dialogue == null) { DoJudge(verdict, direction); return; }
        if (!dialogue.CanJudge) return; // 인사 단계 등 판정 불가 상태

        // 질문 4회 전이면 대화창이 그 시점 경계심의 최종 진술을 먼저 보여 준 뒤 판정한다
        dialogue.RequestJudge(() => DoJudge(verdict, direction));
    }

    void DoJudge(Verdict verdict, Vector2 direction)
    {
        if (isMoving) return;
        isMoving = true;
        if (GameManager.Instance != null)
        {
            GameManager.Instance.ApplyVerdict(currentNpc, verdict);
            if (dialogue != null)
                GameManager.Instance.OnSoulJudged(currentNpc, dialogue.QuestionsAsked, dialogue.UsedMirror, dialogue.MirrorTiming);
        }

        StartCoroutine(MoveAndNext(direction));
    }

    System.Collections.IEnumerator MoveAndNext(Vector2 direction)
    {
        isMoving = true;
        Vector2 startPos = portraitTransform.anchoredPosition;
        Vector2 targetPos = startPos + direction * moveDistance;

        float time = 0f;

        // 이동 애니메이션
        while (time < moveDuration)
        {
            time += Time.deltaTime;
            float t = time / moveDuration;

            portraitTransform.anchoredPosition = Vector2.Lerp(startPos, targetPos, t);
            yield return null;
        }

        // 위치 초기화 후 다음 망자
        portraitTransform.anchoredPosition = originalPos;
        ShowNextNPC();
        isMoving = false;
    }
}
