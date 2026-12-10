using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 대화창 (GDD v1.3 §2.4, 대화 시스템 문서 §3)
// - 망자 말풍선: 타이핑 효과로 출력. 출력 중 클릭하면 바로 전부 표시, 다 나온 뒤 클릭하면 다음 대사
// - 플레이어 말풍선: 마지막으로 고른 선택지
// - 선택지: 노드마다 CSV의 문장 선택지(최대 3개). 한 번 고른 선택지는 다시 나오지 않음
// - 텍스트 출력창: 지금까지의 대화 기록 (스크롤)
// - 대화 내역 팝업: 전체 대화를 메신저 형태로 표시 (망자 왼쪽 / 플레이어 오른쪽)
// - 판정 버튼: 인사 단계에서는 비활성, 질문을 1번 이상 한 뒤 활성 (대화가 끝나면 무조건 활성)
public class DialogueUI : MonoBehaviour
{
    [Header("말풍선")]
    public TMP_Text npcBubbleText;
    public Button npcBubbleButton;          // 클릭 → 타이핑 건너뛰기 / 다음 대사
    public GameObject continueMark;         // "▼" 다음 대사 표시
    public GameObject playerBubble;
    public TMP_Text playerBubbleText;

    [Header("선택지")]
    public Transform choiceArea;
    public Button choiceButtonTemplate;     // 비활성 상태로 두는 견본 버튼

    [Header("텍스트 출력창 (대화 기록)")]
    public TMP_Text logText;
    public ScrollRect logScroll;

    [Header("대화 내역 팝업 (메신저형)")]
    public RectTransform historyContent;
    public ScrollRect historyScroll;
    public TMP_FontAsset font;
    public Color npcBubbleColor = new Color(0.92f, 0.92f, 0.92f);
    public Color playerBubbleColor = new Color(0.75f, 0.87f, 1f);
    public float historyBubbleMaxWidth = 620f;

    [Header("판정 버튼")]
    public Button heavenButton;
    public Button hellButton;

    [Header("연출")]
    public float typingInterval = 0.04f;    // 글자 하나 나오는 간격(초)

    public bool CanJudge { get; private set; }

    NPCData npc;
    Dictionary<int, DialogueNode> tree;
    DialogueNode current;
    readonly HashSet<string> usedChoices = new HashSet<string>();
    readonly HashSet<int> visited = new HashSet<int>();
    readonly List<Button> spawnedChoices = new List<Button>();
    readonly List<TMP_Text> historyBubbles = new List<TMP_Text>();
    bool hasAsked;
    bool isTyping;
    bool waitingForClick;
    Coroutine typingRoutine;

    void Awake()
    {
        if (npcBubbleButton != null) npcBubbleButton.onClick.AddListener(OnNpcBubbleClicked);
        if (choiceButtonTemplate != null) choiceButtonTemplate.gameObject.SetActive(false);
    }

    public void StartDialogue(NPCData target)
    {
        npc = target;
        tree = npc != null ? DialogueDatabase.GetTree(npc.dialog_tree_id) : null;
        usedChoices.Clear();
        visited.Clear();
        hasAsked = false;
        waitingForClick = false;
        ClearChoices();
        if (logText != null) logText.text = "";
        if (playerBubble != null) playerBubble.SetActive(false);
        if (historyContent != null)
            for (int i = historyContent.childCount - 1; i >= 0; i--) Destroy(historyContent.GetChild(i).gameObject);

        if (tree == null || !tree.ContainsKey(1))
        {
            Debug.LogWarning("대화 데이터 없음: " + (npc != null ? npc.name + " / " + npc.dialog_tree_id : "NPC 없음"));
            SetNpcText("");
            EndDialogue();
            return;
        }

        SetJudge(false);
        GoTo(1);
    }

    void GoTo(int seq)
    {
        ClearChoices();
        waitingForClick = false;
        if (continueMark != null) continueMark.SetActive(false);

        if (seq < 0 || !tree.TryGetValue(seq, out current))
        {
            if (seq >= 0) Debug.LogWarning("대화 노드 없음: " + npc.dialog_tree_id + " seq " + seq);
            EndDialogue();
            return;
        }

        bool firstVisit = visited.Add(seq);
        if (firstVisit && !string.IsNullOrEmpty(current.text))
        {
            if (current.yeomgyeongTrigger)
                Debug.Log("업경 트리거 노드 도달 (업경 컷신은 아직 미구현): " + current.dialogId + " seq " + seq);

            AddLine(false, SpeakerName(current), current.text);
            if (typingRoutine != null) StopCoroutine(typingRoutine);
            typingRoutine = StartCoroutine(TypeText(current.text));
        }
        else
        {
            // 이미 나온 대사(질문 목록으로 돌아온 경우)는 다시 출력하지 않고 남은 선택지만 보여준다
            AfterLineShown();
        }
    }

    IEnumerator TypeText(string text)
    {
        isTyping = true;
        npcBubbleText.text = text;
        npcBubbleText.ForceMeshUpdate();
        int total = npcBubbleText.textInfo.characterCount;
        for (int i = 0; i <= total; i++)
        {
            npcBubbleText.maxVisibleCharacters = i;
            yield return new WaitForSeconds(GameSettings.ApplyTextSpeed(typingInterval)); // 설정의 대사 속도 반영
        }
        FinishTyping();
    }

    void FinishTyping()
    {
        if (typingRoutine != null) StopCoroutine(typingRoutine);
        typingRoutine = null;
        isTyping = false;
        npcBubbleText.maxVisibleCharacters = 99999;
        AfterLineShown();
    }

    void AfterLineShown()
    {
        if (current.HasChoices)
        {
            int shown = 0;
            for (int i = 0; i < current.choices.Count; i++)
            {
                if (usedChoices.Contains(Key(current, i))) continue;
                SpawnChoice(i);
                shown++;
            }
            if (shown == 0) EndDialogue(); // 모든 선택지 소진
        }
        else if (current.autoNext >= 0)
        {
            waitingForClick = true;
            if (continueMark != null) continueMark.SetActive(true);
        }
        else
        {
            EndDialogue();
        }
    }

    void OnNpcBubbleClicked()
    {
        if (isTyping) { FinishTyping(); return; }
        if (waitingForClick) GoTo(current.autoNext);
    }

    void SpawnChoice(int index)
    {
        Button b = Instantiate(choiceButtonTemplate, choiceArea);
        b.gameObject.SetActive(true);
        b.GetComponentInChildren<TMP_Text>().text = current.choices[index];
        DialogueNode node = current;
        b.onClick.AddListener(() => OnChoice(node, index));
        spawnedChoices.Add(b);
    }

    void OnChoice(DialogueNode node, int index)
    {
        usedChoices.Add(Key(node, index));
        string line = node.choices[index];
        if (playerBubble != null) playerBubble.SetActive(true);
        if (playerBubbleText != null) playerBubbleText.text = line;
        AddLine(true, "", line);

        if (!hasAsked) { hasAsked = true; SetJudge(true); }
        GoTo(node.choiceNext[index]);
    }

    void EndDialogue()
    {
        ClearChoices();
        waitingForClick = false;
        if (continueMark != null) continueMark.SetActive(false);
        SetJudge(true);
    }

    void ClearChoices()
    {
        foreach (var b in spawnedChoices) if (b != null) Destroy(b.gameObject);
        spawnedChoices.Clear();
    }

    void SetNpcText(string text)
    {
        if (npcBubbleText == null) return;
        npcBubbleText.text = text;
        npcBubbleText.maxVisibleCharacters = 99999;
    }

    void SetJudge(bool on)
    {
        CanJudge = on;
        if (heavenButton != null) heavenButton.interactable = on;
        if (hellButton != null) hellButton.interactable = on;
    }

    string SpeakerName(DialogueNode node)
    {
        if (string.IsNullOrEmpty(node.speaker) || node.speaker.ToUpperInvariant() == "NPC") return npc.name;
        return node.speaker;
    }

    static string Key(DialogueNode node, int index) => node.seq + ":" + index;

    // ── 기록 ─────────────────────────────

    void AddLine(bool isPlayer, string speaker, string text)
    {
        if (logText != null)
        {
            string line = isPlayer ? "<color=#2F5FA8>> " + text + "</color>" : "> " + speaker + ": " + text;
            logText.text += (logText.text.Length > 0 ? "\n" : "") + line;
            ScrollToBottom(logScroll);
        }
        if (historyContent != null)
        {
            CreateHistoryBubble(isPlayer, speaker, text);
            ScrollToBottom(historyScroll);
        }
    }

    // 대화 내역 버튼에 연결: 팝업이 열린 뒤 최신 대화로 스크롤
    public void ScrollHistoryToBottom()
    {
        historyBubbles.RemoveAll(t => t == null);
        foreach (var t in historyBubbles) FitBubbleWidth(t);
        if (historyContent != null) LayoutRebuilder.ForceRebuildLayoutImmediate(historyContent);
        ScrollToBottom(historyScroll);
    }

    void ScrollToBottom(ScrollRect scroll)
    {
        if (scroll == null || !scroll.gameObject.activeInHierarchy) return;
        Canvas.ForceUpdateCanvases();
        scroll.verticalNormalizedPosition = 0f;
    }

    // 메신저 말풍선 한 줄 생성 (망자 왼쪽 / 플레이어 오른쪽)
    void CreateHistoryBubble(bool isPlayer, string speaker, string text)
    {
        var row = new GameObject(isPlayer ? "Player Row" : "NPC Row", typeof(RectTransform));
        row.transform.SetParent(historyContent, false);
        var rowLayout = row.AddComponent<HorizontalLayoutGroup>();
        rowLayout.childAlignment = isPlayer ? TextAnchor.UpperRight : TextAnchor.UpperLeft;
        rowLayout.childControlWidth = true; rowLayout.childControlHeight = true;
        rowLayout.childForceExpandWidth = false; rowLayout.childForceExpandHeight = false;

        var bubble = new GameObject("Bubble", typeof(RectTransform), typeof(Image));
        bubble.transform.SetParent(row.transform, false);
        bubble.GetComponent<Image>().color = isPlayer ? playerBubbleColor : npcBubbleColor;
        var bubbleLayout = bubble.AddComponent<VerticalLayoutGroup>();
        bubbleLayout.padding = new RectOffset(18, 18, 12, 12);
        bubbleLayout.childControlWidth = true; bubbleLayout.childControlHeight = true;
        bubbleLayout.childForceExpandWidth = true; bubbleLayout.childForceExpandHeight = false;
        var label = new GameObject("Text", typeof(RectTransform));
        label.transform.SetParent(bubble.transform, false);
        var tmp = label.AddComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.fontSize = 26;
        tmp.color = Color.black;
        tmp.alignment = TextAlignmentOptions.TopLeft;
        tmp.enableWordWrapping = true;      // 프로젝트 TMP 기본값이 줄바꿈 꺼짐이라 직접 켠다
        tmp.text = isPlayer ? text : "<b>" + speaker + "</b>\n" + text;

        var le = bubble.AddComponent<LayoutElement>();
        le.flexibleWidth = 0;
        le.preferredWidth = historyBubbleMaxWidth;
        historyBubbles.Add(tmp);
        if (tmp.gameObject.activeInHierarchy)
        {
            FitBubbleWidth(tmp);
            LayoutRebuilder.ForceRebuildLayoutImmediate(historyContent);
        }
    }

    // 말풍선 폭: 글이 짧으면 글 길이만큼, 길면 최대 폭에서 줄바꿈
    // (TMP는 꺼진 오브젝트에서 글자 폭을 못 재므로, 팝업이 열린 뒤에 계산한다)
    void FitBubbleWidth(TMP_Text tmp)
    {
        if (tmp == null) return;
        var le = tmp.transform.parent.GetComponent<LayoutElement>();
        var pad = tmp.transform.parent.GetComponent<VerticalLayoutGroup>().padding;
        float textWidth = tmp.GetPreferredValues(tmp.text, 99999f, 99999f).x + pad.horizontal + 4;
        le.preferredWidth = Mathf.Min(textWidth, historyBubbleMaxWidth);
    }
}
