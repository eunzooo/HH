using System.Collections.Generic;
using UnityEngine;

// 개편된 대화 데이터 (기획서 §5.4, 2026-12-12 개편)
// Resources/HH_dialog_v2.csv 한 망자(dialog_id)의 대본.
//   step = greet / q1~q4 / final / mirror / evidence
//   kind = greet_N / question / reply / final / scene_N / evidence_q / evidence_reply
//   question_type = 추궁 · 동조 · 사실확인 · 침묵
//   group = taboo(그 성향에게 하면 안 되는 질문 묶음 → 비협조 지문) / normal, final 줄은 경계심 구간(0-30 등)
public enum QuestionType
{
    Press = 0,      // 추궁하기
    Sympathy = 1,   // 동조하기
    FactCheck = 2,  // 사실확인
    Silence = 3     // 침묵
}

public static class QuestionTypes
{
    public const int Count = 4;
    static readonly string[] names = { "추궁", "동조", "사실확인", "침묵" };

    public static string Name(QuestionType t) { return names[(int)t]; }
    public static string Name(int i) { return names[i]; }

    public static bool TryParse(string text, out int index)
    {
        text = (text ?? "").Trim();
        for (int i = 0; i < names.Length; i++)
            if (names[i] == text || text == names[i] + "하기") { index = i; return true; }
        index = -1;
        return false;
    }
}

public class QuestionStep
{
    public string[] questions = new string[QuestionTypes.Count];   // 유형별 질문 문장 (같은 유형도 턴마다 다름)
    public bool[] taboo = new bool[QuestionTypes.Count];           // 이 유형이 금기 묶음인지
    public string tabooReply;                                        // 금기 묶음을 골랐을 때 지문
    public string normalReply;                                       // 나머지 묶음을 골랐을 때 지문
}

public class DialogueScript
{
    public string dialogId;
    public List<string> greet = new List<string>();
    public List<QuestionStep> steps = new List<QuestionStep>();
    public string[] finals = new string[4];                 // 경계심 구간 0~30 / 30~50 / 50~70 / 70~100
    public List<string> mirrorScenes = new List<string>();  // 업경 컷신 장면 (지금은 글로 표시)
    public string evidenceQuestion;                         // 증거 제시 (플레이어)
    public string evidenceReply;                            // 증거 제시 전용 지문

    public QuestionStep GetStep(int index)
    {
        if (steps.Count == 0) return null;
        if (index >= steps.Count) index = steps.Count - 1;   // 대본보다 질문 한도가 길면 마지막 턴 대사를 다시 쓴다
        return steps[index];
    }

    // 최종 경계심 구간 (경계값 30·50·70은 협조 정도가 높은 쪽 구간)
    public static int AlertRange(float alert)
    {
        if (alert <= 30f) return 0;
        if (alert <= 50f) return 1;
        if (alert <= 70f) return 2;
        return 3;
    }

    public static string RangeLabel(int range)
    {
        switch (range)
        {
            case 0: return "0~30 모든 사실을 말함";
            case 1: return "30~50 조금 숨김";
            case 2: return "50~70 핵심만 숨김";
            default: return "70~100 입을 닫음";
        }
    }
}

public static class DialogueScriptDatabase
{
    const string FileName = "HH_dialog_v2";
    static Dictionary<string, DialogueScript> scripts;

    public static DialogueScript Get(string dialogId)
    {
        if (scripts == null) Load();
        DialogueScript s;
        if (!string.IsNullOrEmpty(dialogId) && scripts.TryGetValue(dialogId, out s)) return s;
        return null;
    }

    static void Load()
    {
        scripts = new Dictionary<string, DialogueScript>();
        TextAsset csv = Resources.Load<TextAsset>(FileName);
        if (csv == null) { Debug.LogError("대화 CSV 못 찾음: Resources/" + FileName); return; }

        List<List<string>> rows = DialogueDatabase.ParseCsv(csv.text);
        if (rows.Count == 0) return;
        List<string> header = rows[0];
        System.Func<string, int> col = name =>
        {
            for (int i = 0; i < header.Count; i++)
                if (header[i].Trim().Trim('﻿') == name) return i;
            return -1;
        };
        int cId = col("dialog_id"), cStep = col("step"), cKind = col("kind"),
            cType = col("question_type"), cGroup = col("group"), cText = col("text");

        for (int r = 1; r < rows.Count; r++)
        {
            List<string> row = rows[r];
            string id = Get(row, cId);
            if (string.IsNullOrEmpty(id)) continue;
            DialogueScript s;
            if (!scripts.TryGetValue(id, out s)) { s = new DialogueScript { dialogId = id }; scripts[id] = s; }

            string step = Get(row, cStep).ToLowerInvariant();
            string kind = Get(row, cKind).ToLowerInvariant();
            string group = Get(row, cGroup).ToLowerInvariant();
            string text = Get(row, cText);

            if (step == "greet") s.greet.Add(text);
            else if (step.Length > 1 && step[0] == 'q')
            {
                int n;
                if (!int.TryParse(step.Substring(1), out n) || n < 1) { Debug.LogWarning("대화 step 인식 불가: " + step); continue; }
                while (s.steps.Count < n) s.steps.Add(new QuestionStep());
                QuestionStep q = s.steps[n - 1];
                if (kind == "question")
                {
                    int t;
                    if (!QuestionTypes.TryParse(Get(row, cType), out t)) { Debug.LogWarning("질문 유형 인식 불가: " + Get(row, cType)); continue; }
                    q.questions[t] = text;
                    q.taboo[t] = group == "taboo";
                }
                else if (kind == "reply")
                {
                    if (group == "taboo") q.tabooReply = text; else q.normalReply = text;
                }
            }
            else if (step == "final")
            {
                int range = RangeIndex(group);
                if (range >= 0) s.finals[range] = text;
            }
            else if (step == "mirror") s.mirrorScenes.Add(text);
            else if (step == "evidence")
            {
                if (kind == "evidence_q") s.evidenceQuestion = text;
                else s.evidenceReply = text;
            }
        }
    }

    static int RangeIndex(string g)
    {
        switch (g.Replace("~", "-").Replace(" ", ""))
        {
            case "0-30": return 0;
            case "30-50": return 1;
            case "50-70": return 2;
            case "70-100": return 3;
            default: return -1;
        }
    }

    static string Get(List<string> r, int c) { return (c >= 0 && c < r.Count) ? r[c].Trim() : ""; }
}

// 성향별 경계심 값 (Resources/HH_personality_data.csv). 수치는 기획 미정이라 임시값이며 CSV에서 바꾼다.
public class PersonalityData
{
    public int id;
    public string name;
    public float startAlert = 50f;                               // 기본 경계심
    public float[] questionDelta = new float[QuestionTypes.Count]; // 질문 유형별 경계심 변화
    public float mirrorDelta;                                    // 업경 사용 시 변화
    public float evidenceDelta;                                  // 증거 제시 시 변화
}

public static class PersonalityDatabase
{
    const string FileName = "HH_personality_data";
    static Dictionary<int, PersonalityData> table;

    public static PersonalityData Get(int id)
    {
        if (table == null) Load();
        PersonalityData p;
        if (table.TryGetValue(id, out p)) return p;
        Debug.LogWarning("성향 데이터 없음: " + id + " → 기본값(경계심 50, 변화 0) 사용");
        p = new PersonalityData { id = id, name = "미지정" };
        table[id] = p;
        return p;
    }

    static void Load()
    {
        table = new Dictionary<int, PersonalityData>();
        TextAsset csv = Resources.Load<TextAsset>(FileName);
        if (csv == null) { Debug.LogError("성향 CSV 못 찾음: Resources/" + FileName); return; }
        List<List<string>> rows = DialogueDatabase.ParseCsv(csv.text);
        if (rows.Count == 0) return;
        List<string> header = rows[0];
        System.Func<string, int> col = name =>
        {
            for (int i = 0; i < header.Count; i++)
                if (header[i].Trim().Trim('﻿') == name) return i;
            return -1;
        };
        int cId = col("personality_id"), cName = col("name"), cStart = col("start_alert"),
            cMirror = col("mirror_delta"), cEvidence = col("evidence_delta");
        int[] cDelta = new int[QuestionTypes.Count];
        for (int t = 0; t < QuestionTypes.Count; t++) cDelta[t] = col("delta_" + QuestionTypes.Name(t));

        for (int r = 1; r < rows.Count; r++)
        {
            List<string> row = rows[r];
            int id;
            if (!int.TryParse(Get(row, cId), out id)) continue;
            PersonalityData p = new PersonalityData { id = id, name = Get(row, cName) };
            p.startAlert = Num(row, cStart, 50f);
            for (int t = 0; t < QuestionTypes.Count; t++) p.questionDelta[t] = Num(row, cDelta[t], 0f);
            p.mirrorDelta = Num(row, cMirror, 0f);
            p.evidenceDelta = Num(row, cEvidence, 0f);
            table[id] = p;
        }
    }

    static string Get(List<string> r, int c) { return (c >= 0 && c < r.Count) ? r[c].Trim() : ""; }
    static float Num(List<string> r, int c, float fallback)
    {
        float v;
        return float.TryParse(Get(r, c), System.Globalization.NumberStyles.Float,
                              System.Globalization.CultureInfo.InvariantCulture, out v) ? v : fallback;
    }
}
