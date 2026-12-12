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
    public string dialog_tree_id;           // 대화 ID (HH_dialog_v2.csv의 dialog_id)
    public int personality;                 // 성향 번호 1~8 (기획서 §5.4.7 표 2, HH_personality_data.csv)
    public string difficulty;               // 난이도 (쉬움 / 보통 / 어려움)
    public string appearance;               // 겉모습 태그 (예: 파란머리). 서류에는 안 나온다. 외부인 청탁 대상 찾기용

    // 정답 (GDD v1.3 §2.8 true_verdict). 플레이어에게 비공개.
    // CSV에 값이 없으면 hasTrueVerdict = false → 판정해도 업보 변화 없음.
    public bool hasTrueVerdict;
    public Verdict trueVerdict;

}
