using UnityEngine;
using UnityEngine.UI;

[System.Serializable]
public class NPCData
{
    public string name;
    public int id;
    public int age;
    public string job;
    public string cause_of_death;           // 사인
    public string[] criminal_history;       // 범죄 이력
    public string[] preceding_history;      // 선행 이력
    public string note;                     // 비고
    public Sprite portrait;                 // 초상화
    public string dialog_tree_id;           // 대화 트리 ID (GDD §2.8, HH_dialog_data.csv의 dialog_id)

    // 정답 (GDD v1.3 §2.8 true_verdict). 플레이어에게 비공개.
    // CSV에 값이 없으면 hasTrueVerdict = false → 판정해도 업보 변화 없음.
    public bool hasTrueVerdict;
    public Verdict trueVerdict;

}