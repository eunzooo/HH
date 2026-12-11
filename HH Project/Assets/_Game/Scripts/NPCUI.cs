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

    private int currentIndex = 0;
    private List<int> npcIdList = new List<int>();


    public RectTransform portraitTransform;

    public float moveDistance = 500f;
    public float moveDuration = 0.5f;

    private Vector2 originalPos;

    private NPCData currentNpc;
    private bool isMoving; // 이동 중 버튼 중복 입력 방지 (업보 중복 반영 방지)


    void Start()
    {
        npcIdList = new List<int>(csvLoader.npcDict.Keys);

        originalPos = portraitTransform.anchoredPosition;

        // Day 1 전화기 튜토리얼이 있으면 첫 망자의 대화는 튜토리얼이 끝난 뒤 시작
        bool waitTutorial = tutorial != null && tutorial.WillRun;
        holdDialogue = waitTutorial;
        ShowNPC(npcIdList[currentIndex]);
        if (waitTutorial)
        {
            tutorial.Finished += () =>
            {
                holdDialogue = false;
                if (dialogue != null && currentNpc != null) dialogue.StartDialogue(currentNpc);
            };
        }
    }

    public PhoneTutorial tutorial;          // Day 1 전화기 튜토리얼
    private bool holdDialogue;

    public void ShowNPC(int id)
    {
        NPCData npc = csvLoader.GetNPC(id);

        if (npc == null) return;

        currentNpc = npc;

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
    public void ShowRandomNPC()
    {
        if (npcIdList.Count == 0) return;

        currentIndex = Random.Range(0, npcIdList.Count);
        ShowNPC(npcIdList[currentIndex]);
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
        if (isMoving) return;
        if (dialogue != null && !dialogue.CanJudge) return; // 인사 단계 등 판정 불가 상태

        if (GameManager.Instance != null)
            GameManager.Instance.ApplyVerdict(currentNpc, verdict);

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

        ShowRandomNPC();

        // 위치 초기화
        portraitTransform.anchoredPosition = originalPos;
        isMoving = false;
    }
}