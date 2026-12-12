using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 전화기 튜토리얼 (GDD v1.3 §2.6 "전화기 (Day 1 튜토리얼)")
// - Day 1 분류 업무 시작 시 전화기가 울리고, 상사(심판부장)가 업무를 안내한다.
// - 화면 전체를 어둡게 하고, 설명 중인 버튼만 밝게 보이게 한다. 전화기는 항상 밝게.
// - 대사는 전화기 옆 말풍선에 타이핑 효과로 출력. 출력 중 클릭 = 바로 전부 표시, 다 나온 뒤 클릭 = 다음 대사.
// - 대본은 Resources/HH_tutorial_data.csv (step, target, ring, text). target은 Canvas 기준 경로, 여러 개는 | 로 구분.
// - 튜토리얼 중에는 화면 어디를 눌러도 다음 대사로 넘어가기만 하고, 다른 버튼은 눌리지 않는다.
public class PhoneTutorial : MonoBehaviour
{
    [Header("구성")]
    public Canvas rootCanvas;               // 강조 대상 경로의 기준 (메인 Canvas)
    public GameObject overlay;              // 어두운 화면 + 말풍선 묶음 (평소 꺼둠)
    public Button dimButton;                // 화면 전체 클릭 → 다음 대사
    public RectTransform phone;             // 전화기 (튜토리얼 동안 항상 밝게)
    public TMP_Text bubbleText;
    public GameObject continueMark;         // "▼"
    public Button skipButton;               // 건너뛰기 (2026-12-12 사용자 요청)

    [Header("설정")]
    public int tutorialDay = 1;
    public string csvName = "HH_tutorial_data";
    public float typingInterval = 0.04f;
    public int overlaySortingOrder = 100;   // 어두운 화면. 강조 대상은 +1, 말풍선은 +2
    public float ringAngle = 12f;           // 전화 울릴 때 흔들림 각도
    public float ringSpeed = 30f;

    public static bool IsRunning { get; private set; }
    public event Action Finished;

    class Step { public string[] targets; public bool ring; public string text; }

    readonly List<Step> steps = new List<Step>();
    readonly List<Canvas> addedCanvases = new List<Canvas>();
    int index = -1;
    bool done;
    bool isTyping;
    Coroutine typingRoutine;
    Coroutine ringRoutine;

    // 이번 씬에서 튜토리얼을 진행할지 (NPCUI가 첫 대화 시작을 미룰지 판단할 때 사용)
    public bool WillRun
    {
        get
        {
            return !done && GameManager.Instance != null && GameManager.Instance.currentDay == tutorialDay;
        }
    }

    void Awake()
    {
        if (overlay != null) overlay.SetActive(false);
        if (dimButton != null) dimButton.onClick.AddListener(OnClick);
        if (skipButton != null) skipButton.onClick.AddListener(Skip);
        IsRunning = false;
    }

    void Start()
    {
        if (!WillRun) return;
        LoadSteps();
        if (steps.Count == 0) { Finish(); return; }
        Begin();
    }

    void OnDestroy()
    {
        IsRunning = false;
    }

    void LoadSteps()
    {
        steps.Clear();
        TextAsset csv = Resources.Load<TextAsset>(csvName);
        if (csv == null) { Debug.LogWarning("튜토리얼 대본 없음: Resources/" + csvName + ".csv"); return; }

        List<List<string>> rows = DialogueDatabase.ParseCsv(csv.text);
        if (rows.Count == 0) return;

        List<string> header = rows[0];
        Func<string, int> col = name =>
        {
            for (int i = 0; i < header.Count; i++)
                if (header[i].Trim().Trim('﻿') == name) return i;
            return -1;
        };
        int cTarget = col("target"), cRing = col("ring"), cText = col("text");
        Func<List<string>, int, string> get = (r, c) => (c >= 0 && c < r.Count) ? r[c].Trim() : "";

        for (int i = 1; i < rows.Count; i++)
        {
            List<string> r = rows[i];
            string text = get(r, cText);
            if (string.IsNullOrEmpty(text)) continue;
            string target = get(r, cTarget);
            steps.Add(new Step
            {
                targets = string.IsNullOrEmpty(target) ? new string[0] : target.Split('|'),
                ring = get(r, cRing).ToUpperInvariant() == "Y",
                text = text.Replace("\\n", "\n"),
            });
        }
    }

    void Begin()
    {
        IsRunning = true;
        overlay.SetActive(true);
        SetSorting(overlay, overlaySortingOrder, true);
        SetSorting(phone.gameObject, overlaySortingOrder + 1, false);   // 전화기는 튜토리얼 내내 밝게
        RefreshTexts(phone);
        if (bubbleText != null) SetSorting(bubbleText.transform.parent.gameObject, overlaySortingOrder + 2, false);
        index = -1;
        Next();
    }

    void OnClick()
    {
        if (!IsRunning) return;
        if (isTyping) { FinishTyping(); return; }
        Next();
    }

    // 건너뛰기: 남은 대사를 모두 넘기고 바로 업무 시작
    public void Skip()
    {
        if (!IsRunning) return;
        if (typingRoutine != null) StopCoroutine(typingRoutine);
        typingRoutine = null;
        isTyping = false;
        Debug.Log("전화기 튜토리얼 건너뛰기");
        Finish();
    }

    void Next()
    {
        ClearHighlights();
        index++;
        if (index >= steps.Count) { Finish(); return; }

        Step step = steps[index];
        foreach (string path in step.targets)
        {
            Transform t = rootCanvas.transform.Find(path.Trim());
            if (t == null) { Debug.LogWarning("튜토리얼 강조 대상을 찾을 수 없음: Canvas/" + path); continue; }
            Highlight(t);
        }

        SetRinging(step.ring);
        if (typingRoutine != null) StopCoroutine(typingRoutine);
        typingRoutine = StartCoroutine(TypeText(step.text));
    }

    IEnumerator TypeText(string text)
    {
        isTyping = true;
        if (continueMark != null) continueMark.SetActive(false);
        bubbleText.text = text;
        bubbleText.maxVisibleCharacters = 0;
        bubbleText.ForceMeshUpdate();
        int total = bubbleText.textInfo.characterCount;
        for (int i = 0; i <= total; i++)
        {
            bubbleText.maxVisibleCharacters = i;
            yield return new WaitForSeconds(GameSettings.ApplyTextSpeed(typingInterval));
        }
        FinishTyping();
    }

    void FinishTyping()
    {
        if (typingRoutine != null) StopCoroutine(typingRoutine);
        typingRoutine = null;
        isTyping = false;
        bubbleText.maxVisibleCharacters = 99999;
        if (continueMark != null) continueMark.SetActive(true);
    }

    void Finish()
    {
        ClearHighlights();
        SetRinging(false);
        if (overlay != null) overlay.SetActive(false);
        if (phone != null)
        {
            Canvas pc = phone.GetComponent<Canvas>();
            if (pc != null) DestroyImmediate(pc);
            RefreshTexts(phone);
        }
        done = true;
        bool wasRunning = IsRunning;
        IsRunning = false;
        if (wasRunning) Debug.Log("Day " + tutorialDay + " 전화기 튜토리얼 종료");
        if (Finished != null) Finished();
    }

    // 강조: 대상에 정렬 순서가 높은 Canvas를 붙여 어두운 화면 위에 그린다.
    // GraphicRaycaster는 붙이지 않으므로 대상 버튼은 눌리지 않는다 (클릭은 어두운 화면이 받음).
    void Highlight(Transform t)
    {
        if (t == null || t.GetComponent<Canvas>() != null) return;
        Canvas c = t.gameObject.AddComponent<Canvas>();
        c.overrideSorting = true;
        c.sortingOrder = overlaySortingOrder + 1;
        addedCanvases.Add(c);
        RefreshTexts(t);
    }

    void ClearHighlights()
    {
        foreach (Canvas c in addedCanvases)
        {
            if (c == null) continue;
            Transform t = c.transform;
            DestroyImmediate(c);   // 같은 대상을 바로 다시 강조할 수 있게 즉시 제거
            RefreshTexts(t);
        }
        addedCanvases.Clear();
    }

    // Canvas를 붙이거나 뗀 직후 TMP 글자 일부가 깨져 보이는 문제 방지
    public static void RefreshTexts(Transform t)
    {
        foreach (TMP_Text text in t.GetComponentsInChildren<TMP_Text>(true))
            text.SetAllDirty();
    }

    public static void SetSorting(GameObject go, int order, bool raycast)
    {
        Canvas c = go.GetComponent<Canvas>();
        if (c == null) c = go.AddComponent<Canvas>();
        c.overrideSorting = true;
        c.sortingOrder = order;
        if (raycast && go.GetComponent<GraphicRaycaster>() == null) go.AddComponent<GraphicRaycaster>();
    }

    void SetRinging(bool on)
    {
        if (on && ringRoutine == null) ringRoutine = StartCoroutine(Ring());
        if (!on && ringRoutine != null)
        {
            StopCoroutine(ringRoutine);
            ringRoutine = null;
            if (phone != null) phone.localRotation = Quaternion.identity;
        }
    }

    IEnumerator Ring()
    {
        while (true)
        {
            // 0.6초 흔들리고 0.4초 쉰다
            float t = 0f;
            while (t < 0.6f)
            {
                t += Time.deltaTime;
                phone.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * ringSpeed) * ringAngle);
                yield return null;
            }
            phone.localRotation = Quaternion.identity;
            yield return new WaitForSeconds(0.4f);
        }
    }
}
