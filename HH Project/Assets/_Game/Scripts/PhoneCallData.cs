using System.Collections.Generic;
using UnityEngine;

// 근무 중 전화 1통 = Resources/HH_phone_data.csv 1행 (기획서 §5.4.5, §7, §8.4, §9.2)
// - 상사들(심판부장·신·악마)의 청탁을 근무 중 전화로 받는다. 망자와 대화 중이 아닐 때만 (업무 시작 전 / 판정 직후).
// - 신·악마는 외부인(휴게실)이 아니다. 수락한 청탁은 외부인 청탁처럼 포스트잇에 붙는다.
// - 칸 안에는 쉼표를 쓰지 않는다. 대사(lines)와 업보 값은 '|'로 나눈다.
//   condition : 이행 조건. "judged>=3", "heaven>=2", "hell>=2" 형식 (여러 개는 '&'로 묶음). 그날 분류 결과로 판정
//   accept_karma_ok / accept_karma_fail / reject_karma : "신:5|악마:-5" 형식. "상사경고:1" = 상사 경고 1회. 0이나 빈 칸은 변화 없음
//   ❓ 조건·수치·대사는 모두 임시값 (memo 칸 참고)
public class PhoneCallData
{
    public string callId;
    public int day;
    public string caller;        // 상사 / 신 / 악마
    public string speaker;       // 말풍선에 표시할 이름 (비우면 caller)
    public string ringName;      // 울리는 동안 표시할 이름 (CSV ring_name, 비우면 speaker. 신·악마는 "???")
    public string kind;          // order / request
    public string timing;        // 지금은 day_start만 사용
    public List<string> lines = new List<string>();
    public string noteText;      // 포스트잇 설명
    public string condition;
    public List<KarmaDelta> acceptOk = new List<KarmaDelta>();
    public List<KarmaDelta> acceptFail = new List<KarmaDelta>();
    public List<KarmaDelta> reject = new List<KarmaDelta>();
    // "상사경고:1" → 상사 경고(해고 +) 횟수. 업보 칸에 같이 적는다
    public int warnOk, warnFail, warnReject;
    public string acceptLine;
    public string rejectLine;
    public int durationDays = 1; // 이행 기간 (일). 받은 Day부터 센다

    // 전화가 오는 때: day_start = 첫 망자 전, after_soul_N = 그날 N번째 판정 직후 (다음 망자 대화 전)
    public bool Matches(string when) { return (string.IsNullOrEmpty(timing) ? "day_start" : timing) == when; }

    // 같은 전화의 복사본 (심판부장 아침 전화에 청탁을 합칠 때 대사만 바꿔 쓴다)
    public PhoneCallData Clone()
    {
        var c = (PhoneCallData)MemberwiseClone();
        c.lines = new List<string>(lines);
        return c;
    }
}

public static class PhoneCallDatabase
{
    const string FileName = "HH_phone_data";
    static List<PhoneCallData> list;

    public static List<PhoneCallData> All
    {
        get { if (list == null) Load(); return list; }
    }

    // 그 Day, 그 때(day_start / after_soul_N)에 걸려 올 전화 중 아직 안 받은 첫 번째
    public static PhoneCallData GetFor(int day, string when, List<string> handled)
    {
        foreach (PhoneCallData c in All)
            if (c.day == day && c.Matches(when) && (handled == null || !handled.Contains(c.callId))) return c;
        return null;
    }

    // 그날 업무 시작에 올 특정 발신자(심판부장)의 전화
    public static PhoneCallData GetFromCaller(int day, string caller, List<string> handled)
    {
        foreach (PhoneCallData c in All)
            if (c.day == day && c.Matches("day_start") && c.caller == caller && (handled == null || !handled.Contains(c.callId))) return c;
        return null;
    }

    const string WarnToken = "상사경고";

    // "신:-5|상사경고:1" → 업보 목록 + 상사 경고 횟수
    static List<KarmaDelta> ParseEffects(string value, string id, out int warnings)
    {
        warnings = 0;
        var rest = new List<string>();
        foreach (string part in value.Split('|'))
        {
            string p = part.Trim();
            if (p.StartsWith(WarnToken))
            {
                int n;
                string[] kv = p.Split(':');
                warnings += (kv.Length == 2 && int.TryParse(kv[1].Trim(), out n)) ? n : 1;
            }
            else if (p.Length > 0) rest.Add(p);
        }
        return OutsiderDatabase.ParseKarma(string.Join("|", rest.ToArray()), id);
    }

    public static PhoneCallData Get(string callId)
    {
        foreach (PhoneCallData c in All)
            if (c.callId == callId) return c;
        return null;
    }

    static void Load()
    {
        list = new List<PhoneCallData>();
        TextAsset csv = Resources.Load<TextAsset>(FileName);
        if (csv == null) { Debug.LogWarning("전화 CSV 없음: Resources/" + FileName + ".csv"); return; }

        List<List<string>> rows = DialogueDatabase.ParseCsv(csv.text);
        if (rows.Count == 0) return;

        List<string> header = rows[0];
        int Col(string name)
        {
            for (int i = 0; i < header.Count; i++)
                if (header[i].Trim().Trim('﻿') == name) return i;
            return -1;
        }
        string Get(List<string> r, string name)
        {
            int c = Col(name);
            return (c >= 0 && c < r.Count) ? r[c].Trim() : "";
        }

        for (int i = 1; i < rows.Count; i++)
        {
            var r = rows[i];
            string id = Get(r, "call_id");
            if (string.IsNullOrEmpty(id)) continue;

            var c = new PhoneCallData
            {
                callId = id,
                caller = Get(r, "caller"),
                speaker = Get(r, "speaker"),
                ringName = Get(r, "ring_name"),
                kind = Get(r, "kind").ToLowerInvariant(),
                timing = Get(r, "timing"),
                noteText = Get(r, "note_text"),
                condition = Get(r, "condition"),
                acceptLine = Get(r, "accept_line"),
                rejectLine = Get(r, "reject_line"),
            };
            if (string.IsNullOrEmpty(c.speaker)) c.speaker = c.caller;
            c.acceptOk = ParseEffects(Get(r, "accept_karma_ok"), id, out c.warnOk);
            c.acceptFail = ParseEffects(Get(r, "accept_karma_fail"), id, out c.warnFail);
            c.reject = ParseEffects(Get(r, "reject_karma"), id, out c.warnReject);
            int.TryParse(Get(r, "day"), out c.day);
            if (!int.TryParse(Get(r, "duration_days"), out c.durationDays) || c.durationDays < 1) c.durationDays = 1;
            foreach (string line in Get(r, "lines").Split('|'))
                if (line.Trim().Length > 0) c.lines.Add(line.Trim().Replace("\\n", "\n"));
            list.Add(c);
        }
    }

    // "judged>=3&heaven>=1" → 오늘 결과로 판정. 빈 조건은 항상 이행으로 본다.
    public static bool CheckCondition(string condition, int judged, int heaven, int hell)
    {
        if (string.IsNullOrEmpty(condition)) return true;
        foreach (string part in condition.Split('&'))
        {
            string p = part.Trim().Replace(" ", "");
            if (p.Length == 0) continue;
            string[] ops = { ">=", "<=", "==", ">", "<" };
            string op = null;
            int at = -1;
            foreach (string o in ops)
            {
                at = p.IndexOf(o);
                if (at > 0) { op = o; break; }
            }
            int target;
            if (op == null || !int.TryParse(p.Substring(at + op.Length), out target))
            {
                Debug.LogWarning("전화 조건 인식 불가: " + p);
                continue;
            }
            string key = p.Substring(0, at).ToLowerInvariant();
            int value;
            if (key == "judged") value = judged;
            else if (key == "heaven") value = heaven;
            else if (key == "hell") value = hell;
            else { Debug.LogWarning("전화 조건 항목 인식 불가: " + key); continue; }

            bool ok = op == ">=" ? value >= target
                    : op == "<=" ? value <= target
                    : op == "==" ? value == target
                    : op == ">" ? value > target
                    : value < target;
            if (!ok) return false;
        }
        return true;
    }

    // 판정할수록 커지기만 하는 조건(>=, >)이면 기간 중 달성한 순간 바로 이행으로 본다.
    // <=, ==, < 가 섞이면 마감일 업무 종료 때까지 기다린다.
    public static bool CanFulfillEarly(string condition)
    {
        if (string.IsNullOrEmpty(condition)) return false;
        string c = condition.Replace(">=", "").Replace(">", "");
        return c.IndexOf('<') < 0 && c.IndexOf("==") < 0;
    }
}
