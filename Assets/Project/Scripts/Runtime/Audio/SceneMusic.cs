using UnityEngine;

namespace Fabula.Incrementant.Audio
{
    /// <summary>Declara a música da cena: ao carregar, pede a faixa ao <see cref="MusicPlayer"/>, que faz o crossfade da anterior.</summary>
    public sealed class SceneMusic : MonoBehaviour
    {
        [SerializeField] AudioClip _track;
        [Tooltip("Segundos de transição desde a faixa anterior.")]
        [SerializeField, Min(0.1f)] float _fadeSeconds = MusicPlayer.DefaultFadeSeconds;
        [Tooltip("Toca a faixa de vez em quando em vez de em laço: uma vez, um silêncio sorteado e de novo.")]
        [SerializeField] bool _sporadic = true;
        [Tooltip("Silêncio entre uma vez e outra, em segundos (mínimo e máximo do sorteio).")]
        [SerializeField] Vector2 _silenceSeconds = new Vector2(60f, 180f);
        [Tooltip("Outras faixas sorteadas junto com a da cena a cada volta depois do silêncio (só de vez em quando). A primeira vez é sempre a da cena.")]
        [SerializeField] AudioClip[] _extraTracks;

        void Start()
        {
            if (_track == null)
                Debug.LogWarning($"{name}: SceneMusic sem faixa; rode o setup da cena para atribuir a música.", this);
            else if (_sporadic)
                MusicPlayer.Play(_track, _fadeSeconds, _silenceSeconds.x, _silenceSeconds.y, _extraTracks);
            else
                MusicPlayer.Play(_track, _fadeSeconds);
        }
    }
}
