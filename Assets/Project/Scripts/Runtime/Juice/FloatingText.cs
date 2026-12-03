using UnityEngine;
using UnityEngine.UI;

namespace Fabula.Incrementant.Juice
{
    /// <summary>
    /// Números flutuantes ("+12", "-40", "-1"): textos que sobem e somem. Canvas Overlay próprio, abaixo do HUD, com um
    /// pool fixo de <see cref="Capacity"/> textos (sem alocação por disparo; ao estourar, recicla o mais antigo). Pode
    /// ancorar no mundo (reprojeta todo quadro pela câmera) ou na tela. Ganho, dano e gasto repetidos são somados numa
    /// janela por canal (<see cref="Gain"/>, <see cref="Hurt"/>, <see cref="Spent"/>), ancorados onde o primeiro aconteceu.
    /// O canvas copia o <see cref="CanvasScaler"/> do HUD, então fonte e subida acompanham a escala da interface.
    /// Completo = sobe e some; Reduzido = fica parado e some; Desligado = nada. Tempo não escalado. Os números de dano
    /// (<see cref="Damage"/>) saem na hora, com golpe (nascem pequenos, estouram e assentam), e somam os golpes seguintes no
    /// mesmo alvo enquanto o número é novo.
    /// </summary>
    public sealed class FloatingText : MonoBehaviour
    {
        public const int Capacity = 24;   // 12 até 2026-10-26; os números de dano dividem o pool
        const int FontSize = 24;               // múltiplo de 8: a fonte é Press Start 2P (unidades do canvas de referência)
        const float Life = 0.9f;
        const float RisePixels = 44f;          // unidades do canvas de referência; multiplicado pelo scaleFactor
        const float GainWindow = 0.5f;
        const float HurtWindow = 0.3f;
        const float SpentWindow = 0.5f;
        // Números de dano (pedido do desenvolvedor em 2026-10-26). Valores provisórios até o playtest.
        const float DamageLife = 0.8f;
        const float KillLife = 1.05f;
        const float DamageMerge = 0.14f;       // golpe no mesmo alvo dentro disto soma no número que já está na tela
        const float PopSeconds = 0.16f;
        const float DamageRisePixels = 36f;
        const float DamageDriftPixels = 14f;
        const float MaxTilt = 12f;             // graus; endireita durante o golpe
        public static readonly Color DealtColor = new Color32(255, 243, 214, 255);
        public static readonly Color KillColor = GoldColor;

        public static readonly Color GoldColor = new Color32(232, 214, 92, 255);
        public static readonly Color LossColor = new Color32(200, 72, 60, 255);

        // Soma de um tipo de número; o texto sai onde o primeiro evento da janela aconteceu.
        struct Channel
        {
            public FxAggregator Sum;
            public bool World;
            public Vector3 Anchor;
            public string Sign;
            public Color Color;
        }

        const int GainChannel = 0;
        const int HurtChannel = 1;
        const int SpentChannel = 2;

        struct Item
        {
            public Text Text;
            public bool Active;
            public bool World;
            public Vector3 Anchor;   // mundo ou tela, conforme World
            public float Age;
            public Color Color;
            // Só nos números de dano: golpe, tamanho pela magnitude, arco para um lado e soma dos golpes no mesmo alvo.
            public bool Damage;
            public float Life;
            public float Size;
            public float Tilt;
            public float Drift;
            public Vector2Int Cell;
            public bool ToAnt;
            public bool Killed;
            public float Sum;
        }

        Item[] _items;
        Camera _camera;
        Canvas _canvas;
        readonly Channel[] _channels =
        {
            new Channel { Sum = new FxAggregator(GainWindow), World = true, Sign = "+", Color = GoldColor },
            new Channel { Sum = new FxAggregator(HurtWindow), World = true, Sign = "-", Color = LossColor },
            new Channel { Sum = new FxAggregator(SpentWindow), World = false, Sign = "-", Color = LossColor },
        };

        /// <summary>
        /// Cria o canvas e o pool. O objeto não tem pai: quem cria o destrói junto com o HUD. <paramref name="hudScaler"/>
        /// (opcional) é copiado para que os números tenham a mesma escala da interface.
        /// </summary>
        public static FloatingText Create(Font font, Camera camera, CanvasScaler hudScaler = null)
        {
            var go = new GameObject("FloatingText", typeof(RectTransform), typeof(Canvas));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = -1; // abaixo do HUD (ordem 0): menus e painéis cobrem os números
            if (hudScaler != null)
            {
                var scaler = go.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = hudScaler.uiScaleMode;
                scaler.referenceResolution = hudScaler.referenceResolution;
                scaler.screenMatchMode = hudScaler.screenMatchMode;
                scaler.matchWidthOrHeight = hudScaler.matchWidthOrHeight;
                scaler.scaleFactor = hudScaler.scaleFactor;
            }
            FloatingText ft = go.AddComponent<FloatingText>();
            ft._camera = camera;
            ft._canvas = canvas;
            ft.Build(font);
            return ft;
        }

        void Build(Font font)
        {
            _items = new Item[Capacity];
            for (int i = 0; i < Capacity; i++)
            {
                var go = new GameObject($"Text_{i:00}", typeof(RectTransform), typeof(Text), typeof(Outline));
                go.transform.SetParent(transform, false);
                var text = go.GetComponent<Text>();
                text.font = font;
                text.fontSize = FontSize;
                text.alignment = TextAnchor.MiddleCenter;
                text.horizontalOverflow = HorizontalWrapMode.Overflow;
                text.verticalOverflow = VerticalWrapMode.Overflow;
                text.raycastTarget = false; // não bloqueia o clique no mundo
                var outline = go.GetComponent<Outline>();
                outline.effectColor = new Color(0.12f, 0.08f, 0.05f, 1f);
                outline.effectDistance = new Vector2(2f, -2f);
                go.SetActive(false);
                _items[i].Text = text;
            }
        }

        /// <summary>Soma <paramref name="amount"/> ao ganho pendente; sai como "+N" dourado quando a janela vence.</summary>
        public void Gain(int amount, Vector3 world) => Add(GainChannel, amount, world);

        /// <summary>Soma dano recebido (formigas feridas); sai como "-N" vermelho-terra onde o primeiro golpe da janela caiu.</summary>
        public void Hurt(int amount, Vector3 world) => Add(HurtChannel, amount, world);

        /// <summary>Soma nutrientes gastos; sai como "-N" vermelho-terra no ponto de tela dado (o cartão do contador).</summary>
        public void Spent(int amount, Vector2 screen) => Add(SpentChannel, amount, screen);

        void Add(int channel, int amount, Vector3 anchor)
        {
            if (!Vfx.Motion || amount <= 0)
                return;
            ref Channel ch = ref _channels[channel];
            if (!ch.Sum.Open)
                ch.Anchor = anchor;
            ch.Sum.Add(amount, Time.unscaledTime);
        }

        /// <summary>
        /// Número de dano na célula do golpe: claro no dano causado aos cupins, vermelho-terra no recebido pelas formigas e
        /// dourado, maior e mais demorado no golpe que mata. Sai na hora; um golpe no mesmo alvo enquanto o número tem menos de
        /// <see cref="DamageMerge"/> s soma nele e refaz o golpe. O tamanho cresce com o dano (logaritmo, de 0,9× a 1,7×).
        /// </summary>
        public void Damage(Vector3 world, Vector2Int cell, float amount, bool toAnt, bool killed)
        {
            if (_items == null || !Vfx.Motion || amount <= 0f || !OnScreen(world))
                return;
            for (int i = 0; i < _items.Length; i++)
            {
                ref Item open = ref _items[i];
                if (!open.Active || !open.Damage || open.Age >= DamageMerge || open.Cell != cell || open.ToAnt != toAnt || open.Killed)
                    continue;
                open.Sum += amount;
                open.Killed = killed;
                StyleDamage(ref open);
                open.Age = 0f;
                Place(ref open, 0f);
                return;
            }
            int slot = Spawn(true, world, string.Empty, DealtColor);
            ref Item item = ref _items[slot];
            item.Damage = true;
            item.Cell = cell;
            item.ToAnt = toAnt;
            item.Killed = killed;
            item.Sum = amount;
            item.Tilt = Random.Range(-MaxTilt, MaxTilt);
            item.Drift = Random.Range(-1f, 1f);
            StyleDamage(ref item);
            Place(ref item, 0f);
        }

        void StyleDamage(ref Item item)
        {
            item.Color = item.Killed ? KillColor : item.ToAnt ? LossColor : DealtColor;
            item.Life = item.Killed ? KillLife : DamageLife;
            item.Size = DamageSize(item.Sum) * (item.Killed ? 1.3f : 1f);
            item.Text.text = "-" + FormatDamage(item.Sum, Texts.Loc.Code);
            item.Text.color = item.Color;
        }

        /// <summary>Escala do número pelo dano: ~1 no golpe de 1, ~1,3 no de 6, no máximo 1,7.</summary>
        public static float DamageSize(float amount) => Mathf.Clamp(0.85f + 0.25f * Mathf.Log(1f + Mathf.Max(0f, amount)), 0.9f, 1.7f);

        /// <summary>Dano sem casas quando é inteiro (ou 10 ou mais), senão com uma casa e a vírgula do português.</summary>
        public static string FormatDamage(float amount, string language)
        {
            float rounded = Mathf.Round(amount * 10f) / 10f;
            if (rounded >= 10f || Mathf.Approximately(rounded, Mathf.Round(rounded)))
                return Mathf.RoundToInt(rounded).ToString(System.Globalization.CultureInfo.InvariantCulture);
            string text = rounded.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
            return language != null && language.StartsWith("pt") ? text.Replace('.', ',') : text;
        }

        bool OnScreen(Vector3 world)
        {
            if (_camera == null)
                return false;
            Vector3 v = _camera.WorldToViewportPoint(world);
            return v.x >= -0.05f && v.x <= 1.05f && v.y >= -0.05f && v.y <= 1.05f;
        }

        public void SpawnWorld(Vector3 world, string text, Color color) => Spawn(true, world, text, color);

        public void SpawnScreen(Vector2 screen, string text, Color color) => Spawn(false, screen, text, color);

        int Spawn(bool world, Vector3 anchor, string text, Color color)
        {
            if (_items == null || !Vfx.Motion)
                return 0;
            int slot = 0;
            float oldest = -1f;
            for (int i = 0; i < _items.Length; i++)
            {
                if (!_items[i].Active)
                {
                    slot = i;
                    oldest = float.PositiveInfinity;
                    break;
                }
                if (_items[i].Age > oldest)
                {
                    oldest = _items[i].Age;
                    slot = i;
                }
            }
            Item item = _items[slot];
            item.Active = true;
            item.World = world;
            item.Anchor = anchor;
            item.Age = 0f;
            item.Color = color;
            item.Text.text = text;
            item.Text.color = color;
            item.Damage = false;
            item.Life = Life;
            item.Size = 1f;
            item.Tilt = 0f;
            item.Text.rectTransform.localScale = Vector3.one;
            item.Text.rectTransform.localRotation = Quaternion.identity;
            item.Text.gameObject.SetActive(true);
            _items[slot] = item;
            Place(ref _items[slot], 0f);
            return slot;
        }

        void Update()
        {
            if (_items == null)
                return;
            for (int c = 0; c < _channels.Length; c++)
            {
                // Um texto por janela (no máximo ~2-3 por segundo por canal): a string do número é a única alocação.
                if (_channels[c].Sum.TryFlush(Time.unscaledTime, out int total) && total > 0)
                    Spawn(_channels[c].World, _channels[c].Anchor, _channels[c].Sign + total, _channels[c].Color);
            }

            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < _items.Length; i++)
            {
                if (!_items[i].Active)
                    continue;
                _items[i].Age += dt;
                float t = _items[i].Age / _items[i].Life;
                if (t >= 1f || !Vfx.Motion)
                {
                    _items[i].Active = false;
                    _items[i].Text.gameObject.SetActive(false);
                    continue;
                }
                Place(ref _items[i], t);
            }
        }

        void Place(ref Item item, float t)
        {
            Vector2 screen;
            if (item.World)
            {
                if (_camera == null)
                    return;
                Vector3 p = _camera.WorldToScreenPoint(item.Anchor);
                screen = new Vector2(p.x, p.y);
            }
            else
            {
                screen = item.Anchor;
            }
            float scale = _canvas != null ? _canvas.scaleFactor : 1f;
            if (item.Damage)
            {
                PlaceDamage(ref item, screen, scale);
                return;
            }
            float rise = Vfx.Strong ? RisePixels * scale * Easing.OutCubic(t) : 0f;
            item.Text.rectTransform.position = new Vector3(Mathf.Round(screen.x), Mathf.Round(screen.y + rise), 0f);
            // Cheio até 60% da vida, depois some.
            Color c = item.Color;
            c.a = t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
            item.Text.color = c;
        }

        /// <summary>
        /// Golpe do número de dano: nasce a 0,5 do tamanho, estoura a 1,35 e assenta em 1 em <see cref="PopSeconds"/>,
        /// endireitando da inclinação sorteada; depois sobe em arco para um lado e some no fim. Reduzido: sem golpe nem arco.
        /// </summary>
        void PlaceDamage(ref Item item, Vector2 screen, float scale)
        {
            float t = item.Age / item.Life;
            float pop = Mathf.Clamp01(item.Age / PopSeconds);
            float punch = !Vfx.Strong ? 1f
                : pop < 0.4f ? Mathf.Lerp(0.5f, 1.35f, Easing.OutQuad(pop / 0.4f))
                : Mathf.Lerp(1.35f, 1f, Easing.OutCubic((pop - 0.4f) / 0.6f));
            float rise = Vfx.Strong ? DamageRisePixels * scale * Easing.OutCubic(t) : 0f;
            float drift = Vfx.Strong ? DamageDriftPixels * scale * item.Drift * t : 0f;
            RectTransform rect = item.Text.rectTransform;
            rect.position = new Vector3(Mathf.Round(screen.x + drift), Mathf.Round(screen.y + rise + 10f * scale), 0f);
            float size = item.Size * punch;
            rect.localScale = new Vector3(size, size, 1f);
            rect.localRotation = Quaternion.Euler(0f, 0f, Vfx.Strong ? item.Tilt * (1f - pop) : 0f);
            Color c = item.Color;
            c.a = t < 0.65f ? 1f : 1f - (t - 0.65f) / 0.35f;
            item.Text.color = c;
        }
    }
}
