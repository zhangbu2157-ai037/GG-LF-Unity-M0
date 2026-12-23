using System.Collections.Generic;
using System.Text;

namespace GeneGearSim
{
    // 结算复盘助手（路线图 §5.10 第一形态）：纯规则模板，只解释后果、不替玩家决策。
    // 结论全部可由逐波记录复核；本地确定性生成，无云端依赖。
    public static class Review
    {
        public static string Generate(Simulation sim)
        {
            var sb = new StringBuilder();
            sb.AppendLine(sim.Phase == Phase.Won ? "复盘：通关。" : "复盘：核心失守于第 " + sim.Wave + " 波。");
            int totalLeaks = 0, totalInherited = 0, worstWave = 0, worstLeaks = 0;
            int[] leaksByRow = new int[Simulation.Rows];
            foreach (var r in sim.Records)
            {
                int leaks = 0;
                for (int i = 0; i < Simulation.Rows; i++) { leaks += r.LeaksByRow[i]; leaksByRow[i] += r.LeaksByRow[i]; }
                totalLeaks += leaks; totalInherited += r.InheritedCount;
                if (leaks > worstLeaks) { worstLeaks = leaks; worstWave = r.Wave; }
            }
            if (worstLeaks > 0) sb.AppendLine("崩溃波次：第 " + worstWave + " 波漏怪 " + worstLeaks + " 只。");
            int worstRow = 0;
            for (int i = 1; i < Simulation.Rows; i++) if (leaksByRow[i] > leaksByRow[worstRow]) worstRow = i;
            if (totalLeaks > 0) sb.AppendLine("漏怪最重行：第 " + (worstRow + 1) + " 行（" + leaksByRow[worstRow] + "/" + totalLeaks + "）。");
            if (totalInherited > 0) sb.AppendLine("改造继承：" + totalInherited + " 次——低血量改造单位被食脑继承，考虑提前回收或净化。");
            if (sim.Records.Count > 0)
            {
                double first = sim.Records[0].EnergyEnd, last = sim.Records[sim.Records.Count - 1].EnergyEnd;
                sb.AppendLine("剩余能量：第 1 波末 " + first.ToString("0") + " → 终局 " + last.ToString("0")
                    + (last > 300 ? "，能量积压，可更早扩产或上高费单位。" : last < 50 ? "，能量吃紧，经济建筑可能不足。" : "，节奏基本匹配。"));
            }
            sb.AppendLine("逐波记录（波次: 击杀/漏怪/继承/波末能量/核心）");
            foreach (var r in sim.Records)
            {
                int leaks = 0; for (int i = 0; i < Simulation.Rows; i++) leaks += r.LeaksByRow[i];
                sb.AppendLine("  W" + r.Wave + ": " + r.Kills + "/" + leaks + "/" + r.InheritedCount
                    + "/" + r.EnergyEnd.ToString("0") + "/" + r.CoreEnd);
            }
            return sb.ToString();
        }
    }
}
