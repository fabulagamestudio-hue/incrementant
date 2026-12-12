using Fabula.Incrementant.Colony;
using Fabula.Incrementant.World;

namespace Fabula.Incrementant.AntFarm
{
    /// <summary>
    /// Botões de sandbox do Aprendiz (REQ-189, pedido do desenvolvedor em 2026-12-11): +100 nutrientes, invocar um ataque de
    /// cupins ou o bicho-pau e chamar chuva ou tempestade. Só valem no Aprendiz; o HUD mostra o painel e chama estes métodos.
    /// </summary>
    public sealed partial class AntFarmGame
    {
        /// <summary>Nutrientes que o botão +100 NUTRIENTES põe no saldo da rainha (não entram no total consumido).</summary>
        public const int SandboxNutrients = 100;

        /// <summary>Partida no Aprendiz: os botões de sandbox aparecem e funcionam.</summary>
        public bool SandboxEnabled => !_showcase && _colony != null && Menu.GameDifficultyScales.Unrestricted(Difficulty);

        /// <summary>Ataque de cupins em curso, do alerta até o último cupim sair ou morrer.</summary>
        public bool TermiteRaidUnderway => _colony != null && _colony.RaidState != RaidState.Calm;

        /// <summary>Bicho-pau no mapa (andando, cercando ou fugindo).</summary>
        public bool StickInsectUnderway => _colony != null && _colony.StickInsect != null;

        public void SandboxAddNutrients()
        {
            if (SandboxEnabled)
                _colony.AddNutrients(SandboxNutrients);
        }

        /// <summary>Ataque de cupins com o alerta de sempre, mesmo com os ataques desligados no Aprendiz.</summary>
        public void SandboxTermiteRaid()
        {
            if (SandboxEnabled && !TermiteRaidUnderway)
                _colony.ForceRaid();
        }

        /// <summary>O bicho-pau entra agora por uma borda sorteada, como o cheat F6.</summary>
        public void SandboxStickInsect()
        {
            if (SandboxEnabled && !StickInsectUnderway)
                _colony.SpawnStickInsect(UnityEngine.Random.value < 0.5f ? 1 : -1);
        }

        /// <summary>Chuva leve (<see cref="Weather.LightRain"/>) ou tempestade (<see cref="Weather.HeavyRain"/>) com a duração da automática.</summary>
        public void SandboxWeather(Weather kind)
        {
            if (!SandboxEnabled || _rain == null)
                return;
            _rain.Summon(kind);
            _colony.Raining = _rain.Weather == Weather.HeavyRain;
            if (_weather == _rain.Weather)
                return;
            Weather before = _weather;
            _weather = _rain.Weather;
            ApplyWeatherSound();
            PlayWeatherCue(before);
        }
    }
}
