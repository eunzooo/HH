using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 근무 중 전화 (Day 2~, 기획서 §5.4.5·§7·§8.4·§9.2)
// - 망자와 대화 중이 아닐 때(업무 시작 전 day_start / 그날 N번째 판정 직후 after_soul_N) 그때의 전화(HH_phone_data.csv)가
//   있으면 전화기가 울리고 상사(심판부장·신·악마)의 청탁 대사가 나온다. 다음 망자 대화는 전화가 끝난 뒤 시작한다.
// - 화면·말풍선·건너뛰기 버튼은 전화기 튜토리얼(PhoneTutorial)의 것을 그대로 쓴다. Day 1 튜토리얼은 바뀌지 않는다.
// - 대사가 끝나면 [수락]/[거절] 버튼이 나온다. 수락한 청탁은 포스트잇에 붙고, 그날 업무 종료 때 이행 여부를 판정한다.
// - 출력 중 클릭 = 바로 전부 표시, 다 나온 뒤 클릭 = 다음 대사. 건너뛰기 = 마지막 대사와 버튼으로 바로 이동.
public class PhoneCall : MonoBehaviour
{
    public PhoneTutorial visuals;           // 같은 오브젝트의 PhoneTutorial (비우면 자동으로 찾음)
    public RequestNotes requestNotes;       // 수락 후 포스트잇 새로고침 (비우면 자동으로 찾음)
    [Tooltip("근무 중 전화가 오기 시작하는 Day (2026-12-13 은주 결정: Day 2부터). CSV에 이보다 앞선 Day가 있어도 울리지 않는다")]
    public int firstCallDay = 2;

    [Header("판정 정정 요청 (❓ 임시값)")]
    public int correctionStartDay = 2;      // 이 Day부터
    public int correctionEveryDays = 1;     // 며칠마다 (1 = 매일)
    public string confirmLabel = "확인";

    [Header("버튼")]
    public string acceptLabel = "수락";
    public string rejectLabel = "거절";
    public float buttonGap = 30f;           // 말풍선 아래 여백
    public float buttonSpacing = 240f;      // 수락/거절 버튼 간격

    public static bool IsRunning { get; private set; }
    public event Action Finished;

    PhoneCallData call;
    int index;
    bool isTyping;
    bool choosing;
    bool closing;            // 수락/거절 뒤 마지막 한마디를 보여 주는 중
    string originalSpeaker;
    TMP_Text speakerText;
    Coroutine typingRoutine;
    Coroutine ringRoutine;
    readonly List<GameObject> buttons = new List<GameObject>();

    void Awake()
    {
        if (visuals == null) visuals = GetComponent<PhoneTutorial>();
        IsRunning = false;
    }

    bool playing;   // 이 오브젝트가 통화 중인지 (씬을 다시 불러올 때 옛 오브젝트가 새 통화의 IsRunning을 끄지 않게)

    void OnDestroy()
    {
        if (playing) IsRunning = false;
    }

    // 그때(when) 걸려 올 전화가 있는지 (Day 1 튜토리얼과 겹치면 튜토리얼이 먼저)
    public bool WillRun(string when)
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || visuals == null || IsRunning) return false;
        if (gm.currentDay < firstCallDay) return false;   // Day 1은 튜토리얼만
        if (when == "day_start" && visuals.WillRun) return false;
        return PhoneCallDatabase.GetFor(gm.currentDay, when, gm.handledCallIds) != null;
    }

    Action onDone;

    // when: "day_start" 또는 "after_soul_N". 전화가 끝나면 done 호출
    public void Begin(string when, Action done)
    {
        GameManager gm = GameManager.Instance;
        Play(gm != null ? PhoneCallDatabase.GetFor(gm.currentDay, when, gm.handledCallIds) : null, done);
    }

    // ── 판정 정정 요청 (2026-12-13 은주 요청) ──
    // Day 2부터 업무 시작 전, 다른 전화보다 먼저 심판부장이 전날 잘못 보낸 망자를 알려 준다. 업보 변화 없음, [확인]만.
    const string CorrectionKind = "correction";
    const string InfoKind = "info";       // 거는 전화(연락처) 등 알려 주기만 하는 통화
    const string WarningKind = "warning";  // 상사 경고 전화 (확인만)

    string CorrectionId(int day) { return "correction_day" + day; }

    public bool WillRunCorrection()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || visuals == null || IsRunning || visuals.WillRun) return false;
        int day = gm.currentDay;
        if (day < correctionStartDay) return false;
        if ((day - correctionStartDay) % Mathf.Max(1, correctionEveryDays) != 0) return false;
        if (gm.handledCallIds.Contains(CorrectionId(day))) return false;
        int judged;
        gm.MisjudgedNames(day - 1, out judged);
        if (judged == 0) return false;   // 전날 판정한 망자가 없으면 전화하지 않는다 (2026-12-13 은주 확정)
        return true;
    }

    // 심판부장 아침 전화 (2026-12-13 은주 요청): 그날 심판부장이 할 말을 한 통(울림 한 번)으로 합친다
    //   판정 정정 대사 → 경고 이유 대사 → "N번째 경고" → 심판부장 청탁(있으면) → [수락/거절] 또는 [확인]
    //   청탁을 합칠 때는 청탁 대사의 앞 두 줄(울림·인사)을 빼고 이어 말한다. 하나만 있으면 그 전화만.
    string mergedCorrectionId;   // 청탁과 합친 정정 전화 id (수락/거절 때 처리됨으로 표시)

    PhoneCallData BossRequestToday()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || visuals == null || IsRunning || visuals.WillRun || gm.currentDay < firstCallDay) return null;
        return PhoneCallDatabase.GetFromCaller(gm.currentDay, BossWarningDatabase.Speaker, gm.handledCallIds);
    }

    public bool WillRunMorningCall() { return WillRunCorrection() || WillRunWarning() || BossRequestToday() != null; }

    public void BeginMorningCall(Action done)
    {
        bool correction = WillRunCorrection();
        bool warning = WillRunWarning();
        PhoneCallData request = BossRequestToday();
        mergedCorrectionId = null;
        PhoneCallData c = correction ? BuildCorrection() : null;
        if (warning)
        {
            if (c == null)
            {
                string sp = BossWarningDatabase.Speaker;
                c = new PhoneCallData { callId = "warning_day" + GameManager.Instance.currentDay, day = GameManager.Instance.currentDay, caller = sp, speaker = sp, kind = WarningKind, timing = "day_start" };
                c.lines.AddRange(BossWarningDatabase.Get("opening"));
            }
            else c.lines.AddRange(BossWarningDatabase.Get("opening_after_correction"));
            AppendWarnings(c);
        }
        if (request != null)
        {
            if (c == null) c = request;
            else
            {
                PhoneCallData merged = request.Clone();
                merged.lines = new List<string>(c.lines);
                merged.lines.AddRange(BossWarningDatabase.Get("opening_request"));
                for (int i = 2; i < request.lines.Count; i++) merged.lines.Add(request.lines[i]);
                if (correction) mergedCorrectionId = CorrectionId(GameManager.Instance.currentDay);
                c = merged;
            }
        }
        Play(c, done);
    }

    // 아침 전화에 함께 들어간 정정·경고를 처리됨으로 표시
    void FinishMorningExtras()
    {
        GameManager gm = GameManager.Instance;
        if (gm != null && call != null && call.kind == CorrectionKind && !gm.handledCallIds.Contains(call.callId)) gm.handledCallIds.Add(call.callId);
        if (gm != null && mergedCorrectionId != null && !gm.handledCallIds.Contains(mergedCorrectionId)) gm.handledCallIds.Add(mergedCorrectionId);
        mergedCorrectionId = null;
        if (pendingWarnings != null)
        {
            foreach (BossWarningRecord w in pendingWarnings) w.delivered = true;
            pendingWarnings = null;
        }
    }

    public void BeginCorrection(Action done) { Play(BuildCorrection(), done); }

    PhoneCallData BuildCorrection()
    {
        GameManager gm = GameManager.Instance;
        int judged;
        List<string> names = gm.MisjudgedNames(gm.currentDay - 1, out judged);
        CorrectionScript script = CorrectionDatabase.Get(gm.currentDay, names.Count > 0);
        if (script == null) { Debug.LogWarning("Day " + gm.currentDay + " 판정 정정 전화 대본 없음"); return null; }

        var c = new PhoneCallData
        {
            callId = CorrectionId(gm.currentDay),
            day = gm.currentDay,
            caller = script.speaker,
            speaker = script.speaker,
            kind = CorrectionKind,
            timing = "day_start",
        };
        string joined = CorrectionDatabase.JoinNames(names);
        foreach (string line in script.lines) c.lines.Add(line.Replace("{count}", names.Count.ToString()).Replace("{names}", joined));
        Debug.Log("Day " + gm.currentDay + " 판정 정정 요청 (" + script.stage + "): 어제 판정 " + judged + "명, 오판 "
                  + names.Count + "명" + (names.Count > 0 ? " (" + joined + ")" : ""));
        return c;
    }

    // ── 상사 경고 (2026-12-13 은주 요청) ──
    // 전날까지 받고 아직 알리지 않은 경고를 업무 시작에 알린다. [확인]만, 업보 변화 없음 (해고 수치는 경고 받을 때 이미 오름)
    List<BossWarningRecord> pendingWarnings;

    public bool WillRunWarning()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || visuals == null || IsRunning || visuals.WillRun) return false;
        return gm.UndeliveredWarnings().Count > 0;
    }

    void AppendWarnings(PhoneCallData c)
    {
        GameManager gm = GameManager.Instance;
        pendingWarnings = gm.UndeliveredWarnings();
        foreach (BossWarningRecord w in pendingWarnings) c.lines.AddRange(BossWarningDatabase.Get(w.reason));
        foreach (string line in BossWarningDatabase.Get("closing")) c.lines.Add(line.Replace("{total}", gm.bossWarningCount.ToString()));
        string reasons = "";
        foreach (BossWarningRecord w in pendingWarnings) reasons += (reasons.Length > 0 ? ", " : "") + w.reason + "(Day " + w.day + ")";
        Debug.Log("Day " + gm.currentDay + " 상사 경고 전화: " + pendingWarnings.Count + "건 [" + reasons + "] | 누적 경고 " + gm.bossWarningCount);
    }

    // 플레이어가 연락처에서 건 전화 (보안팀 등). 울림 없이 대사 → [확인]
    public void PlayInfo(string speaker, List<string> lines, Action done)
    {
        var c = new PhoneCallData { callId = "outgoing", caller = speaker, speaker = speaker, kind = InfoKind, timing = "outgoing" };
        if (lines != null) c.lines.AddRange(lines);
        Play(c, done);
    }

    void Play(PhoneCallData data, Action done)
    {
        onDone = done;
        closing = false;
        choosing = false;
        call = data;
        if (call == null || call.lines.Count == 0) { End(); return; }

        if (visuals.dimButton != null) visuals.dimButton.onClick.AddListener(OnClick);
        if (visuals.skipButton != null) visuals.skipButton.onClick.AddListener(Skip);

        playing = true;
        IsRunning = true;
        int order = visuals.overlaySortingOrder;
        visuals.overlay.SetActive(true);
        PhoneTutorial.SetSorting(visuals.overlay, order, true);
        PhoneTutorial.SetSorting(visuals.phone.gameObject, order + 1, false);
        PhoneTutorial.RefreshTexts(visuals.phone);
        Transform bubble = visuals.bubbleText.transform.parent;
        PhoneTutorial.SetSorting(bubble.gameObject, order + 2, false);

        Transform sp = bubble.Find("Speaker");
        speakerText = sp != null ? sp.GetComponent<TMP_Text>() : null;
        if (speakerText != null) { originalSpeaker = speakerText.text; speakerText.text = call.speaker; }

        Debug.Log("Day " + call.day + " 전화: " + call.speaker + " (" + call.kind + " / " + call.timing + ")");
        index = -1;
        Next();
    }

    void OnClick()
    {
        if (!IsRunning) return;
        if (isTyping) { FinishTyping(); return; }
        if (choosing) return;
        if (closing) { End(); return; }
        Next();
    }

    void Skip()
    {
        if (!IsRunning || choosing) return;
        if (closing) { End(); return; }
        index = call.lines.Count - 2;   // 마지막 대사로
        Next();
        FinishTyping();
    }

    void Next()
    {
        index++;
        if (index >= call.lines.Count) { ShowChoices(); return; }
        string line = call.lines[index];
        bool ringing = index == 0 && line.Contains("따르");
        SetRinging(ringing);
        // 울리는 동안은 ring_name (신·악마는 "???"), 받은 뒤에는 실제 이름
        if (speakerText != null) speakerText.text = ringing && !string.IsNullOrEmpty(call.ringName) ? call.ringName : call.speaker;
        Type(line);
    }

    void Type(string text)
    {
        if (typingRoutine != null) StopCoroutine(typingRoutine);
        typingRoutine = StartCoroutine(TypeText(text));
    }

    IEnumerator TypeText(string text)
    {
        isTyping = true;
        TMP_Text t = visuals.bubbleText;
        if (visuals.continueMark != null) visuals.continueMark.SetActive(false);
        t.text = text;
        t.maxVisibleCharacters = 0;
        t.ForceMeshUpdate();
        int total = t.textInfo.characterCount;
        for (int i = 0; i <= total; i++)
        {
            t.maxVisibleCharacters = i;
            yield return new WaitForSeconds(GameSettings.ApplyTextSpeed(visuals.typingInterval));
        }
        FinishTyping();
    }

    void FinishTyping()
    {
        if (typingRoutine != null) StopCoroutine(typingRoutine);
        typingRoutine = null;
        isTyping = false;
        visuals.bubbleText.maxVisibleCharacters = 99999;
        // 마지막 대사 뒤 바로 버튼을 보여 준다 (▼ 대신)
        bool lastLine = !closing && index >= call.lines.Count - 1;
        if (lastLine) { ShowChoices(); return; }
        if (visuals.continueMark != null) visuals.continueMark.SetActive(true);
    }

    void ShowChoices()
    {
        if (choosing) return;
        choosing = true;
        SetRinging(false);
        if (visuals.continueMark != null) visuals.continueMark.SetActive(false);
        if (visuals.skipButton != null) visuals.skipButton.gameObject.SetActive(false);

        if (call.kind == CorrectionKind || call.kind == InfoKind || call.kind == WarningKind)
        {
            // 판정 정정 요청·거는 전화는 알려 주기만 한다 → [확인]으로 닫기
            AddButton(confirmLabel, 0f, () =>
            {
                FinishMorningExtras();
                End();
            });
            return;
        }
        AddButton(acceptLabel, -buttonSpacing * 0.5f, () => Choose(true));
        AddButton(rejectLabel, buttonSpacing * 0.5f, () => Choose(false));
    }

    // 건너뛰기 버튼을 복제해 말풍선 아래에 붙인다 (씬 수정 없이 같은 모양)
    void AddButton(string label, float dx, Action onClick)
    {
        Button template = visuals.skipButton;
        if (template == null) { Debug.LogWarning("전화 버튼 견본(건너뛰기 버튼)이 없어 바로 수락 처리"); onClick(); return; }

        GameObject go = Instantiate(template.gameObject, template.transform.parent);
        go.name = "Phone Choice " + label;
        go.SetActive(true);
        Button b = go.GetComponent<Button>();
        b.onClick.RemoveAllListeners();
        b.onClick.AddListener(() => onClick());
        TMP_Text t = go.GetComponentInChildren<TMP_Text>(true);
        if (t != null) t.text = label;

        RectTransform bubble = visuals.bubbleText.transform.parent as RectTransform;
        RectTransform rt = go.transform as RectTransform;
        Vector3[] c = new Vector3[4];
        bubble.GetWorldCorners(c);
        Vector3 bottom = rt.parent.InverseTransformPoint((c[0] + c[3]) * 0.5f);
        rt.localPosition = new Vector3(bottom.x + dx, bottom.y - buttonGap - rt.rect.height * 0.5f, 0f);
        buttons.Add(go);
    }

    void Choose(bool accepted)
    {
        if (!choosing) return;
        choosing = false;
        ClearButtons();

        FinishMorningExtras();   // 심판부장 아침 전화에 정정·경고가 함께 있었으면 처리됨으로
        if (GameManager.Instance != null) GameManager.Instance.ApplyPhoneChoice(call, accepted);
        if (accepted)
        {
            if (requestNotes == null) requestNotes = FindObjectOfType<RequestNotes>();
            if (requestNotes != null) requestNotes.Refresh();
        }

        string reply = accepted ? call.acceptLine : call.rejectLine;
        if (string.IsNullOrEmpty(reply)) { End(); return; }
        closing = true;
        if (visuals.skipButton != null) visuals.skipButton.gameObject.SetActive(true);
        Type(reply);
    }

    void ClearButtons()
    {
        foreach (GameObject go in buttons) if (go != null) { go.SetActive(false); Destroy(go); }   // 같은 프레임에 다음 전화가 이어져도 옛 버튼이 눌리지 않게
        buttons.Clear();
    }

    void End()
    {
        if (typingRoutine != null) StopCoroutine(typingRoutine);
        typingRoutine = null;
        isTyping = false;
        choosing = false;
        closing = false;
        ClearButtons();
        SetRinging(false);

        if (visuals != null)
        {
            if (visuals.dimButton != null) visuals.dimButton.onClick.RemoveListener(OnClick);
            if (visuals.skipButton != null)
            {
                visuals.skipButton.onClick.RemoveListener(Skip);
                visuals.skipButton.gameObject.SetActive(true);
            }
            if (speakerText != null && originalSpeaker != null) speakerText.text = originalSpeaker;
            if (visuals.overlay != null) visuals.overlay.SetActive(false);
            if (visuals.phone != null)
            {
                Canvas pc = visuals.phone.GetComponent<Canvas>();
                if (pc != null) DestroyImmediate(pc);
                PhoneTutorial.RefreshTexts(visuals.phone);
            }
        }

        bool wasRunning = IsRunning;
        IsRunning = false;
        playing = false;
        if (wasRunning) Debug.Log("전화 종료");
        Action done = onDone;
        onDone = null;
        if (done != null) done();
        if (Finished != null) Finished();
    }

    void SetRinging(bool on)
    {
        if (on && ringRoutine == null) ringRoutine = StartCoroutine(Ring());
        if (!on && ringRoutine != null)
        {
            StopCoroutine(ringRoutine);
            ringRoutine = null;
            if (visuals.phone != null) visuals.phone.localRotation = Quaternion.identity;
        }
    }

    IEnumerator Ring()
    {
        RectTransform phone = visuals.phone;
        while (true)
        {
            float t = 0f;
            while (t < 0.6f)
            {
                t += Time.deltaTime;
                phone.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * visuals.ringSpeed) * visuals.ringAngle);
                yield return null;
            }
            phone.localRotation = Quaternion.identity;
            yield return new WaitForSeconds(0.4f);
        }
    }
}
