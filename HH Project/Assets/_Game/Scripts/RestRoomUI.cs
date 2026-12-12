using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 직원 휴게실 화면 (GDD v1.3 §3, §7.3 / 로드맵 2-9)
//  - 그날 나올 외부인이 있으면: 등장 → 청탁 대사("▼ 계속") → 수락/거절 → 반응 대사 → 업무 시작 버튼 활성화
//  - 외부인이 없으면(Day 1, Day 10 등): 외부인 연출 없이 게시판 + 업무 시작 버튼만 (2026-12-10 확정)
//  - 청탁 게시판: 지금까지 수락한 청탁 목록 (GameManager.acceptedRequests)
public class RestRoomUI : MonoBehaviour
{
    [Header("상단")]
    public TMP_Text dayText;

    [Header("외부인")]
    public GameObject outsiderRoot;          // 외부인 스프라이트 + 이름 묶음
    public Image outsiderImage;
    public TMP_Text outsiderNameText;        // 이미지 위 임시 이름 표시

    [Header("발화창")]
    public GameObject dialogueRoot;
    public TMP_Text speakerText;
    public TMP_Text lineText;
    public Button continueButton;            // 발화창 전체 클릭 → 다음 대사
    public GameObject continueMark;          // "▼ 계속"

    [Header("선택 버튼")]
    public GameObject choiceRoot;
    public Button acceptButton;
    public Button rejectButton;

    [Header("업무 시작")]
    public Button startButton;

    [Header("청탁 게시판")]
    public RectTransform boardContent;
    public GameObject boardEntryTemplate;    // 비활성 견본 (자식에 TMP_Text)
    public GameObject boardEmptyText;

    [Header("GameManager 없이 씬만 실행할 때 테스트용 Day")]
    public int testDay = 2;

    OutsiderData outsider;
    int lineIndex;
    bool choiceMade;
    readonly List<GameObject> boardEntries = new List<GameObject>();

    GameManager GM => GameManager.Instance;
    int Day => GM != null ? GM.currentDay : testDay;

    void Start()
    {
        if (GM == null) Debug.LogWarning("GameManager가 없어 테스트 Day " + testDay + "로 실행합니다. 업보 수치는 반영되지 않습니다.");

        if (dayText != null) dayText.text = "Day " + Day + "  직원 휴게실";

        continueButton.onClick.AddListener(OnContinue);
        acceptButton.onClick.AddListener(() => OnChoice(true));
        rejectButton.onClick.AddListener(() => OnChoice(false));
        if (boardEntryTemplate != null) boardEntryTemplate.SetActive(false);

        choiceRoot.SetActive(false);

        // 마감일 저녁: 이행하지 못한 대상 청탁(저승사자 파란머리 등)이 있으면 그 외부인이 먼저 나와 한마디 한다
        failQueue = GM != null ? GM.DueFailedTargetRequests() : new List<AcceptedRequest>();
        if (failQueue.Count > 0)
        {
            startButton.interactable = false;
            ShowFailScene();
            RefreshBoard();
            return;
        }
        BeginOutsider();
    }

    void BeginOutsider()
    {
        bool alreadyHandled = GM != null && GM.lastOutsiderHandledDay == Day;
        outsider = alreadyHandled ? null : OutsiderDatabase.GetForDay(Day);

        if (outsider == null || outsider.requestLines.Count == 0)
        {
            // 외부인 없는 날: 등장 연출 없이 게시판만
            outsiderRoot.SetActive(false);
            dialogueRoot.SetActive(false);
            startButton.interactable = true;
        }
        else
        {
            ShowOutsider();
            startButton.interactable = false; // 수락/거절 후 활성화 (GDD §7.3)
        }

        RefreshBoard();
    }

    // ── 청탁 불이행 장면 (2026-12-13 은주 결정) ──
    List<AcceptedRequest> failQueue = new List<AcceptedRequest>();
    bool failMode;

    void ShowFailScene()
    {
        failMode = true;
        AcceptedRequest req = failQueue[0];
        OutsiderData o = OutsiderDatabase.Get(req.extId);
        if (GM != null) GM.FailTargetRequest(req);           // 업보(penalty) 반영, 포스트잇·연락처에서 뺌
        outsiderRoot.SetActive(true);
        dialogueRoot.SetActive(true);
        choiceRoot.SetActive(false);
        string who = o != null ? o.name : req.outsiderName;
        outsiderNameText.text = who + "\n(임시 이미지)";
        speakerText.text = who;
        Sprite s = o == null || string.IsNullOrEmpty(o.sprite) ? null : Resources.Load<Sprite>("Images/" + o.sprite);
        if (s != null) { outsiderImage.sprite = s; outsiderImage.color = Color.white; outsiderNameText.text = ""; }
        lineText.text = o != null && !string.IsNullOrEmpty(o.failLine) ? o.failLine : "(임시) 이행하지 않았군.";
        continueMark.SetActive(true);
        continueButton.interactable = true;
    }

    void EndFailScene()
    {
        failQueue.RemoveAt(0);
        if (failQueue.Count > 0) { ShowFailScene(); return; }
        failMode = false;
        continueMark.SetActive(false);
        RefreshBoard();
        BeginOutsider();
    }

    void ShowOutsider()
    {
        outsiderRoot.SetActive(true);
        dialogueRoot.SetActive(true);
        outsiderNameText.text = outsider.name + "\n(임시 이미지)";
        speakerText.text = outsider.name;

        Sprite s = string.IsNullOrEmpty(outsider.sprite) ? null : Resources.Load<Sprite>("Images/" + outsider.sprite);
        if (s != null)
        {
            outsiderImage.sprite = s;
            outsiderImage.color = Color.white;
            outsiderNameText.text = "";
        }

        lineIndex = 0;
        ShowLine();
    }

    void ShowLine()
    {
        lineText.text = outsider.requestLines[lineIndex];
        bool last = lineIndex >= outsider.requestLines.Count - 1;
        continueMark.SetActive(!last);
        continueButton.interactable = !last;
        choiceRoot.SetActive(last);
    }

    void OnContinue()
    {
        if (failMode) { EndFailScene(); return; }
        if (outsider == null || choiceMade) return;
        if (lineIndex < outsider.requestLines.Count - 1)
        {
            lineIndex++;
            ShowLine();
        }
    }

    void OnChoice(bool accepted)
    {
        if (choiceMade) return;
        choiceMade = true;

        if (GM != null) GM.ApplyOutsiderChoice(outsider, accepted);
        else Debug.Log("(테스트) " + outsider.name + " 청탁 " + (accepted ? "수락" : "거절"));

        choiceRoot.SetActive(false);
        continueMark.SetActive(false);
        continueButton.interactable = false;
        lineText.text = accepted ? outsider.acceptLine : outsider.rejectLine;
        startButton.interactable = true;

        RefreshBoard();
    }

    void RefreshBoard()
    {
        foreach (GameObject go in boardEntries) Destroy(go);
        boardEntries.Clear();

        List<AcceptedRequest> list = GM != null ? GM.acceptedRequests : new List<AcceptedRequest>();
        if (boardEmptyText != null) boardEmptyText.SetActive(!list.Exists(r => !r.hidden));
        if (boardEntryTemplate == null) return;

        foreach (AcceptedRequest r in list)
        {
            if (r.hidden) continue;
            GameObject entry = Instantiate(boardEntryTemplate, boardContent);
            entry.SetActive(true);
            entry.GetComponentInChildren<TMP_Text>().text =
                "<b>Day " + r.day + " · " + r.outsiderName + "</b>\n" + r.summary;
            boardEntries.Add(entry);
        }
    }
}
