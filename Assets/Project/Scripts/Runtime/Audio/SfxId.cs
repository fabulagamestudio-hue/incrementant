namespace Fabula.Incrementant.Audio
{
    /// <summary>Efeitos sonoros do jogo. Cada valor tem um som sintetizado em <see cref="SfxSynth"/> e regras de volume em <see cref="GameAudio"/>.</summary>
    public enum SfxId
    {
        // Interface
        UiClick,
        UiConfirm,
        UiDeny,
        UiTick,
        Mark,
        Unmark,
        Buy,
        // Colônia
        Dig,
        Drop,
        Build,
        Plant,
        EggLaid,
        AntBorn,
        AntDie,
        // Ataques de cupins
        RaidWarning,
        RaidStart,
        RaidEnd,
        TermiteHit,
        TermiteKilled,
        AntHurt,
        Crumble,
        GameOver,
        // Ambiente (em laço)
        Rain,
        // Sinos
        EmergencyBell,
        // Colônia: cada golpe da formiga num bloco (no fim da lista para não mudar o número dos que já existiam)
        BlockHit,
        // Colônia e mundo: eventos que não tinham som (2026-12-09)
        NutrientGain,
        NutrientGainRich,
        Munch,
        Equip,
        BroodLost,
        Escape,
        Drip,
        SweetDrip,
        Bubble,
        Rot,
        LeafFall,
        OreFall,
        RainStart,
        Thunder,
        // Pincel Chicote (2026-12-14)
        Whip,
        Count,
    }
}
