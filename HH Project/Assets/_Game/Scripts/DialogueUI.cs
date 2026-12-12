using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 대화창 — 2026-12-12 개편된 대화 규칙 (기획서 §5.4, §6)
// - 인사 단계: 망자 자기소개. 선택지 없음, 판정 불가. 말풍선 클릭으로 다음 대사
// - 질문 단계: 매번 질문 유형 4가지(추궁·동조·사실확인·침묵) 중 하나. 같은 유형을 여러 번 골라도 됨 (턴마다 대사 다름)
//   망자당 최대 4회. 질문마다 숨은 경계심이 성향 × 질문 유형에 따라 오르내린다 (Resources/HH_personality_data.csv)
//   그 성향의 금기 묶음을 고르면 비협조 지문, 나머지는 같은 지문 (HH_dialog_v2.csv의 group 칸)
// - 4회가 끝나면 최종 경계심 구간(0~30 / 30~50 / 50~70 / 70~100)의 최종 진술이 나온다.
//   4회 전에 판정 버튼을 누르면 그 시점의 경계심으로 최종 진술을 먼저 보여 주고 판정한다.
// - 판정: 질문 1회 후부터 가능 (2회 전 판정은 업무태만 → GameManager가 기록)
// - 업경: 질문을 1회 이상 한 뒤 사용 가능 → 장면 재생(서류·판정 비활성) → 증거 제시 선택지 하나 → 전용 지문 → 바로 판정
//   업경 사용과 증거 제시는 질문 횟수에 들어가지 않는다.
// - 텍스트 출력창 / 대화 내역 팝업(메신저형)은 이전과 같다.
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

    [Header("업경 (2026-12-12 개편)")]
    public Button mirrorButton;             // 업경 사용 버튼 (씬의 업경 영역에 연결)
    public string mirrorSpeakerName = "업경";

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
    [Tooltip("망자 말풍선 글자 크기 (고정). 말풍선에 다 안 들어가는 긴 지문은 페이지로 나눠 클릭으로 넘긴다")]
    public float npcFontSize = 24f;
    [Tooltip("망자 말풍선 크기 (2026-12-13 은주 결정: 배치도 440×90에서 키움). 0이면 씬의 크기를 그대로 쓴다")]
    public Vector2 npcBubbleSize = new Vector2(560f, 190f);
    [Tooltip("망자 말풍선 위치 (화면 중앙 기준). 망자 그림 왼쪽, 포스트잇 오른쪽 빈자리에 둔다")]
    public Vector2 npcBubblePosition = new Vector2(-530f, 415f);
    [Tooltip("플레이어(파란) 말풍선 크기. 0이면 씬의 크기를 그대로 쓴다")]
    public Vector2 playerBubbleSize = new Vector2(560f, 100f);
    [Tooltip("플레이어 말풍선 위치. 망자 말풍선 바로 아래, 겹치지 않게")]
    public Vector2 playerBubblePosition = new Vector2(-530f, 250f);

    [Header("디버그 (플레이 중 확인용, 플레이어에게는 안 보임)")]
    [SerializeField] float alert;           // 현재 경계심
    [SerializeField] int questionsAsked;    // 이 망자에게 한 질문 수

    // 업경 재생 중이면 서류를 열 수 없다 (DocumentPopup이 확인)
    public static bool MirrorPlaying { get; private set; }

    public bool CanJudge { get; private set; }
    public int QuestionsAsked { get { return questionsAsked; } }
    public float Alert { get { return alert; } }
    public bool UsedMirror { get; private set; }
    public int MirrorTiming { get; private set; }   // 업경을 쓴 시점의 질문 수 (1이면 질문 2회째에 사용)

    NPCData npc;
    DialogueScript script;
    PersonalityData personality;
    bool finalShown;
    bool evidenceDone;
    bool dayOver;
    Action pendingJudge;
    Action clickAction;
    Action typedAction;
    readonly List<Button> spawnedChoices = new List<Button>();
    readonly List<TMP_Text> historyBubbles = new List<TMP_Text>();
    bool isTyping;
    bool skipTyping;        // 타이핑 중 클릭 → 지금 페이지를 바로 다 보여 줌
    bool waitingNextPage;   // 페이지가 더 남아 클릭을 기다리는 중
    Coroutine typingRoutine;

    DialogueBalance Balance
    {
        get { return GameManager.Instance != null ? GameManager.Instance.dialogueBalance : new DialogueBalance(); }
    }

    void Awake()
    {
        if (npcBubbleButton != null) npcBubbleButton.onClick.AddListener(OnNpcBubbleClicked);
        if (choiceButtonTemplate != null) choiceButtonTemplate.gameObject.SetActive(false);
        if (mirrorButton == null) mirrorButton = FindMirrorButton();
        if (mirrorButton != null) mirrorButton.onClick.AddListener(OnMirror);
        MirrorPlaying = false;
        SetMirror(false);

        // 긴 지문 때문에 Auto Size로 글자가 작아지지 않게 크기를 고정하고, 넘치면 페이지로 나눈다
        if (npcBubbleText != null)
        {
            npcBubbleText.enableAutoSizing = false;
            npcBubbleText.fontSize = npcFontSize;
            npcBubbleText.enableWordWrapping = true;
            npcBubbleText.overflowMode = TextOverflowModes.Page;
        }

        // 말풍선이 망자 그림·포스트잇·선택지와 겹치지 않게 크기와 위치를 맞춘다
        if (npcBubbleText != null)
            PlaceBubble(npcBubbleText.transform.parent as RectTransform, npcBubbleSize, npcBubblePosition);
        if (playerBubble != null)
            PlaceBubble(playerBubble.transform as RectTransform, playerBubbleSize, playerBubblePosition);
    }

    static void PlaceBubble(RectTransform bubble, Vector2 size, Vector2 position)
    {
        if (bubble == null || size.x <= 0f || size.y <= 0f) return;
        bubble.sizeDelta = size;
        bubble.anchoredPosition = position;
    }

    // 씬에서 mirrorButton을 연결하지 않았으면 "Mirror" 오브젝트(배치도의 업경 영역)를 찾아 버튼으로 쓴다
    Button FindMirrorButton()
    {
        GameObject go = GameObject.Find("Mirror");
        if (go == null) { Debug.LogWarning("업경 버튼 없음: DialogueUI의 Mirror Button 칸을 연결하세요."); return null; }
        Button b = go.GetComponent<Button>();
        if (b == null) b = go.AddComponent<Button>();
        return b;
    }

    void OnDestroy()
    {
        MirrorPlaying = false;
        Interrupted = false;
    }

    public void StartDialogue(NPCData target)
    {
        npc = target;
        script = npc != null ? DialogueScriptDatabase.Get(npc.dialog_tree_id) : null;
        personality = PersonalityDatabase.Get(npc != null ? npc.personality : 0);
        alert = Mathf.Clamp(personality.startAlert, Balance.alertMin, Balance.alertMax);
        questionsAsked = 0;
        UsedMirror = false;
        MirrorTiming = 0;
        finalShown = false;
        evidenceDone = false;
        dayOver = false;
        pendingJudge = null;
        clickAction = null;
        typedAction = null;
        Interrupted = false;
        MirrorPlaying = false;
        ClearChoices();
        SetMirror(false);
        if (continueMark != null) continueMark.SetActive(false);
        if (logText != null) logText.text = "";
        if (playerBubble != null) playerBubble.SetActive(false);
        if (historyContent != null)
            for (int i = historyContent.childCount - 1; i >= 0; i--) Destroy(historyContent.GetChild(i).gameObject);

        if (script == null || script.steps.Count == 0)
        {
            Debug.LogWarning("대화 데이터 없음(HH_dialog_v2.csv): " + (npc != null ? npc.name + " / " + npc.dialog_tree_id : "NPC 없음"));
            SetNpcText("");
            finalShown = true;
            SetJudge(true);
            return;
        }

        Debug.Log("대화 시작: " + npc.name + " | 성향 " + personality.id + " " + personality.name + " | 시작 경계심 " + alert);
        SetJudge(false);
        ShowGreeting(0);
    }

    // 하루 업무가 끝났을 때 (하루 질문 한도 도달 / 망자 없음)
    public void ShowDayOver(string message)
    {
        StopTyping();
        dayOver = true;
        npc = null;
        script = null;
        pendingJudge = null;
        clickAction = null;
        typedAction = null;
        ClearChoices();
        SetMirror(false);
        SetJudge(false);
        if (continueMark != null) continueMark.SetActive(false);
        if (playerBubble != null) playerBubble.SetActive(false);
        SetNpcText(message);
    }

    // ── 난동 망자 (2026-12-13 은주 요청) ──
    // 판정 직후 다음 망자 대화 전에 난동 망자가 끼어든다. 질문·판정·업경·서류는 막고, 대사는 클릭할 때마다 돌아가며 나온다.
    public static bool Interrupted { get; private set; }

    public void ShowInterruption(string speaker, List<string> lines)
    {
        StopTyping();
        Interrupted = true;
        npc = null;
        script = null;
        dayOver = false;
        pendingJudge = null;
        clickAction = null;
        typedAction = null;
        ClearChoices();
        SetMirror(false);
        SetJudge(false);
        if (playerBubble != null) playerBubble.SetActive(false);
        if (lines == null || lines.Count == 0) { SetNpcText(""); return; }
        ShowInterruptionLine(speaker, lines, 0);
    }

    void ShowInterruptionLine(string speaker, List<string> lines, int index)
    {
        if (!Interrupted) return;
        ShowNpcLine(speaker, lines[index], () => WaitClick(() => ShowInterruptionLine(speaker, lines, (index + 1) % lines.Count)));
    }

    public void EndInterruption()
    {
        StopTyping();
        Interrupted = false;
        clickAction = null;
        typedAction = null;
        if (continueMark != null) continueMark.SetActive(false);
        SetNpcText("");
    }

    // ── 인사 ─────────────────────────────

    void ShowGreeting(int index)
    {
        if (index >= script.greet.Count) { BeginTurn(); return; }
        bool last = index == script.greet.Count - 1;
        ShowNpcLine(npc.name, script.greet[index], () =>
        {
            if (last) BeginTurn();
            else WaitClick(() => ShowGreeting(index + 1));
        });
    }

    // ── 질문 ─────────────────────────────

    void BeginTurn()
    {
        if (questionsAsked >= Balance.maxQuestionsPerSoul) { ShowFinal(); return; }

        QuestionStep step = script.GetStep(questionsAsked);
        ClearChoices();
        for (int t = 0; t < QuestionTypes.Count; t++)
        {
            int type = t;
            string q = step.questions[t];
            if (string.IsNullOrEmpty(q)) continue;
            SpawnChoice("[" + QuestionTypes.Name(t) + "] " + q, () => OnQuestion(type));
        }
        SetJudge(questionsAsked >= 1);
        SetMirror(CanUseMirror());
    }

    void OnQuestion(int type)
    {
        QuestionStep step = script.GetStep(questionsAsked);
        ClearChoices();
        SetMirror(false);
        questionsAsked++;

        float before = alert;
        alert = Mathf.Clamp(alert + personality.questionDelta[type], Balance.alertMin, Balance.alertMax);
        bool taboo = step.taboo[type];
        Debug.Log(npc.name + " 질문 " + questionsAsked + "회: " + QuestionTypes.Name(type) + (taboo ? " (금기 묶음)" : "")
                  + " | 경계심 " + before + " → " + alert);

        ShowPlayerLine("[" + QuestionTypes.Name(type) + "] " + step.questions[type]);
        SetJudge(true);   // 질문 1회 후부터 판정 가능

        string reply = taboo ? step.tabooReply : step.normalReply;
        ShowNpcLine(npc.name, reply, () =>
        {
            if (questionsAsked >= Balance.maxQuestionsPerSoul) WaitClick(ShowFinal);
            else BeginTurn();
        });
    }

    // 최종 진술: 그 시점 경계심 구간의 대사
    void ShowFinal()
    {
        if (finalShown) { FinishForJudge(); return; }
        finalShown = true;
        ClearChoices();
        SetMirror(false);
        int range = DialogueScript.AlertRange(alert);
        Debug.Log(npc.name + " 최종 경계심 " + alert + " → " + DialogueScript.RangeLabel(range));
        string text = script.finals[range];
        if (string.IsNullOrEmpty(text)) { FinishForJudge(); return; }
        SetJudge(pendingJudge == null);
        ShowNpcLine(npc.name, text, () =>
        {
            if (pendingJudge != null) WaitClick(FinishForJudge);
            else FinishForJudge();
        });
    }

    void FinishForJudge()
    {
        ClearChoices();
        SetMirror(false);
        if (pendingJudge != null)
        {
            Action a = pendingJudge;
            pendingJudge = null;
            a();
            return;
        }
        SetJudge(true);
    }

    // NPCUI 판정 버튼 → 여기서 최종 진술을 먼저 보여 줄지 정한 뒤 판정 진행
    public void RequestJudge(Action proceed)
    {
        if (dayOver || !CanJudge || MirrorPlaying || pendingJudge != null) return;
        if (finalShown || evidenceDone || script == null)
        {
            proceed();
            return;
        }
        // 질문 4회 전에 판정 → 그 시점 경계심으로 최종 진술을 보여 준 뒤 판정
        pendingJudge = proceed;
        StopTyping();
        clickAction = null;
        typedAction = null;
        SetJudge(false);
        ShowFinal();
    }

    // ── 업경 → 증거 제시 → 판정 ─────────────

    bool CanUseMirror()
    {
        return script != null && !UsedMirror && !finalShown && questionsAsked >= 1
               && questionsAsked < Balance.maxQuestionsPerSoul && script.mirrorScenes.Count > 0;
    }

    void OnMirror()
    {
        if (!CanUseMirror() || isTyping || pendingJudge != null) return;
        UsedMirror = true;
        MirrorTiming = questionsAsked;
        MirrorPlaying = true;
        ClearChoices();
        SetMirror(false);
        SetJudge(false);

        float before = alert;
        alert = Mathf.Clamp(alert + personality.mirrorDelta, Balance.alertMin, Balance.alertMax);
        Debug.Log(npc.name + " 업경 사용 (질문 " + (questionsAsked + 1) + "회째) | 경계심 " + before + " → " + alert);
        ShowMirrorScene(0);
    }

    void ShowMirrorScene(int index)
    {
        if (index >= script.mirrorScenes.Count)
        {
            MirrorPlaying = false;
            ShowEvidenceChoice();
            return;
        }
        ShowNpcLine(mirrorSpeakerName, script.mirrorScenes[index], () => WaitClick(() => ShowMirrorScene(index + 1)), true);
    }

    void ShowEvidenceChoice()
    {
        ClearChoices();
        string q = string.IsNullOrEmpty(script.evidenceQuestion) ? "(본 것을 증거로 내민다)" : script.evidenceQuestion;
        SpawnChoice("[증거 제시] " + q, () => OnEvidence(q));
    }

    void OnEvidence(string q)
    {
        ClearChoices();
        float before = alert;
        alert = Mathf.Clamp(alert + personality.evidenceDelta, Balance.alertMin, Balance.alertMax);
        Debug.Log(npc.name + " 증거 제시 | 경계심 " + before + " → " + alert);
        ShowPlayerLine("[증거 제시] " + q);
        ShowNpcLine(npc.name, script.evidenceReply, () =>
        {
            evidenceDone = true;   // 대화로 돌아가지 않고 바로 판정
            SetJudge(true);
        });
    }

    // ── 공통 출력 ─────────────────────────

    void ShowNpcLine(string speaker, string text, Action onTyped, bool isMirror = false)
    {
        clickAction = null;
        if (continueMark != null) continueMark.SetActive(false);
        if (string.IsNullOrEmpty(text)) { if (onTyped != null) onTyped(); return; }
        string shown = isMirror ? "<i>[" + mirrorSpeakerName + "] " + text + "</i>" : text;
        AddLine(false, speaker, isMirror ? "<i>" + text + "</i>" : text);
        typedAction = onTyped;
        StopTyping();
        typingRoutine = StartCoroutine(TypeText(shown));
    }

    void ShowPlayerLine(string line)
    {
        if (playerBubble != null) playerBubble.SetActive(true);
        if (playerBubbleText != null) playerBubbleText.text = line;
        AddLine(true, "", line);
    }

    void WaitClick(Action a)
    {
        clickAction = a;
        if (continueMark != null) continueMark.SetActive(true);
    }

    void StopTyping()
    {
        if (typingRoutine != null) StopCoroutine(typingRoutine);
        typingRoutine = null;
        isTyping = false;
        skipTyping = false;
        waitingNextPage = false;
    }

    // 페이지 단위 타이핑: 한 페이지를 다 보여 준 뒤 페이지가 남았으면 ▼ 표시 후 클릭을 기다린다
    IEnumerator TypeText(string text)
    {
        isTyping = true;
        skipTyping = false;
        npcBubbleText.text = text;
        npcBubbleText.pageToDisplay = 1;
        npcBubbleText.maxVisibleCharacters = 0;
        npcBubbleText.ForceMeshUpdate();
        int pages = Mathf.Max(1, npcBubbleText.textInfo.pageCount);

        for (int p = 1; p <= pages; p++)
        {
            npcBubbleText.pageToDisplay = p;
            npcBubbleText.ForceMeshUpdate();
            int first = 0, last = npcBubbleText.textInfo.characterCount - 1;
            if (npcBubbleText.textInfo.pageCount >= p && npcBubbleText.textInfo.pageInfo != null && npcBubbleText.textInfo.pageInfo.Length >= p)
            {
                first = npcBubbleText.textInfo.pageInfo[p - 1].firstCharacterIndex;
                last = npcBubbleText.textInfo.pageInfo[p - 1].lastCharacterIndex;
            }

            skipTyping = false;
            for (int i = first; i <= last + 1; i++)
            {
                if (skipTyping) break;
                npcBubbleText.maxVisibleCharacters = i;
                yield return new WaitForSeconds(GameSettings.ApplyTextSpeed(typingInterval)); // 설정의 대사 속도 반영
            }
            npcBubbleText.maxVisibleCharacters = last + 1;

            if (p < pages)
            {
                isTyping = false;
                waitingNextPage = true;
                if (continueMark != null) continueMark.SetActive(true);
                while (waitingNextPage) yield return null;
                if (continueMark != null) continueMark.SetActive(false);
                isTyping = true;
            }
        }
        FinishTyping();
    }

    void FinishTyping()
    {
        typingRoutine = null;
        isTyping = false;
        skipTyping = false;
        waitingNextPage = false;
        npcBubbleText.maxVisibleCharacters = 99999;
        Action a = typedAction;
        typedAction = null;
        if (a != null) a();
    }

    void OnNpcBubbleClicked()
    {
        if (waitingNextPage) { waitingNextPage = false; return; }
        if (isTyping) { skipTyping = true; return; }
        if (clickAction != null)
        {
            Action a = clickAction;
            clickAction = null;
            if (continueMark != null) continueMark.SetActive(false);
            a();
        }
    }

    void SpawnChoice(string label, Action onClick)
    {
        if (choiceButtonTemplate == null || choiceArea == null) return;
        Button b = Instantiate(choiceButtonTemplate, choiceArea);
        b.gameObject.SetActive(true);
        b.GetComponentInChildren<TMP_Text>().text = label;
        b.onClick.AddListener(() => onClick());
        spawnedChoices.Add(b);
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
        npcBubbleText.pageToDisplay = 1;
        npcBubbleText.maxVisibleCharacters = 99999;
    }

    void SetJudge(bool on)
    {
        CanJudge = on;
        if (heavenButton != null) heavenButton.interactable = on;
        if (hellButton != null) hellButton.interactable = on;
    }

    void SetMirror(bool on)
    {
        if (mirrorButton != null) mirrorButton.interactable = on;
    }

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
