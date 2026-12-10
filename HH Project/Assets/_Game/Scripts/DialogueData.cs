using System.Collections.Generic;
using System.Text;
using UnityEngine;

// 대화 노드 1개 = HH_dialog_data.csv 1행 (GDD v1.3 §8 dialog_data.csv 컬럼 구조)
// dialog_id : 대화 트리 ID (NPC CSV의 dialog_tree_id와 같은 값)
// seq       : 트리 안에서의 노드 번호. 첫 노드는 1
// choice_N / choice_N_next : 선택지 문장 / 고르면 이동할 seq
//   선택지 문장이 하나도 없고 choice_1_next만 있으면 → 클릭 시 그 seq로 자동 진행 (인사 단계 등)
//   선택지도 next도 없으면 → 대화 끝
public class DialogueNode
{
    public string dialogId;
    public int npcId;
    public int seq;
    public string speaker;
    public string text;
    public List<string> choices = new List<string>();
    public List<int> choiceNext = new List<int>();
    public int autoNext = -1;           // 선택지 없는 노드의 다음 seq (-1 = 없음)
    public bool yeomgyeongTrigger;

    public bool HasChoices => choices.Count > 0;
}

public static class DialogueDatabase
{
    const string FileName = "HH_dialog_data";
    const int MaxChoices = 3;

    static Dictionary<string, Dictionary<int, DialogueNode>> trees;

    public static Dictionary<int, DialogueNode> GetTree(string dialogId)
    {
        if (trees == null) Load();
        if (!string.IsNullOrEmpty(dialogId) && trees.TryGetValue(dialogId, out var tree)) return tree;
        return null;
    }

    static void Load()
    {
        trees = new Dictionary<string, Dictionary<int, DialogueNode>>();
        TextAsset csv = Resources.Load<TextAsset>(FileName);
        if (csv == null) { Debug.LogError("대화 CSV 못 찾음: Resources/" + FileName); return; }

        List<List<string>> rows = ParseCsv(csv.text);
        if (rows.Count == 0) return;

        List<string> header = rows[0];
        int Col(string name)
        {
            for (int i = 0; i < header.Count; i++)
                if (header[i].Trim().Trim('﻿') == name) return i;
            return -1;
        }
        string Get(List<string> r, int c) => (c >= 0 && c < r.Count) ? r[c].Trim() : "";

        int cId = Col("dialog_id"), cNpc = Col("npc_id"), cSeq = Col("seq"), cSpeaker = Col("speaker"),
            cText = Col("text"), cTrigger = Col("yeomgyeong_trigger");

        for (int i = 1; i < rows.Count; i++)
        {
            var r = rows[i];
            string id = Get(r, cId);
            if (string.IsNullOrEmpty(id)) continue;
            if (!int.TryParse(Get(r, cSeq), out int seq)) { Debug.LogWarning("대화 seq 숫자 아님: " + string.Join(",", r)); continue; }

            var node = new DialogueNode
            {
                dialogId = id,
                seq = seq,
                speaker = Get(r, cSpeaker),
                text = Get(r, cText),
            };
            int.TryParse(Get(r, cNpc), out node.npcId);
            string trig = Get(r, cTrigger).ToUpperInvariant();
            node.yeomgyeongTrigger = trig == "TRUE" || trig == "1" || trig == "Y";

            for (int n = 1; n <= MaxChoices; n++)
            {
                string choice = Get(r, Col("choice_" + n));
                bool hasNext = int.TryParse(Get(r, Col("choice_" + n + "_next")), out int next);
                if (!string.IsNullOrEmpty(choice))
                {
                    node.choices.Add(choice);
                    node.choiceNext.Add(hasNext ? next : -1);
                }
                else if (n == 1 && hasNext)
                {
                    node.autoNext = next;
                }
            }

            if (!trees.TryGetValue(id, out var tree)) trees[id] = tree = new Dictionary<int, DialogueNode>();
            tree[seq] = node;
        }
    }

    // 큰따옴표로 감싼 칸(쉼표·줄바꿈 포함 가능)을 지원하는 CSV 파서. 엑셀에서 저장한 CSV도 읽을 수 있다.
    public static List<List<string>> ParseCsv(string text)
    {
        var rows = new List<List<string>>();
        var row = new List<string>();
        var field = new StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < text.Length; i++)
        {
            char ch = text[i];
            if (inQuotes)
            {
                if (ch == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; }
                    else inQuotes = false;
                }
                else field.Append(ch);
            }
            else if (ch == '"') inQuotes = true;
            else if (ch == ',') { row.Add(field.ToString()); field.Clear(); }
            else if (ch == '\r') { }
            else if (ch == '\n')
            {
                row.Add(field.ToString()); field.Clear();
                rows.Add(row); row = new List<string>();
            }
            else field.Append(ch);
        }
        if (field.Length > 0 || row.Count > 0) { row.Add(field.ToString()); rows.Add(row); }
        return rows;
    }
}
