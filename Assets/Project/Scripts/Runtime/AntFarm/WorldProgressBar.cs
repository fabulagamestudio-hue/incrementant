using Fabula.Incrementant.Juice;
using UnityEngine;

namespace Fabula.Incrementant.AntFarm
{
    /// <summary>
    /// Uma barra de progresso desenhada com a <see cref="ProgressBarArt"/> no mundo (trilho e enchimento em 9-slice, broto de
    /// folha, gota do orvalho). Usada pela <see cref="ProgressBarsView"/> e pela barra de postura da rainha
    /// (<see cref="AntSwarmView"/>). Tudo encaixado na grade de 16 px por célula. Com um <see cref="BarFx"/>, desenha também os
    /// efeitos do REQ-203 (faísca, brilho de conclusão, tremidinha e respiração do cinza, clarão e pedaço perdido do HP), com
    /// retângulos de pixel por cima da arte, respeitando <see cref="Vfx"/>.
    /// </summary>
    public sealed class WorldProgressBar
    {
        const float Px = 1f / ProgressBarArt.PixelsPerCell;

        readonly ProgressBarArt _art;
        readonly GameObject _root;
        static readonly Color SparkColor = new Color(1f, 0.97f, 0.75f, 1f); // fagulha quente
        const float HeadMinAlpha = 0.5f, HeadPulseHz = 5f;
        const float SparkSeconds = 0.45f;
        const int SparkRisePx = 7;
        static readonly Color SweepColor = new Color(1f, 1f, 0.92f, 0.75f);
        static readonly Color ReducedGlowColor = new Color(1f, 1f, 0.92f, 0.45f);
        static readonly Color HitFlashColor = new Color(1f, 1f, 1f, 0.9f);
        static readonly Color LagColor = new Color32(255, 243, 214, 220); // o mesmo claro da vida das formigas
        const int SweepBandPx = 3;
        static Sprite _pixel;

        readonly SpriteRenderer _track, _fill, _sprout, _glint;
        readonly int _sortingOrder;
        SpriteRenderer _lag; // só nas barras que já mostraram HP
        SpriteRenderer[] _sparks; // fagulhas da ponta, criadas na primeira vez
        float _z;
        Sprite[] _dropRows, _dropRowsGray; // um sprite por altura de enchimento da gota, criados na primeira vez

        public WorldProgressBar(ProgressBarArt art, Transform parent, string name, int sortingOrder)
        {
            _art = art;
            _root = new GameObject(name);
            _root.transform.SetParent(parent, false);
            _track = CreatePart("Track", sortingOrder);
            _fill = CreatePart("Fill", sortingOrder + 1);
            _sprout = CreatePart("Sprout", sortingOrder + 2);
            _glint = CreatePart("Glint", sortingOrder + 3);
            _sortingOrder = sortingOrder;
        }

        public bool Visible
        {
            get => _root.activeSelf;
            set { if (_root.activeSelf != value) _root.SetActive(value); }
        }

        /// <summary>Barra de 1 célula de altura e <paramref name="width"/> células de largura.</summary>
        /// <param name="fx">Estado de animação do elemento; nulo desenha a barra parada.</param>
        public void Place(Vector3 center, float width, float progress, ProgressBarArt.Fill fill, BarFx fx = null)
        {
            float now = Time.unscaledTime;
            if (fx != null)
            {
                fx.Center = center;
                fx.Width = width;
                if (fill != ProgressBarArt.Fill.Gray)
                    fx.Fill = fill;
                progress = fx.Track(progress, fill == ProgressBarArt.Fill.Gray, now, Time.unscaledDeltaTime, Vfx.Motion);
            }
            DrawBar(center, width, progress, fill, fx, now);
        }

        /// <summary>Brilho de conclusão de uma barra que já sumiu: cheia, na cor da função, no último lugar em que esteve.</summary>
        public void PlaceGhost(BarFx fx)
        {
            if (fx.Kind == BarFx.Shape.Drop)
                DrawDrop(fx.Center, 1f, false, fx, Time.unscaledTime);
            else
                DrawBar(fx.Center, fx.Width, 1f, fx.Fill, fx, Time.unscaledTime);
        }

        void DrawBar(Vector3 center, float width, float progress, ProgressBarArt.Fill fill, BarFx fx, float now)
        {
            Visible = true;
            _z = center.z;
            if (fx != null && Vfx.Strong)
                center.x += fx.ShakePixels(now) * Px;
            int widthPx = Mathf.Max(16, Mathf.RoundToInt(width * ProgressBarArt.PixelsPerCell));
            center = Snap(center, widthPx, 16);
            SetSliced(_track, _art.Track, center, widthPx, 16);
            Vector2Int inset = _art.FillInset;
            int filled = PlaceFill(_fill, _art.FillSprite(fill), center, widthPx, 16, inset, progress);
            bool blocked = fill == ProgressBarArt.Fill.Gray;
            _fill.color = fx != null && blocked && Vfx.Motion && !fx.Ghost ? new Color(1f, 1f, 1f, fx.BreathAlpha(now, Vfx.Strong)) : Color.white;
            HideLag();
            BarGlint(fx, center, widthPx, inset, filled, blocked, now);
            bool sprout = _art.Sprout != null && widthPx >= _art.SproutMinWidth * ProgressBarArt.PixelsPerCell;
            _sprout.enabled = sprout;
            if (sprout)
            {
                // Canto superior esquerdo do sprite no canto superior esquerdo do trilho.
                Vector2 size = _art.Sprout.rect.size;
                _sprout.sprite = _art.Sprout;
                SetMode(_sprout, SpriteDrawMode.Simple);
                _sprout.transform.position = center + new Vector3((-widthPx + size.x) * 0.5f * Px, (16f - size.y) * 0.5f * Px, 0f);
            }
        }

        /// <summary>HP fino de um bloco: trilho de 5 px e enchimento verde, amarelo ou vermelho.</summary>
        /// <param name="fresh">Primeira vez que a barra aparece depois de escondida (o HP atual não é golpe).</param>
        public void PlaceHealth(Vector3 center, float width, float health, BarFx fx = null, bool fresh = false)
        {
            Visible = true;
            float now = Time.unscaledTime;
            _z = center.z;
            fx?.TrackHealth(health, now, Time.unscaledDeltaTime, Vfx.Motion, fresh);
            int heightPx = Mathf.RoundToInt(_art.HealthTrack.rect.height);
            int widthPx = Mathf.Max(4, Mathf.RoundToInt(width * ProgressBarArt.PixelsPerCell));
            center = Snap(center, widthPx, heightPx);
            SetSliced(_track, _art.HealthTrack, center, widthPx, heightPx);
            Vector2Int inset = _art.HealthInset;
            int filled = PlaceFill(_fill, _art.HealthFill(health), center, widthPx, heightPx, inset, health);
            _fill.color = Color.white;
            _sprout.enabled = false;
            HideSparks();

            int inner = widthPx - 2 * inset.x;
            int fillHeight = heightPx - 2 * inset.y;
            float left = center.x - widthPx * 0.5f * Px + inset.x * Px;
            float bottom = center.y - fillHeight * 0.5f * Px;
            // Pedaço perdido claro, da ponta do HP até onde ele estava.
            int lagPx = fx != null ? Mathf.Clamp(Mathf.RoundToInt(inner * fx.Lag), 0, inner) : 0;
            if (lagPx > filled)
                DrawRect(EnsureLag(), left + filled * Px, bottom, lagPx - filled, fillHeight, LagColor);
            else
                HideLag();
            // Clarão branco curto sobre o HP que sobrou (só Completo).
            if (fx != null && Vfx.Strong && now < fx.FlashUntil && filled > 0)
                DrawRect(_glint, left, bottom, filled, fillHeight, HitFlashColor);
            else
                _glint.enabled = false;
        }

        /// <summary>Gota do orvalho (1 célula) que enche de baixo para cima; cinza quando a gota pronta está travada.</summary>
        public void PlaceDrop(Vector3 center, float progress, bool blocked, BarFx fx = null)
        {
            float now = Time.unscaledTime;
            if (fx != null)
            {
                fx.Center = center;
                progress = fx.Track(progress, blocked, now, Time.unscaledDeltaTime, Vfx.Motion);
            }
            DrawDrop(center, progress, blocked, fx, now);
        }

        void DrawDrop(Vector3 center, float progress, bool blocked, BarFx fx, float now)
        {
            Visible = true;
            _z = center.z;
            if (fx != null && Vfx.Strong)
                center.x += fx.ShakePixels(now) * Px;
            center = Snap(center, 16, 16);
            HideLag();
            HideSparks();
            DropGlint(fx, center, now);
            SetMode(_track, SpriteDrawMode.Simple);
            _track.enabled = true;
            _track.sprite = _art.DropFrame;
            _track.transform.position = center;
            _sprout.enabled = false;

            Vector2Int rows = _art.DropFillRows;
            int filled = Mathf.Clamp(Mathf.RoundToInt(rows.y * Mathf.Clamp01(progress)), 0, rows.y);
            _fill.enabled = filled > 0;
            _fill.color = fx != null && blocked && Vfx.Motion && !fx.Ghost ? new Color(1f, 1f, 1f, fx.BreathAlpha(now, Vfx.Strong)) : Color.white;
            if (filled == 0)
                return;
            Sprite[] cache = blocked ? (_dropRowsGray ??= new Sprite[rows.y + 1]) : (_dropRows ??= new Sprite[rows.y + 1]);
            if (cache[filled] == null)
            {
                Sprite source = _art.DropFill(blocked);
                Rect r = source.rect;
                cache[filled] = Sprite.Create(source.texture, new Rect(r.x, r.y + rows.x, r.width, filled), new Vector2(0.5f, 0f),
                                              ProgressBarArt.PixelsPerCell, 0, SpriteMeshType.FullRect);
            }
            SetMode(_fill, SpriteDrawMode.Simple);
            _fill.sprite = cache[filled];
            _fill.transform.position = center + new Vector3(0f, (rows.x - 8f) * Px, 0f);
        }

        /// <returns>Largura desenhada do enchimento, em pixels (0 quando ele some).</returns>
        int PlaceFill(SpriteRenderer renderer, Sprite sprite, Vector3 center, int widthPx, int heightPx, Vector2Int inset, float progress)
        {
            int inner = widthPx - 2 * inset.x;
            int filled = Mathf.Clamp(Mathf.RoundToInt(inner * Mathf.Clamp01(progress)), 0, inner);
            // Abaixo da borda direita do 9-slice o sprite deformaria: some até ter largura para a ponta clara.
            int min = Mathf.Max(1, Mathf.RoundToInt(sprite.border.x + sprite.border.z));
            renderer.enabled = filled >= min;
            if (!renderer.enabled)
                return 0;
            int fillHeight = heightPx - 2 * inset.y;
            float left = -widthPx * 0.5f + inset.x;
            SetSliced(renderer, sprite, center + new Vector3((left + filled * 0.5f) * Px, 0f, 0f), filled, fillHeight);
            return filled;
        }

        /// <summary>
        /// Barra comum: brilho de 3 px percorrendo o enchimento ao completar (Completo) ou enchimento claro (Reduzido); enquanto o
        /// progresso sobe, a ponta do enchimento pulsa em branco e duas fagulhas saltam dela para fora do trilho (só Completo).
        /// </summary>
        void BarGlint(BarFx fx, Vector3 center, int widthPx, Vector2Int inset, int filled, bool blocked, float now)
        {
            HideSparks();
            int inner = widthPx - 2 * inset.x;
            int fillHeight = 16 - 2 * inset.y;
            float left = center.x - widthPx * 0.5f * Px + inset.x * Px;
            float bottom = center.y - fillHeight * 0.5f * Px;
            bool strong = Vfx.Strong;
            if (fx != null && fx.Completing(now, Vfx.Motion, strong))
            {
                if (!strong)
                {
                    DrawRect(_glint, left, bottom, filled, fillHeight, ReducedGlowColor);
                    return;
                }
                int head = Mathf.RoundToInt(fx.CompleteT(now, true) * (inner + SweepBandPx));
                int from = Mathf.Max(0, head - SweepBandPx), to = Mathf.Min(inner, head);
                if (to > from)
                    DrawRect(_glint, left + from * Px, bottom, to - from, fillHeight, SweepColor);
                else
                    _glint.enabled = false;
                return;
            }
            if (fx != null && strong && !blocked && filled >= 3 && now < fx.SparkUntil)
            {
                // Cabeça: os 2 px da ponta, na altura toda, pulsando em branco.
                float pulse = 0.5f + 0.5f * Mathf.Sin((now + fx.Phase) * HeadPulseHz * 2f * Mathf.PI);
                DrawRect(_glint, left + (filled - 2) * Px, bottom, 2, fillHeight, new Color(1f, 1f, 1f, Mathf.Lerp(HeadMinAlpha, 1f, pulse)));
                // Fagulhas: uma sobe e outra desce da ponta, passam a borda do trilho e se apagam, defasadas.
                EnsureSparks();
                for (int i = 0; i < _sparks.Length; i++)
                {
                    float t = Mathf.Repeat((now + fx.Phase * SparkSeconds) / SparkSeconds + i * 0.5f, 1f);
                    int rise = Mathf.RoundToInt(t * SparkRisePx);
                    int drift = Mathf.RoundToInt(t * 2f);
                    int size = t < 0.5f ? 2 : 1; // nasce com 2 px e encolhe
                    float alpha = t < 0.6f ? 1f : (1f - t) / 0.4f; // opaca, só apaga no fim
                    float x = left + (filled - 1 + drift) * Px;
                    float y = i == 0 ? bottom + (fillHeight + rise) * Px : bottom - (rise + size) * Px;
                    DrawRect(_sparks[i], x, y, size, size, new Color(SparkColor.r, SparkColor.g, SparkColor.b, alpha));
                }
                return;
            }
            _glint.enabled = false;
        }

        /// <summary>Gota: ao completar, uma faixa clara de 2 px sobe pelo meio do enchimento (Completo) ou fica parada (Reduzido).</summary>
        void DropGlint(BarFx fx, Vector3 center, float now)
        {
            bool strong = Vfx.Strong;
            if (fx == null || !fx.Completing(now, Vfx.Motion, strong))
            {
                _glint.enabled = false;
                return;
            }
            Vector2Int rows = _art.DropFillRows;
            int usable = Mathf.Max(SweepBandPx, Mathf.RoundToInt(rows.y * 0.8f)); // a ponta da gota é estreita demais
            float left = center.x - 1f * Px;
            float bottom = center.y - 8f * Px + rows.x * Px;
            if (!strong)
            {
                DrawRect(_glint, left, bottom, 2, usable, ReducedGlowColor);
                return;
            }
            int head = Mathf.RoundToInt(fx.CompleteT(now, true) * (usable + SweepBandPx));
            int from = Mathf.Max(0, head - SweepBandPx), to = Mathf.Min(usable, head);
            if (to > from)
                DrawRect(_glint, left, bottom + from * Px, 2, to - from, SweepColor);
            else
                _glint.enabled = false;
        }

        /// <summary>Retângulo de pixels a partir do canto inferior esquerdo, em pixels da arte.</summary>
        void DrawRect(SpriteRenderer renderer, float left, float bottom, int widthPx, int heightPx, Color color)
        {
            if (widthPx <= 0 || heightPx <= 0)
            {
                renderer.enabled = false;
                return;
            }
            renderer.enabled = true;
            renderer.sprite = Pixel;
            renderer.color = color;
            renderer.transform.position = new Vector3(left + widthPx * 0.5f * Px, bottom + heightPx * 0.5f * Px, _z);
            renderer.transform.localScale = new Vector3(widthPx, heightPx, 1f);
        }

        SpriteRenderer EnsureLag() => _lag ??= CreatePart("Lag", _sortingOrder + 1);

        void EnsureSparks()
        {
            if (_sparks != null)
                return;
            _sparks = new SpriteRenderer[2];
            for (int i = 0; i < _sparks.Length; i++)
                _sparks[i] = CreatePart("Spark" + i, _sortingOrder + 3);
        }

        void HideSparks()
        {
            if (_sparks == null)
                return;
            for (int i = 0; i < _sparks.Length; i++)
                _sparks[i].enabled = false;
        }

        void HideLag()
        {
            if (_lag != null)
                _lag.enabled = false;
        }

        /// <summary>Sprite de 1 pixel branco (1/16 de célula), criado uma vez para os retângulos dos efeitos.</summary>
        static Sprite Pixel
        {
            get
            {
                if (_pixel == null)
                {
                    var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, name = "BarFxPixel" };
                    texture.SetPixel(0, 0, Color.white);
                    texture.Apply(false, true);
                    _pixel = Sprite.Create(texture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), ProgressBarArt.PixelsPerCell);
                    _pixel.name = "BarFxPixel";
                }
                return _pixel;
            }
        }

        static void SetSliced(SpriteRenderer renderer, Sprite sprite, Vector3 center, int widthPx, int heightPx)
        {
            renderer.enabled = true;
            renderer.sprite = sprite;
            SetMode(renderer, SpriteDrawMode.Sliced);
            renderer.size = new Vector2(widthPx * Px, heightPx * Px);
            renderer.transform.position = center;
        }

        /// <summary>
        /// Troca o modo de desenho com a escala em 1: a troca de Sliced para Simple converte o tamanho em escala do objeto, e a
        /// barra reaproveitada (a gota numa vez, uma barra comum na outra) ficava esticada.
        /// </summary>
        static void SetMode(SpriteRenderer renderer, SpriteDrawMode mode)
        {
            if (renderer.drawMode != mode)
                renderer.drawMode = mode;
            if (renderer.transform.localScale != Vector3.one)
                renderer.transform.localScale = Vector3.one;
        }

        /// <summary>Encaixa o centro para que as bordas da barra caiam na grade de pixels.</summary>
        static Vector3 Snap(Vector3 center, int widthPx, int heightPx)
        {
            float x = (Mathf.Round(center.x * ProgressBarArt.PixelsPerCell - widthPx * 0.5f) + widthPx * 0.5f) * Px;
            float y = (Mathf.Round(center.y * ProgressBarArt.PixelsPerCell - heightPx * 0.5f) + heightPx * 0.5f) * Px;
            return new Vector3(x, y, center.z);
        }

        SpriteRenderer CreatePart(string partName, int sortingOrder)
        {
            var go = new GameObject(partName);
            go.transform.SetParent(_root.transform, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = sortingOrder;
            return renderer;
        }
    }
}
