using System;

// 대화·업무 규칙 값 (기획서 §5.4, §6, §9.2). GameManager Inspector의 Dialogue Balance에서 조정한다.
// ❓ 표시는 기획 미정이라 넣어 둔 임시값이다. 기획이 정해지면 숫자만 바꾼다.
[Serializable]
public class DialogueBalance
{
    [UnityEngine.Header("질문 횟수 (확정)")]
    public int maxQuestionsPerSoul = 4;     // 망자당 최대
    public int minQuestionsPerSoul = 2;     // 이보다 적게 묻고 판정하면 업무태만
    public int dailyQuestionLimit = 8;      // 하루 누적 (판정 후 합산, 비공개). 이 값 이상이면 그날 업무 종료
    public int maxSoulsPerDay = 4;          // 하루에 판정할 수 있는 망자 수 상한 (2026-12-13 은주 결정). 0이면 상한 없음

    [UnityEngine.Header("경계심 범위 (확정)")]
    public float alertMin = 0f;
    public float alertMax = 100f;

    [UnityEngine.Header("업무태만 → 해고 (❓ 임시값)")]
    public int minJudgedPerDay = 3;         // ❓ 하루 판정 수가 이보다 적으면 업무태만
    public float lazyFiredAmount = 5f;      // ❓ 업무태만이 있던 날 해고 + (하루 1번)

    [UnityEngine.Header("오판정 → 해고 (❓ 임시값)")]
    public int misjudgePerFired = 3;        // ❓ 오판정 N번마다
    public float misjudgeFiredAmount = 5f;  // ❓ 해고 +

    [UnityEngine.Header("업경 → 상사 경고 → 해고")]
    public float mirrorWarningRatio = 0.5f; // 하루 판정한 망자의 이 비율 이상 업경 사용 → 경고 (확정 50%)
    public int mirrorStreakDays = 3;        // 이 일수마다 점검, 매일 업경을 썼으면 경고 (확정 3일)
    public float warningFiredAmount = 5f;   // ❓ 상사 경고 1번당 해고 +
}
