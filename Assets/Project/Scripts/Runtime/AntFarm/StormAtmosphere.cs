using Fabula.Incrementant.Juice;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Fabula.Incrementant.AntFarm
{
    /// <summary>Valores do clima da tempestade (REQ-170 e REQ-171), editáveis no <see cref="AntFarmGame"/>.</summary>
    [System.Serializable]
    public sealed class StormLookSettings
    {
        [Tooltip("Segundos (reais) para escurecer ao começar a tempestade e para clarear quando ela passa.")]
        [Min(0.1f)] public float FadeSeconds = 3f;
        [Tooltip("Exposição (EV) da tela inteira no auge da tempestade. Negativo escurece; o interior do formigueiro não pode ficar preto.")]
        [Range(-2f, 0f)] public float Exposure = -0.45f;
        [Tooltip("Saturação (-100 a 0) da tela inteira no auge da tempestade.")]
        [Range(-100f, 0f)] public float Saturation = -40f;
        [Tooltip("Tom frio multiplicado na tela inteira no auge da tempestade (branco = sem tom).")]
        public Color Tint = new Color(0.86f, 0.9f, 1f, 1f);
        [Tooltip("Quanto o céu vira cinza no auge (0 = azul de sempre, 1 = cinza puro).")]
        [Range(0f, 1f)] public float SkyGray = 0.85f;
        [Tooltip("Brilho do cinza do céu em relação à luminância do azul original.")]
        [Range(0.3f, 1.2f)] public float SkyGrayBrightness = 0.8f;

        [Header("Raio")]
        [Tooltip("Intervalo mínimo, em segundos reais, entre dois raios.")]
        [Min(1f)] public float StrikeMinSeconds = 8f;
        [Tooltip("Intervalo máximo, em segundos reais, entre dois raios.")]
        [Min(1f)] public float StrikeMaxSeconds = 20f;
        [Tooltip("Exposição (EV) somada no pico do clarão com Efeitos visuais = Completo.")]
        [Range(0f, 3f)] public float FlashExposure = 1.6f;
        [Tooltip("Exposição (EV) somada no pico do clarão com Efeitos visuais = Reduzido (um pulso só, sem piscar).")]
        [Range(0f, 3f)] public float ReducedFlashExposure = 0.5f;
    }

    /// <summary>
    /// Clima visual da tempestade (só a chuva forte; a leve fica como está): um Volume global próprio, criado em código e
    /// com prioridade acima do perfil da cena, escurece, dessatura e esfria a tela inteira, e o céu do cenário vira cinza
    /// (<see cref="SurfaceSceneryView.SetSkyStorm"/>), com transição suave ao entrar e sair. Durante a tempestade cai um raio
    /// a cada <see cref="StormLookSettings.StrikeMinSeconds"/> a <see cref="StormLookSettings.StrikeMaxSeconds"/> s: clarão
    /// pela exposição do mesmo Volume (forte e piscando no Completo, um pulso fraco no Reduzido, nenhum no Desligado, via
    /// <see cref="Vfx"/>) e o trovão, tocado por quem chama (<see cref="Step"/> devolve true). Guia: AntFarmGuide.md, "Tempestade".
    /// </summary>
    public sealed class StormAtmosphere : MonoBehaviour
    {
        const int VolumePriority = 10;

        StormLookSettings _settings;
        SurfaceSceneryView _scenery;
        Volume _volume;
        VolumeProfile _profile;
        ColorAdjustments _color;
        float _level;            // 0 = céu limpo, 1 = auge da tempestade
        float _skyLevelApplied = -1f;
        float _secondsToStrike = -1f;
        float _flashAge = float.MaxValue;
        bool _flashReduced;

        /// <summary>0 a 1: quanto da tempestade está na tela (com a transição).</summary>
        public float Level => _level;

        public static StormAtmosphere Create(Transform parent, StormLookSettings settings, SurfaceSceneryView scenery)
        {
            var go = new GameObject("StormAtmosphere") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            StormAtmosphere storm = go.AddComponent<StormAtmosphere>();
            storm._settings = settings ?? new StormLookSettings();
            storm._scenery = scenery;
            storm.Build();
            return storm;
        }

        void Build()
        {
            _profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _profile.name = "StormAtmosphere";
            _profile.hideFlags = HideFlags.DontSave;
            _color = _profile.Add<ColorAdjustments>(false);
            _color.postExposure.overrideState = true;
            _color.saturation.overrideState = true;
            _color.colorFilter.overrideState = true;
            _volume = gameObject.AddComponent<Volume>();
            _volume.isGlobal = true;
            _volume.priority = VolumePriority;
            _volume.sharedProfile = _profile;
            _volume.enabled = false;
        }

        // O perfil é criado em código: sem isto, cada partida deixaria uma cópia órfã na memória.
        void OnDestroy()
        {
            if (_profile != null)
                Destroy(_profile);
        }

        /// <summary>
        /// Avança a transição e o relógio dos raios. Chamar todo frame com o tempo real.
        /// </summary>
        /// <param name="storm">A tempestade está ativa (chuva forte).</param>
        /// <param name="paused">Jogo pausado: a transição termina, mas nenhum raio novo cai.</param>
        /// <returns>Caiu um raio neste frame (quem chama toca o trovão).</returns>
        public bool Step(bool storm, bool paused, float deltaTime)
        {
            _level = Mathf.MoveTowards(_level, storm ? 1f : 0f, deltaTime / Mathf.Max(0.1f, _settings.FadeSeconds));
            bool struck = false;
            if (!storm)
                _secondsToStrike = -1f;
            else if (!paused)
            {
                if (_secondsToStrike < 0f)
                    _secondsToStrike = RollStrikeInterval();
                _secondsToStrike -= deltaTime;
                if (_secondsToStrike <= 0f)
                {
                    Strike();
                    struck = true;
                }
            }
            _flashAge += deltaTime;
            Apply();
            return struck;
        }

        /// <summary>Clarão agora (o trovão é de quem chama) e o próximo raio sorteado de novo.</summary>
        public void Strike()
        {
            _secondsToStrike = RollStrikeInterval();
            if (!Vfx.Motion)
                return; // Desligado: só o som
            _flashAge = 0f;
            _flashReduced = !Vfx.Strong;
        }

        float RollStrikeInterval()
        {
            float min = Mathf.Min(_settings.StrikeMinSeconds, _settings.StrikeMaxSeconds);
            float max = Mathf.Max(_settings.StrikeMinSeconds, _settings.StrikeMaxSeconds);
            return Random.Range(min, max);
        }

        /// <summary>
        /// Brilho do clarão (0 a 1) pela idade dele: no Completo, um estouro curto e um segundo piscar mais fraco logo depois
        /// (raio de verdade tremula); no Reduzido, um pulso só, mais lento e sem piscar.
        /// </summary>
        float FlashIntensity()
        {
            float t = _flashAge;
            if (_flashReduced)
                return t < 0.6f ? Mathf.Exp(-t / 0.18f) : 0f;
            if (t >= 0.7f)
                return 0f;
            float first = Mathf.Exp(-t / 0.06f);
            float second = t >= 0.14f ? 0.7f * Mathf.Exp(-(t - 0.14f) / 0.12f) : 0f;
            return Mathf.Max(first, second);
        }

        void Apply()
        {
            float flash = FlashIntensity();
            float flashExposure = flash * (_flashReduced ? _settings.ReducedFlashExposure : _settings.FlashExposure);
            bool visible = _level > 0f || flashExposure > 0f;
            _volume.enabled = visible;
            if (visible)
            {
                // O clarão também tira o cinza por um instante: a luz do raio lava a cena.
                float look = _level * (1f - flash);
                _color.postExposure.value = _level * _settings.Exposure + flashExposure;
                _color.saturation.value = look * _settings.Saturation;
                _color.colorFilter.value = Color.Lerp(Color.white, _settings.Tint, look);
            }

            // O céu só é repintado quando o nível muda o bastante para trocar um tom de cor.
            float sky = _level * _settings.SkyGray;
            if (_scenery != null && (Mathf.Abs(sky - _skyLevelApplied) >= 1f / 255f || (sky == 0f && _skyLevelApplied != 0f)))
            {
                _skyLevelApplied = sky;
                _scenery.SetSkyStorm(sky, _settings.SkyGrayBrightness);
            }
        }
    }
}
