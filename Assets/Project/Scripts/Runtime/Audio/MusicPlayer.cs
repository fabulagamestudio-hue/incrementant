using System.Collections.Generic;
using Fabula.Incrementant.Settings;
using UnityEngine;

namespace Fabula.Incrementant.Audio
{
    /// <summary>
    /// Serviço de música. Dois <see cref="AudioSource"/> num objeto que sobrevive às cenas se revezam: ao pedir outra faixa,
    /// a atual some e a nova entra ao mesmo tempo (crossfade), sem corte seco. Pedir a faixa que já toca não faz nada, então
    /// cada cena só declara a sua (<see cref="SceneMusic"/>). A faixa pode tocar em laço ou de vez em quando: toca uma vez,
    /// some com fade antes do fim, fica um silêncio sorteado e volta, sorteando a próxima entre a faixa da cena e as extras (pedidos do desenvolvedor em
    /// 2026-10-26). O volume final é
    /// <see cref="GameSettings.MusicVolume"/> por cima do nível do fade; o geral entra pelo <see cref="AudioListener.volume"/>.
    /// </summary>
    public static class MusicPlayer
    {
        /// <summary>Duração padrão da transição entre faixas, em segundos.</summary>
        public const float DefaultFadeSeconds = 2.5f;

        static Runner _runner;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _runner = null;

        /// <summary>Passa a tocar <paramref name="clip"/> em laço, com crossfade. <c>null</c> faz a música atual sumir.</summary>
        public static void Play(AudioClip clip, float fadeSeconds = DefaultFadeSeconds) => Play(clip, fadeSeconds, 0f, 0f);

        /// <summary>
        /// Passa a tocar <paramref name="clip"/> com crossfade. Com <paramref name="maxSilence"/> &gt; 0 a faixa toca uma vez e,
        /// depois de um silêncio sorteado entre <paramref name="minSilence"/> e <paramref name="maxSilence"/> segundos, toca de
        /// novo; com 0 fica em laço. Cada volta depois do silêncio sorteia entre <paramref name="clip"/> e
        /// <paramref name="extras"/>, sem repetir a que acabou de tocar. <c>null</c> faz a música atual sumir.
        /// </summary>
        public static void Play(AudioClip clip, float fadeSeconds, float minSilence, float maxSilence, AudioClip[] extras = null)
        {
            if (!Application.isPlaying)
                return;
            if (_runner == null)
            {
                if (clip == null)
                    return;
                var go = new GameObject("MusicPlayer");
                Object.DontDestroyOnLoad(go);
                _runner = go.AddComponent<Runner>();
            }
            _runner.Crossfade(clip, Mathf.Max(0.01f, fadeSeconds), Mathf.Max(0f, minSilence), Mathf.Max(0f, maxSilence, minSilence), extras);
        }

        sealed class Runner : MonoBehaviour
        {
            sealed class Voice
            {
                public AudioSource Source;
                public float Level;
                public float Target;
            }

            Voice[] _voices;
            int _active;
            float _fadeSeconds = DefaultFadeSeconds;
            // Faixa da cena (pedir a mesma não reinicia nada) e o sorteio das voltas: ela mais as extras.
            AudioClip _track;
            readonly List<AudioClip> _pool = new();
            float _minSilence, _maxSilence;
            // Tempo (não escalado) em que a faixa volta depois do silêncio; negativo = não está em silêncio.
            float _nextStart = -1f;

            bool Sporadic => _maxSilence > 0f;

            void Awake()
            {
                _voices = new Voice[2];
                for (int i = 0; i < _voices.Length; i++)
                {
                    AudioSource source = gameObject.AddComponent<AudioSource>();
                    source.playOnAwake = false;
                    source.spatialBlend = 0f;
                    _voices[i] = new Voice { Source = source };
                }
            }

            public void Crossfade(AudioClip clip, float fadeSeconds, float minSilence, float maxSilence, AudioClip[] extras)
            {
                // A mesma faixa (recarregar a cena) segue de onde está, inclusive no meio do silêncio.
                if (clip != null && clip == _track)
                {
                    SetPool(clip, extras);
                    _minSilence = minSilence;
                    _maxSilence = maxSilence;
                    _voices[_active].Source.loop = !Sporadic;
                    return;
                }
                if (clip == null && _track == null)
                    return;
                _fadeSeconds = fadeSeconds;
                _track = clip;
                SetPool(clip, extras);
                _minSilence = minSilence;
                _maxSilence = maxSilence;
                _nextStart = -1f;
                _voices[_active].Target = 0f;
                if (clip == null)
                    return;

                _active = 1 - _active;
                Voice next = _voices[_active];
                next.Source.Stop();
                next.Source.clip = clip;
                next.Source.loop = !Sporadic;
                next.Level = 0f;
                next.Target = 1f;
                next.Source.Play();
            }

            void SetPool(AudioClip clip, AudioClip[] extras)
            {
                _pool.Clear();
                if (clip == null)
                    return;
                _pool.Add(clip);
                if (extras == null)
                    return;
                foreach (AudioClip extra in extras)
                    if (extra != null && !_pool.Contains(extra))
                        _pool.Add(extra);
            }

            /// <summary>Sorteia a próxima volta, sem repetir <paramref name="last"/> quando há outra opção.</summary>
            AudioClip PickNext(AudioClip last)
            {
                if (_pool.Count <= 1)
                    return _track;
                int index = Random.Range(0, _pool.Count - 1);
                int lastIndex = _pool.IndexOf(last);
                if (lastIndex >= 0 && index >= lastIndex)
                    index++;
                return _pool[index];
            }

            void Update()
            {
                float step = Time.unscaledDeltaTime / _fadeSeconds;
                float music = GameSettings.MusicVolume;
                foreach (Voice voice in _voices)
                {
                    voice.Level = Mathf.MoveTowards(voice.Level, voice.Target, step);
                    voice.Source.volume = voice.Level * music;
                    if (voice.Level <= 0f && voice.Target <= 0f && voice.Source.isPlaying)
                        voice.Source.Stop();
                }
                if (_track == null || !Sporadic)
                    return;

                Voice active = _voices[_active];
                float now = Time.unscaledTime;
                if (_nextStart < 0f && active.Target > 0f)
                {
                    // Perto do fim, a faixa some no mesmo ritmo do crossfade, sem o corte seco do fim do arquivo
                    // (as faixas são feitas para laço); o silêncio conta a partir do fim real.
                    AudioClip clip = active.Source.clip;
                    float remaining = clip != null ? clip.length - active.Source.time : 0f;
                    if (!active.Source.isPlaying)
                    {
                        active.Target = 0f;
                        active.Level = 0f;
                        _nextStart = now + Random.Range(_minSilence, _maxSilence);
                    }
                    else if (remaining <= _fadeSeconds * active.Level)
                    {
                        active.Target = 0f;
                        _nextStart = now + remaining + Random.Range(_minSilence, _maxSilence);
                    }
                }
                else if (now >= _nextStart)
                {
                    _nextStart = -1f;
                    active.Source.clip = PickNext(active.Source.clip);
                    active.Source.time = 0f;
                    active.Level = 0f;
                    active.Target = 1f;
                    active.Source.Play();
                }
            }
        }
    }
}
