using UnityEngine;
using System.Collections.Generic;

public class CSVLoader : MonoBehaviour
{
    public Dictionary<int, NPCData> npcDict = new Dictionary<int, NPCData>();

    void Awake()
    {
        LoadCSV();
    }

    void LoadCSV()
    {
        TextAsset csvFile = Resources.Load<TextAsset>("HH_npc_data");

        if (csvFile == null)
        {
            Debug.LogError("CSV 파일 못 찾음");
            return;
        }

        string[] lines = csvFile.text.Split(new[] { "\r\n", "\n" }, System.StringSplitOptions.None);

        //Debug.Log("총 줄 수: " + lines.Length);

        // 추가 컬럼은 헤더 이름으로 찾는다 (없으면 -1)
        int verdictCol = FindColumn(lines[0], "true_verdict");
        int ageCol = FindColumn(lines[0], "age");
        int dialogCol = FindColumn(lines[0], "dialog_tree_id");

        for (int i = 1; i < lines.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(lines[i])) continue;

            //Debug.Log("원본 줄: " + lines[i]);

            string[] data = lines[i].Split(','); 

            //Debug.Log("분리 개수: " + data.Length);

            for (int j = 0; j < data.Length; j++)
                data[j] = data[j].Trim();

            if (data.Length < 8)
            {
                Debug.LogWarning("데이터 부족: " + lines[i]);
                continue;
            }

            NPCData npc = new NPCData()
            {
                name = data[0],
                id = int.Parse(data[1]),
                job = data[2],
                cause_of_death = data[3],
                criminal_history = data[4].Split('|'),
                preceding_history = data[5].Split('|'),
                note = data[6],
                portrait = Resources.Load<Sprite>("Images/" + data[7])
            };

            if (verdictCol >= 0 && verdictCol < data.Length)
                ParseVerdict(npc, data[verdictCol]);

            if (ageCol >= 0 && ageCol < data.Length && int.TryParse(data[ageCol], out int age))
                npc.age = age;

            if (dialogCol >= 0 && dialogCol < data.Length)
                npc.dialog_tree_id = data[dialogCol];

            npcDict[npc.id] = npc;
        }

        //Debug.Log("NPC 로드 완료: " + npcDict.Count);
    }
    int FindColumn(string headerLine, string columnName)
    {
        string[] headers = headerLine.Trim('\uFEFF').Split(',');
        for (int i = 0; i < headers.Length; i++)
            if (headers[i].Trim() == columnName) return i;
        return -1;
    }

    // HEAVEN / HELL 만 정답으로 인정. 빈 칸·그 외 값은 정답 미지정.
    void ParseVerdict(NPCData npc, string value)
    {
        string v = value.Trim().ToUpperInvariant();
        if (v == "HEAVEN") { npc.hasTrueVerdict = true; npc.trueVerdict = Verdict.Heaven; }
        else if (v == "HELL") { npc.hasTrueVerdict = true; npc.trueVerdict = Verdict.Hell; }
        else if (v.Length > 0) Debug.LogWarning("true_verdict 값 인식 불가 (" + npc.name + "): " + value);
    }

    public NPCData GetNPC(int id)
    {
        if (npcDict.TryGetValue(id, out NPCData npc))
            return npc;

        Debug.LogWarning("NPC 없음: " + id);
        return null;
    }
}
