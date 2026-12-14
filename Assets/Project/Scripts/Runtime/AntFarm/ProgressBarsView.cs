using System.Collections.Generic;
using Fabula.Incrementant.Juice;
using UnityEngine;

namespace Fabula.Incrementant.AntFarm
{
    /// <summary>
    /// Barras de progresso do que a colônia produz (KI-026), uma por elemento, com a arte do trilho de madeira
    /// (<see cref="ProgressBarArt"/>, REQ-201): enchimento na cor da função, cinza = o ciclo está pronto mas algo impede; a gota
    /// do orvalho enche de baixo para cima. A barra de HP dos blocos com dano (<see cref="AddHealth"/>) é fina e vai do verde ao
    /// vermelho. Uso por frame: <see cref="Begin"/>, uma chamada por barra, <see cref="End"/>. Os objetos são reaproveitados por
    /// ordem; o estado das animações (REQ-203, <see cref="BarFx"/>) segue a <see cref="Key"/> de cada elemento, que não muda quando
    /// outra barra aparece ou some. Uma barra que some cheia ganha o brilho de conclusão no último lugar em que esteve.
    /// </summary>
    public sealed class ProgressBarsView : MonoBehaviour
    {
        [Tooltip("Acima das formigas (AntSwarmView usa 10, e a barra da rainha 12 a 14).")]
        [SerializeField] int _sortingOrder = 12;

        ProgressBarArt _art;
        readonly List<WorldProgressBar> _bars = new List<WorldProgressBar>();
        int _used;
        bool _warned;

        /// <summary>Origem da barra, para a chave não colidir entre elementos de tipos diferentes na mesma célula.</summary>
        public enum Source : byte { Bed = 1, Brood, Furnace, Anvil, Stove, Dew, Damage, Cut, Waste, Corpse, Aphid, AphidBreed, HospitalBed }

        /// <summary>Chave estável de um elemento: a origem e um identificador dela (célula, id da cria ou do pulgão, ponto de queda).</summary>
        public static long Key(Source source, int id) => ((long)source << 32) | (uint)id;

        readonly Dictionary<long, BarFx> _fx = new Dictionary<long, BarFx>(256);
        readonly List<BarFx> _active = new List<BarFx>(256);
        readonly Stack<BarFx> _pool = new Stack<BarFx>();
        int _frame;
        bool _fresh = true; // primeiro quadro depois de tudo escondido: o HP que já estava baixo não conta como golpe

        public ProgressBarArt Art { get => _art; set => _art = value; }

        public void Begin()
        {
            _used = 0;
            _frame++;
        }

        /// <param name="center">Centro da barra no mundo.</param>
        /// <param name="width">Largura em células; a altura é 1.</param>
        /// <param name="progress">0 a 1.</param>
        /// <param name="fill">Cor da função.</param>
        /// <param name="blocked">Pronto, mas parado (enchimento cinza).</param>
        public void Add(long key, Vector3 center, float width, float progress, ProgressBarArt.Fill fill, bool blocked = false)
        {
            WorldProgressBar bar = Next();
            if (bar == null)
                return;
            BarFx fx = Fx(key, BarFx.Shape.Bar);
            fx.Fill = fill;
            bar.Place(center, width, Mathf.Clamp01(progress), blocked ? ProgressBarArt.Fill.Gray : fill, fx);
        }

        /// <summary>Gota do orvalho (1 célula), que enche de baixo para cima.</summary>
        public void AddDrop(long key, Vector3 center, float progress, bool blocked) =>
            Next()?.PlaceDrop(center, Mathf.Clamp01(progress), blocked, Fx(key, BarFx.Shape.Drop));

        /// <summary>Barra de HP de um bloco: fina, verde, amarela ou vermelha.</summary>
        /// <param name="health">0 a 1 (1 = sem dano).</param>
        public void AddHealth(long key, Vector3 center, float width, float health) =>
            Next()?.PlaceHealth(center, width, Mathf.Clamp01(health), Fx(key, BarFx.Shape.Health), _fresh);

        /// <summary>
        /// Fecha o frame: quem sumiu cheio ganha o brilho de conclusão no último lugar (enquanto ele dura); o estado dos demais é
        /// esquecido. Depois esconde as barras que não foram usadas.
        /// </summary>
        public void End()
        {
            float now = Time.unscaledTime;
            bool motion = Vfx.Motion, strong = Vfx.Strong;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                BarFx fx = _active[i];
                if (fx.SeenFrame == _frame)
                    continue;
                if (!fx.Ghost && motion && fx.Kind != BarFx.Shape.Health && fx.Last >= BarFx.CompleteThreshold)
                    fx.StartGhost(now);
                if (fx.Ghost && fx.Completing(now, motion, strong))
                {
                    Next()?.PlaceGhost(fx);
                    continue;
                }
                Release(i);
            }
            _fresh = false;
            HideUnused();
        }

        /// <summary>Esconde tudo e esquece os estados, sem brilho de conclusão (câmera afastada demais para as barras).</summary>
        public void Clear()
        {
            _used = 0;
            for (int i = _active.Count - 1; i >= 0; i--)
                Release(i);
            _fresh = true;
            HideUnused();
        }

        BarFx Fx(long key, BarFx.Shape kind)
        {
            if (!_fx.TryGetValue(key, out BarFx fx))
            {
                fx = _pool.Count > 0 ? _pool.Pop() : new BarFx(kind);
                fx.Reset(key, kind);
                _fx.Add(key, fx);
                _active.Add(fx);
            }
            else if (fx.Ghost || fx.Kind != kind)
                fx.Reset(key, kind); // o elemento voltou (canteiro replantado) durante o brilho: recomeça do zero
            fx.SeenFrame = _frame;
            return fx;
        }

        void Release(int index)
        {
            BarFx fx = _active[index];
            int last = _active.Count - 1;
            _active[index] = _active[last];
            _active.RemoveAt(last);
            _fx.Remove(fx.Key);
            _pool.Push(fx);
        }

        void HideUnused()
        {
            for (int i = _used; i < _bars.Count; i++)
            {
                if (!_bars[i].Visible)
                    break; // as seguintes já estavam escondidas
                _bars[i].Visible = false;
            }
        }

        WorldProgressBar Next()
        {
            if (_art == null || !_art.IsComplete)
            {
                if (!_warned)
                    Debug.LogWarning("[ProgressBarsView] ProgressBarArt ausente ou incompleta: rode Incrementant/Arte/Ligar arte das barras de progresso.", this);
                _warned = true;
                return null;
            }
            if (_used == _bars.Count)
                _bars.Add(new WorldProgressBar(_art, transform, "Bar" + _bars.Count, _sortingOrder));
            return _bars[_used++];
        }
    }
}
