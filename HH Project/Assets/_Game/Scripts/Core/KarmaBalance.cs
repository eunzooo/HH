using System;

// 업보 수치 밸런싱 값 (2026-12-08 확정: 변동값 5, 최대 100)
// 밸런싱 때는 GameManager Inspector의 Balance 항목에서 숫자만 바꾸면 된다.
[Serializable]
public class KarmaBalance
{
    [UnityEngine.Header("업보 수치 범위")]
    public float maxValue = 100f;
    public float minValue = 0f;    // 최소값은 미확정 (임시 0)

    [UnityEngine.Header("착한 망자 → 천국 (정답)")]
    public float goodToHeaven_God = 5f;          // 신 수치 +
    public float goodToHeaven_DevilDecrease = 5f; // 악마 수치 − (§5.2 선행 망자 정확 판정)

    [UnityEngine.Header("착한 망자 → 지옥 (오판정)")]
    public float goodToHell_Devil = 5f;          // 악마 수치 +

    [UnityEngine.Header("나쁜 망자 → 지옥 (정답)")]
    public float badToHell_Normal = 5f;          // 평범 수치 +

    [UnityEngine.Header("나쁜 망자 → 천국 (오판정)")]
    public float badToHeaven_Warning = 5f;       // 경고 수치 +
}
