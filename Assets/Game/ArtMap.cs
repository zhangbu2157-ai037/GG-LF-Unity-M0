using System.Collections.Generic;
using GeneGearSim;

// 美术可替换映射（提案版，待用户评审）：模拟逻辑只认 CardId/EnemyKind，
// 图标路径集中在此表。推翻美术方向时只需替换 PNG 文件或改此表路径，
// 不改模拟与表现逻辑。占位图标为一次性可抛弃资产，见 docs/ART-BIBLE.md。
public static class ArtMap
{
    private static readonly Dictionary<CardId, string> CardIcons = new Dictionary<CardId, string>
    {
        { CardId.SymAmp, "Art/Placeholder/sym_amp" }, { CardId.Sprout, "Art/Placeholder/sym_sprout" },
        { CardId.WoodWall, "Art/Placeholder/sym_wall" }, { CardId.PurgeSpore, "Art/Placeholder/sym_purge" },
        { CardId.VineWeaver, "Art/Placeholder/sym_vine" },
        { CardId.OilWell, "Art/Placeholder/ark_oil" }, { CardId.Infantry, "Art/Placeholder/ark_infantry" },
        { CardId.Sniper, "Art/Placeholder/ark_sniper" }, { CardId.ElecAmp, "Art/Placeholder/ark_elec_amp" },
        { CardId.ShieldTroop, "Art/Placeholder/ark_shield" },
        { CardId.SpaceAcc, "Art/Placeholder/obs_acc" }, { CardId.Marker, "Art/Placeholder/obs_marker" },
        { CardId.Frequency, "Art/Placeholder/obs_frequency" }, { CardId.PhaseAnchor, "Art/Placeholder/obs_anchor" },
    };
    private static readonly Dictionary<EnemyKind, string> EnemyIcons = new Dictionary<EnemyKind, string>
    {
        { EnemyKind.Prion, "Art/Placeholder/enemy_prion" },
        { EnemyKind.Virus, "Art/Placeholder/enemy_virus" },
        { EnemyKind.GearHost, "Art/Placeholder/enemy_gearhost" },
    };
    public static string IconPath(CardId c) { string p; return CardIcons.TryGetValue(c, out p) ? p : null; }
    public static string IconPath(EnemyKind k) { string p; return EnemyIcons.TryGetValue(k, out p) ? p : null; }
}
