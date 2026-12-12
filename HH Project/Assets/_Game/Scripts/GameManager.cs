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

    [Header("대화·업무 규칙 (기획서 §5.4·§6·§9.2, ❓ 표시는 임시값)")]
    public DialogueBalance dialogueBalance = new DialogueBalance();

    [Header("오늘 업무 기록 (Main 씬 시작 시 초기화)")]
    public int dayQuestionCount;      // 판정한 망자에게 쓴 질문 수 합계 (하루 한도 8)
    public int dayJudgedCount;        // 오늘 판정한 망자 수
    public int dayMirrorUses;         // 오늘 업경을 쓴 망자 수
    public bool dayLazy;              // 오늘 질문 2회 전 판정이 있었는지
    public int dayHeavenCount;        // 오늘 천국으로 보낸 망자 수 (전화 청탁 이행 판정용)
    public int dayHellCount;          // 오늘 지옥으로 보낸 망자 수
    bool dayEvaluated;

    [Header("누적 기록 (저장됨)")]
    public int misjudgeCount;         // 오판정 횟수 (N번마다 해고 +)
    public int bossWarningCount;      // 상사 경고 횟수 (업경 의존 등)
    public List<bool> mirrorUsedByDay = new List<bool>(); // Day별 업경 사용 여부 (3일 점검용)
    public List<BossWarningRecord> warningLog = new List<BossWarningRecord>(); // 상사 경고 기록 (이유·Day·전화로 알렸는지). 다음 근무일 시작에 심판부장 전화로 알린다
    public List<int> usedSoulIds = new List<int>(); // 이번 회차에 이미 판정한 망자 id (기획서 §11.1: 한 회차에 같은 망자 재등장 없음)
    public List<VerdictRecord> verdictLog = new List<VerdictRecord>(); // Day별 판정 기록 (판정 정정 요청 전화: 전날 잘못 보낸 망자)

    public bool DayQuestionLimitReached { get { return dayQuestionCount >= dialogueBalance.dailyQuestionLimit; } }
    public bool DaySoulLimitReached { get { return dialogueBalance.maxSoulsPerDay > 0 && dayJudgedCount >= dialogueBalance.maxSoulsPerDay; } }

    [Header("휴게실 (로드맵 2-9)")]
    public List<AcceptedRequest> acceptedRequests = new List<AcceptedRequest>(); // 수락한 청탁 → 휴게실 게시판
    public int lastOutsiderHandledDay = 0;   // 외부인 청탁을 처리한 마지막 Day (같은 Day 중복 처리 방지)

    [Header("근무 중 전화 (심판부장·신·악마 청탁, HH_phone_data.csv)")]
    public List<string> handledCallIds = new List<string>(); // 이미 받은 전화 (같은 전화가 다시 울리지 않게)
    // 수락한 청탁은 acceptedRequests에 함께 들어가 포스트잇에 붙는다 (callId가 있는 항목)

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
            handledCallIds = new List<string>(handledCallIds),
            misjudgeCount = misjudgeCount,
            bossWarningCount = bossWarningCount,
            mirrorUsedByDay = new List<bool>(mirrorUsedByDay),
            warningLog = new List<BossWarningRecord>(warningLog),
            usedSoulIds = new List<int>(usedSoulIds),
            verdictLog = new List<VerdictRecord>(verdictLog),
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
        handledCallIds = data.handledCallIds != null ? new List<string>(data.handledCallIds) : new List<string>();
        misjudgeCount = data.misjudgeCount;
        bossWarningCount = data.bossWarningCount;
        mirrorUsedByDay = data.mirrorUsedByDay != null ? new List<bool>(data.mirrorUsedByDay) : new List<bool>();
        warningLog = data.warningLog != null ? new List<BossWarningRecord>(data.warningLog) : new List<BossWarningRecord>();
        usedSoulIds = data.usedSoulIds != null ? new List<int>(data.usedSoulIds) : new List<int>();
        verdictLog = data.verdictLog != null ? new List<VerdictRecord>(data.verdictLog) : new List<VerdictRecord>();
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
        handledCallIds.Clear();
        misjudgeCount = 0;
        bossWarningCount = 0;
        mirrorUsedByDay.Clear();
        warningLog.Clear();
        usedSoulIds.Clear();
        verdictLog.Clear();
        lastEnding = null;
        Debug.Log("새 게임: Day 1, 업보 수치 초기화");
    }

    // 판정 버튼 → 업보 수치 반영 (로드맵 1-3, 1-4)
    public void ApplyVerdict(NPCData npc, Verdict playerVerdict)
    {
        if (npc == null) return;

        // 전화 청탁 이행 판정용 (정답 유무와 상관없이 플레이어가 보낸 쪽을 센다)
        if (playerVerdict == Verdict.Heaven) dayHeavenCount++;
        else if (playerVerdict == Verdict.Hell) dayHellCount++;

        if (!npc.hasTrueVerdict)
        {
            // 정답 미지정(회색지대 NPC 포함 미기획) → 업보 변화 없음
            Debug.LogWarning("Day " + currentDay + " 판정: " + npc.name + " → " + playerVerdict
                             + " | 정답(true_verdict) 미지정이라 업보 수치 변화 없음");
            return;
        }

        var changes = JudgmentRules.Apply(karma, balance, npc.trueVerdict, playerVerdict);
        bool correct = JudgmentRules.IsCorrect(npc.trueVerdict, playerVerdict);
        verdictLog.Add(new VerdictRecord { day = currentDay, soulId = npc.id, soulName = npc.name, correct = correct });
        if (!correct)
        {
            // 오판정 N번마다 해고 + (기획서 §9.2 해고 규칙 1)
            misjudgeCount++;
            int n = Mathf.Max(1, dialogueBalance.misjudgePerFired);
            if (misjudgeCount % n == 0)
                JudgmentRules.Change(changes, karma, balance, KarmaType.Fired, dialogueBalance.misjudgeFiredAmount);
        }
        Debug.Log("Day " + currentDay + " 판정: " + npc.name + " → " + playerVerdict
                  + " (정답 " + npc.trueVerdict + ", " + (correct ? "정답" : "오판정 누적 " + misjudgeCount) + ") | "
                  + JudgmentRules.Describe(changes) + " | " + karma);
    }

    // ── 하루 업무 (기획서 §5.4.5 질문 한도, §9.2 해고 규칙) ──

    // Main 씬 시작 시 (NPCUI) 오늘 기록 초기화
    public void BeginWorkDay()
    {
        dayQuestionCount = 0;
        dayJudgedCount = 0;
        dayMirrorUses = 0;
        dayLazy = false;
        dayHeavenCount = 0;
        dayHellCount = 0;
        dayEvaluated = false;
        // 전날까지 쌓인 상사 경고는 이날 업무 시작에 심판부장 전화로 알린다 (PhoneCall.BeginMorningCall)
    }

    // 망자 한 명 판정 직후 (NPCUI). 질문 수는 판정 뒤에 하루 누적에 더한다.
    public void OnSoulJudged(NPCData npc, int questions, bool usedMirror, int mirrorTiming)
    {
        dayJudgedCount++;
        dayQuestionCount += questions;
        if (npc != null && !usedSoulIds.Contains(npc.id)) usedSoulIds.Add(npc.id);
        string note = "";
        if (questions < dialogueBalance.minQuestionsPerSoul)
        {
            dayLazy = true;
            note += " | 업무태만(질문 " + questions + "회 판정)";
        }
        if (usedMirror)
        {
            dayMirrorUses++;
            // 일찍 쓴 업경을 상사 경고에 어떻게 반영할지는 기획 미정 → 기록만
            note += " | 업경 사용(질문 " + (mirrorTiming + 1) + "회째)";
        }
        Debug.Log("Day " + currentDay + " 판정 완료: " + (npc != null ? npc.name : "?") + " | 질문 " + questions
                  + "회 | 오늘 누적 질문 " + dayQuestionCount + "/" + dialogueBalance.dailyQuestionLimit
                  + " | 오늘 판정 " + dayJudgedCount + "명" + note
                  + (DayQuestionLimitReached ? " | 하루 질문 한도 도달 → 업무 종료" : ""));

        // 전화 청탁 조건을 이번 판정으로 채웠으면 바로 이행 처리 (포스트잇도 바로 사라짐)
        if (CheckPhoneTasksNow())
        {
            RequestNotes notes = FindObjectOfType<RequestNotes>();
            if (notes != null) notes.Refresh();
        }
    }

    // 기간 중인 전화 청탁: (이전 날 누적 + 오늘 수)로 조건을 채웠으면 즉시 이행
    public bool CheckPhoneTasksNow()
    {
        bool any = false;
        foreach (AcceptedRequest req in acceptedRequests)
        {
            if (!req.IsPhone || req.resolved || currentDay < req.StartDay || currentDay > req.EndDay) continue;
            PhoneCallData call = PhoneCallDatabase.Get(req.callId);
            if (call == null || !PhoneCallDatabase.CanFulfillEarly(call.condition)) continue;
            int j = req.progJudged + dayJudgedCount, h = req.progHeaven + dayHeavenCount, l = req.progHell + dayHellCount;
            if (!PhoneCallDatabase.CheckCondition(call.condition, j, h, l)) continue;
            req.progJudged = j; req.progHeaven = h; req.progHell = l;
            ResolvePhoneTask(req, call, true, "즉시 ");
            any = true;
        }
        return any;
    }

    // 분류 업무를 마칠 때 하루 1번: 업무태만 → 해고, 업경 의존 → 상사 경고
    void EvaluateWorkDay()
    {
        if (dayEvaluated) return;
        dayEvaluated = true;
        DialogueBalance d = dialogueBalance;

        EvaluatePhoneTasks();

        bool fewJudged = dayJudgedCount < d.minJudgedPerDay;
        if (dayLazy || fewJudged)
        {
            float applied = karma.Add(KarmaType.Fired, d.lazyFiredAmount, balance.minValue, balance.maxValue);
            Debug.Log("Day " + currentDay + " 업무태만 (" + (dayLazy ? "질문 2회 전 판정 " : "")
                      + (fewJudged ? "판정 " + dayJudgedCount + "명 < " + d.minJudgedPerDay + "명" : "") + ") → 해고 +" + applied);
        }

        if (dayJudgedCount > 0 && dayMirrorUses >= dayJudgedCount * d.mirrorWarningRatio)
        {
            AddBossWarning(BossWarningRecord.MirrorRatio, "하루 망자의 " + (int)(d.mirrorWarningRatio * 100) + "% 이상에게 업경 사용 (" + dayMirrorUses + "/" + dayJudgedCount + ")");
        }

        mirrorUsedByDay.Add(dayMirrorUses > 0);
        int span = Mathf.Max(1, d.mirrorStreakDays);
        if (mirrorUsedByDay.Count % span == 0)
        {
            bool everyDay = true;
            for (int i = mirrorUsedByDay.Count - span; i < mirrorUsedByDay.Count; i++) everyDay &= mirrorUsedByDay[i];
            if (everyDay) AddBossWarning(BossWarningRecord.MirrorStreak, span + "일 동안 매일 업경 사용");
        }
    }

    // 상사 경고 (업경 일찍 사용·업경 의존·상사 지시 위반을 묶음, 기획서 §9.2 해고 규칙 3)
    // reasonCode: BossWarningRecord.MirrorRatio 등 (전화 대사 고르기용), detail: 로그용 설명
    public void AddBossWarning(string reasonCode, string detail)
    {
        bossWarningCount++;
        float applied = karma.Add(KarmaType.Fired, dialogueBalance.warningFiredAmount, balance.minValue, balance.maxValue);
        warningLog.Add(new BossWarningRecord { day = currentDay, reason = reasonCode, detail = detail, total = bossWarningCount });
        Debug.Log("Day " + currentDay + " 상사 경고 " + bossWarningCount + "회: " + detail + " → 해고 +" + applied + " | " + karma
                  + " (다음 근무일 심판부장 전화로 알림)");
    }

    // 아직 전화로 알리지 않은, 오늘 이전에 받은 경고
    public List<BossWarningRecord> UndeliveredWarnings()
    {
        var list = new List<BossWarningRecord>();
        foreach (BossWarningRecord w in warningLog)
            if (!w.delivered && w.day < currentDay) list.Add(w);
        return list;
    }

    // 휴게실 외부인 청탁 수락/거절 → 업보 수치 반영 (로드맵 2-9)
    // 임시 규칙(2026-12-10): 수락 = 이행 보상(reward_karma) 즉시 반영, 거절 = reject_karma 반영.
    // 3-4 청탁 이행 판정이 들어오면 수락 시점에는 반영하지 않고 다음 Day 분류 결과로 판정한다.
    public void ApplyOutsiderChoice(OutsiderData outsider, bool accepted)
    {
        if (outsider == null || lastOutsiderHandledDay == currentDay) return;
        lastOutsiderHandledDay = currentDay;

        // 대상이 있는 청탁(저승사자 파란머리 등)은 결과로 판정: 수락 때는 업보를 주지 않고 이행·불이행 때 준다 (거절은 바로)
        List<KarmaDelta> deltas = accepted ? (outsider.HasTarget ? new List<KarmaDelta>() : outsider.reward) : outsider.reject;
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
                startDay = currentDay + 1,                              // 휴게실 청탁은 다음 Day부터
                endDay = Mathf.Min(currentDay + outsider.durationDays, MaxDay),   // Day 10을 넘기지 않음 ❓
            });
        }

        Debug.Log("Day " + currentDay + " 휴게실: " + outsider.name + " 청탁 " + (accepted ? "수락" : "거절")
                  + " | " + (changes.Count > 0 ? JudgmentRules.Describe(changes) : "업보 변화 없음") + " | " + karma);
    }

    // ── 근무 중 전화 (기획서 §5.4.5·§7·§8.4·§9.2) ──

    // 그 Day에 판정한 망자 수와 잘못 보낸 망자 이름 (판정 정정 요청 전화)
    public List<string> MisjudgedNames(int day, out int judged)
    {
        judged = 0;
        var names = new List<string>();
        foreach (VerdictRecord r in verdictLog)
        {
            if (r.day != day) continue;
            judged++;
            if (!r.correct) names.Add(r.soulName);
        }
        return names;
    }

    // 전화 청탁을 수락/거절했을 때. 거절 업보는 바로 반영, 수락은 포스트잇에 붙이고 그날 업무 종료 때 판정.
    // ── 대상이 있는 휴게실 청탁 (저승사자: 파란머리가 오면 전화로 불러 데려가게 하기, 2026-12-13 은주 결정) ──

    // 오늘 이행할 수 있는 청탁 (기간 안, 아직 결과 없음)
    public AcceptedRequest ActiveTargetRequest(string extId)
    {
        foreach (AcceptedRequest r in acceptedRequests)
            if (r.extId == extId && !r.IsPhone && !r.resolved && !r.hidden && currentDay >= r.StartDay && currentDay <= r.EndDay) return r;
        return null;
    }

    // 저승사자가 대상 망자를 데려감: 판정한 망자로 세지 않는다 (하루 상한·오판·업보·청탁 수 X), 오늘은 업무태만
    public void FulfillTargetRequest(AcceptedRequest req, NPCData soul, int questions)
    {
        req.resolved = true;
        req.fulfilled = true;
        req.hidden = true;                                   // 포스트잇·연락처에서 바로 사라짐
        OutsiderData o = OutsiderDatabase.Get(req.extId);
        List<KarmaChange> changes = o != null ? ApplyDeltas(o.reward) : new List<KarmaChange>();
        if (soul != null && !usedSoulIds.Contains(soul.id)) usedSoulIds.Add(soul.id);   // 다시 나오지 않는다
        dayLazy = true;                                      // 기획: 판정 없이 넘긴 날 = 업무태만 → 업무 종료 때 해고 규칙
        dayQuestionCount += questions;                       // ❓ 이미 한 질문은 하루 질문 수에 더한다 (임시)
        Debug.Log("Day " + currentDay + " " + req.outsiderName + " 청탁 이행: " + (soul != null ? soul.name : "?") + " 데려감 (판정 수에 안 셈, 질문 "
                  + questions + "회 하루 누적에 더함, 업무태만) | " + (changes.Count > 0 ? JudgmentRules.Describe(changes) : "업보 변화 없음") + " | " + karma);
    }

    // 마감일 저녁 휴게실: 기한까지 이행하지 못한 대상 청탁
    public List<AcceptedRequest> DueFailedTargetRequests()
    {
        var list = new List<AcceptedRequest>();
        foreach (AcceptedRequest r in acceptedRequests)
        {
            if (r.IsPhone || r.resolved || r.hidden || currentDay < r.EndDay) continue;
            OutsiderData o = OutsiderDatabase.Get(r.extId);
            if (o != null && o.HasTarget) list.Add(r);
        }
        return list;
    }

    public void FailTargetRequest(AcceptedRequest req)
    {
        req.resolved = true;
        req.fulfilled = false;
        req.hidden = true;                                   // 불이행 장면을 본 뒤 포스트잇·연락처에서 사라짐
        OutsiderData o = OutsiderDatabase.Get(req.extId);
        List<KarmaChange> changes = o != null ? ApplyDeltas(o.penalty) : new List<KarmaChange>();
        Debug.Log("Day " + currentDay + " 휴게실: " + req.outsiderName + " 청탁 불이행 (기한 Day " + req.EndDay + ") | "
                  + (changes.Count > 0 ? JudgmentRules.Describe(changes) : "업보 변화 없음") + " | " + karma);
    }

    public void ApplyPhoneChoice(PhoneCallData call, bool accepted)
    {
        if (call == null) return;
        if (!handledCallIds.Contains(call.callId)) handledCallIds.Add(call.callId);

        if (!accepted)
        {
            List<KarmaChange> changes = ApplyDeltas(call.reject);
            Debug.Log("Day " + currentDay + " 전화: " + call.speaker + " 청탁 거절 | "
                      + (changes.Count > 0 ? JudgmentRules.Describe(changes) : "업보 변화 없음") + " | " + karma);
            for (int i = 0; i < call.warnReject; i++) AddBossWarning(BossWarningRecord.RequestReject, call.speaker + " 청탁 거절: " + call.noteText);
            return;
        }

        acceptedRequests.Add(new AcceptedRequest
        {
            day = currentDay,
            extId = call.callId,
            callId = call.callId,
            kind = call.kind,
            outsiderName = call.caller,
            summary = call.noteText,
            startDay = currentDay,                                      // 전화 청탁은 받은 Day부터
            endDay = Mathf.Min(currentDay + call.durationDays - 1, MaxDay),
        });
        Debug.Log("Day " + currentDay + " 전화: " + call.speaker + " 청탁 수락"
                  + " → 포스트잇 (" + call.noteText + ", 조건 " + call.condition + ")");
    }

    // 오늘 수락한 전화 청탁을 오늘 분류 결과로 판정
    void EvaluatePhoneTasks()
    {
        foreach (AcceptedRequest req in acceptedRequests)
        {
            // 기간 동안 매일 업무 종료 때 그날 수를 더하고, 마감일(또는 Day 10 ❓)에 한 번 판정한다
            if (!req.IsPhone || req.resolved || currentDay < req.StartDay) continue;
            PhoneCallData call = PhoneCallDatabase.Get(req.callId);
            if (call == null) { req.resolved = true; continue; }

            req.progJudged += dayJudgedCount;
            req.progHeaven += dayHeavenCount;
            req.progHell += dayHellCount;
            if (currentDay < req.EndDay && currentDay < MaxDay)
            {
                Debug.Log("Day " + currentDay + " 전화 청탁 진행: " + call.speaker + " '" + call.noteText + "' | 누적 판정 " + req.progJudged
                          + " 천국 " + req.progHeaven + " 지옥 " + req.progHell + " | 마감 Day " + req.EndDay);
                continue;
            }

            bool ok = PhoneCallDatabase.CheckCondition(call.condition, req.progJudged, req.progHeaven, req.progHell);
            ResolvePhoneTask(req, call, ok, "");
        }

        // 휴게실 청탁 중 대상이 없는 것은 마감일 업무 종료 때 포스트잇에서 뺀다 (대상 청탁은 휴게실 불이행 장면에서 뺌)
        foreach (AcceptedRequest req in acceptedRequests)
        {
            if (req.IsPhone || req.hidden || currentDay < req.EndDay) continue;
            OutsiderData o = OutsiderDatabase.Get(req.extId);
            if (o != null && o.HasTarget) continue;
            req.hidden = true;
            Debug.Log("Day " + currentDay + " 휴게실 청탁 기한 끝: " + req.outsiderName + " '" + req.summary + "' → 포스트잇에서 뺌");
        }
    }

    // 전화 청탁 결과 반영 (업보·상사 경고는 여기서 한 번만). 결과가 나면 포스트잇에서 바로 뺀다.
    void ResolvePhoneTask(AcceptedRequest req, PhoneCallData call, bool ok, string when)
    {
        req.resolved = true;
        req.fulfilled = ok;
        req.hidden = true;

        List<KarmaChange> changes = ApplyDeltas(ok ? call.acceptOk : call.acceptFail);
        Debug.Log("Day " + currentDay + " 전화 청탁 " + when + "판정: " + call.speaker
                  + " '" + call.noteText + "' → " + (ok ? "이행" : "불이행")
                  + " (조건 " + call.condition + " | Day " + req.StartDay + "~" + currentDay + " 누적 판정 " + req.progJudged + " 천국 " + req.progHeaven + " 지옥 " + req.progHell + ") | "
                  + (changes.Count > 0 ? JudgmentRules.Describe(changes) : "업보 변화 없음") + " | " + karma);

        // "상사경고:N" (기획서 §9.2 해고 규칙 3). 심판부장 청탁: 불이행·거절 = 상사 경고 누적 (2026-12-13 은주 확정)
        int warns = ok ? call.warnOk : call.warnFail;
        for (int i = 0; i < warns; i++) AddBossWarning(ok ? BossWarningRecord.RequestOk : BossWarningRecord.RequestFail, call.speaker + " 청탁 " + (ok ? "이행" : "불이행") + ": " + call.noteText);
    }

    List<KarmaChange> ApplyDeltas(List<KarmaDelta> deltas)
    {
        List<KarmaChange> changes = new List<KarmaChange>();
        if (deltas == null) return changes;
        foreach (KarmaDelta d in deltas)
        {
            float applied = karma.Add(d.slot, d.amount, balance.minValue, balance.maxValue);
            changes.Add(new KarmaChange { slot = d.slot, amount = applied });
        }
        return changes;
    }

    // 분류 업무 종료 → 휴게실 (Main 씬 업무 종료 버튼에 연결)
    public void OnFinishButton()
    {
        EvaluateWorkDay();
        Debug.Log("Day " + currentDay + " 분류 업무 종료 → 휴게실 | " + karma);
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
