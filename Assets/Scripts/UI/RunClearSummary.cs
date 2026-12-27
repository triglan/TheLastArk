using System.Collections.Generic;

namespace UI
{
    /// <summary>런 클리어 화면에 보여줄 이번 항해의 기록. 기억 정산 직전에 채웁니다.</summary>
    public sealed class RunClearSummary
    {
        public int floor;
        public int gold;
        public int normalWins, eliteWins, bossWins;
        // 항목별 기억 보상. 합계(memoryEarned)는 실제 정산 결과를 씁니다.
        public int floorMemory, normalMemory, eliteMemory, bossMemory, bonusMemory;
        public int memoryEarned;
        public int memoryBefore;
        public List<CharacterStatus> crew = new List<CharacterStatus>();
    }
}
