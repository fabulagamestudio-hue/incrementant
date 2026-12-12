using UnityEngine;

namespace Fabula.Incrementant.AntFarm
{
    /// <summary>
    /// Sprites das barras de progresso do mundo (REQ-200/REQ-201): trilho de madeira com enchimento contínuo por função, broto
    /// de folha nas barras de 3 células ou mais, HP fino e a gota do orvalho. PNGs em <c>Assets/Project/Art/UI/Sprites/progress/world</c>
    /// (16 px por célula, 9-slice no <c>UiSpriteImporter</c>); o asset é preenchido pelo setup da cena.
    /// </summary>
    [CreateAssetMenu(menuName = "Incrementant/Progress Bar Art", fileName = "ProgressBarArt")]
    public sealed class ProgressBarArt : ScriptableObject
    {
        /// <summary>Cor do enchimento por função (escolha do desenvolvedor em 2026-12-12: uma cor por função).</summary>
        public enum Fill { Gold, Magenta, Teal, Gray }

        [Header("Barra (1 célula de altura)")]
        [SerializeField] Sprite _track;
        [SerializeField] Sprite _fillGold;
        [SerializeField] Sprite _fillMagenta;
        [SerializeField] Sprite _fillTeal;
        [SerializeField] Sprite _fillGray;
        [SerializeField] Sprite _sprout;
        [Tooltip("Folga do enchimento dentro do trilho, em pixels (x = cada lado, y = embaixo e em cima).")]
        [SerializeField] Vector2Int _fillInset = new Vector2Int(3, 4);
        [Tooltip("Largura mínima, em células, para o broto de folha aparecer.")]
        [SerializeField, Min(0f)] float _sproutMinWidth = 3f;

        [Header("HP dos blocos")]
        [SerializeField] Sprite _healthTrack;
        [SerializeField] Sprite _healthGreen;
        [SerializeField] Sprite _healthYellow;
        [SerializeField] Sprite _healthRed;
        [SerializeField] Vector2Int _healthInset = new Vector2Int(1, 1);

        [Header("Gota do orvalho (16x16, enche de baixo para cima)")]
        [SerializeField] Sprite _dropFrame;
        [SerializeField] Sprite _dropFill;
        [SerializeField] Sprite _dropFillGray;
        [Tooltip("Primeira linha (de baixo, em pixels) e número de linhas úteis do enchimento da gota.")]
        [SerializeField] Vector2Int _dropFillRows = new Vector2Int(2, 11);

        public const float PixelsPerCell = 16f;

        public Sprite Track => _track;
        public Sprite Sprout => _sprout;
        public Vector2Int FillInset => _fillInset;
        public float SproutMinWidth => _sproutMinWidth;
        public Sprite HealthTrack => _healthTrack;
        public Vector2Int HealthInset => _healthInset;
        public Sprite DropFrame => _dropFrame;
        public Vector2Int DropFillRows => _dropFillRows;

        public bool IsComplete => _track != null && _fillGold != null && _fillMagenta != null && _fillTeal != null && _fillGray != null
                                  && _healthTrack != null && _healthGreen != null && _healthYellow != null && _healthRed != null
                                  && _dropFrame != null && _dropFill != null && _dropFillGray != null;

        public Sprite FillSprite(Fill fill) => fill switch
        {
            Fill.Magenta => _fillMagenta,
            Fill.Teal => _fillTeal,
            Fill.Gray => _fillGray,
            _ => _fillGold,
        };

        /// <summary>Verde acima de 2/3, amarelo acima de 1/3, vermelho abaixo (o HP antes ia do verde ao vermelho em degradê).</summary>
        public Sprite HealthFill(float health) => health > 2f / 3f ? _healthGreen : health > 1f / 3f ? _healthYellow : _healthRed;

        public Sprite DropFill(bool blocked) => blocked ? _dropFillGray : _dropFill;
    }
}
