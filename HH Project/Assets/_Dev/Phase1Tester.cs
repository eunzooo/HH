using UnityEngine;

// _Dev 전용. 아무 씬의 빈 오브젝트에 붙이고 Inspector의 ⋮ 메뉴 → "Phase1/Run 10 Days" 실행.
public class Phase1Tester : MonoBehaviour
{
    public int seed = 1;
    public int npcPerDay = 3; // 테스트용 값 (기획 TBD)
    public KarmaBalance balance = new KarmaBalance();

    [ContextMenu("Phase1/Run 10 Days")]
    void Run()
    {
        Debug.Log(Phase1Simulation.Run(seed, npcPerDay, balance));
    }
}
