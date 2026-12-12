using System.Collections.Generic;

namespace Fabula.Incrementant.World
{
    /// <summary>
    /// Fortificação das paredes contra a chuva (REQ-104, regras do desenvolvedor em 2026-12-03). O valor gravado na célula
    /// (<see cref="PixelGrid.GetFortify"/>) diz o que a formiga encaixou nela e vai para o save: não renumerar.
    /// </summary>
    public static class Fortification
    {
        public const byte None = 0;
        /// <summary>Etapa 1: terra batida. A erosão demora mais e a infiltração não a amolece.</summary>
        public const byte Earth = 1;
        /// <summary>Etapa 2: pedra. Não sofre erosão.</summary>
        public const byte Stone = 2;
        /// <summary>Etapa 3: barra de cobre, ferro ou ouro (3, 4 e 5: a barra volta como item ao cavar). Não sofre erosão.</summary>
        public const byte CopperBar = 3;
        public const byte IronBar = 4;
        public const byte GoldBar = 5;
        /// <summary>Maior valor gravado (cabe em 3 bits no save).</summary>
        public const byte MaxValue = GoldBar;
        public const int MaxTier = 3;

        /// <summary>Etapa (1 a 3) de um valor gravado; 0 sem fortificação.</summary>
        public static int TierOf(byte value) => value >= CopperBar ? 3 : value;

        /// <summary>Etapa do material que a formiga leva na boca: terra 1, pedra 2, barra 3; 0 se não fortifica.</summary>
        public static int TierOfCarried(CellMaterial material)
        {
            if (material == CellMaterial.Rock)
                return 2;
            if (material >= CellMaterial.CopperBar && material <= CellMaterial.GoldBar)
                return 3;
            return IsEarth(material) ? 1 : 0;
        }

        /// <summary>Terra que serve de material da etapa 1 (a mesma que a formiga cava e despeja).</summary>
        public static bool IsEarth(CellMaterial material) =>
            material == CellMaterial.Dirt || material == CellMaterial.Grass || material == CellMaterial.Spoil ||
            material == CellMaterial.PackedSpoil || material == CellMaterial.Mud || material == CellMaterial.Compost;

        /// <summary>Valor gravado quando a formiga encaixa o material na parede (também o alvo da marca que ele atende).</summary>
        public static byte ValueOf(CellMaterial carried)
        {
            switch (TierOfCarried(carried))
            {
                case 1: return Earth;
                case 2: return Stone;
                case 3: return (byte)(CopperBar + ((int)carried - (int)CellMaterial.CopperBar));
                default: return None;
            }
        }

        /// <summary>Item que volta ao cavar a parede: terra, pedra ou a barra encaixada.</summary>
        public static CellMaterial ItemOf(byte value)
        {
            switch (value)
            {
                case Earth: return CellMaterial.Dirt;
                case Stone: return CellMaterial.Rock;
                case CopperBar:
                case IronBar:
                case GoldBar: return (CellMaterial)((int)CellMaterial.CopperBar + value - CopperBar);
                default: return CellMaterial.Empty;
            }
        }

        /// <summary>Valor válido para gravar ou marcar (1 a <see cref="MaxValue"/>).</summary>
        public static bool IsValue(byte value) => value != None && value <= MaxValue;

        /// <summary>Parede que pode ser fortificada: a terra que a água amolece (<see cref="CellMaterials.IsErodible"/>).</summary>
        public static bool CanFortify(CellMaterial material) => CellMaterials.IsErodible(material);
    }

    /// <summary>
    /// Pincel Fortificar e fortificação das paredes (REQ-104). A marca é do lugar, como a do Reparar, e guarda o material
    /// escolhido no pincel (o valor de <see cref="Fortification"/> que a parede vai receber, 2026-12-03): melhorar ou piorar,
    /// a formiga encaixa esse material e a marca some. O valor da fortificação é da parede: some quando o material muda
    /// (erosão, cupins) e, quando a célula é cavada, o material encaixado volta como item solto no lugar.
    /// </summary>
    public sealed partial class PixelGrid
    {
        // Criados no primeiro uso: a maioria dos mapas não fortifica nada.
        byte[] _fortifyTarget;
        byte[] _fortify;
        readonly HashSet<int> _fortifyMarkedCells = new HashSet<int>();

        /// <summary>Células com marca de fortificação.</summary>
        public int FortifyMarkedCount => _fortifyMarkedCells.Count;

        /// <summary>Células com marca de fortificação (índice = y * Width + x).</summary>
        public IReadOnlyCollection<int> FortifyMarkedCells => _fortifyMarkedCells;

        /// <summary>Paredes fortificadas agora.</summary>
        public int FortifiedCount { get; private set; }

        /// <summary>Muda quando uma marca de fortificação ou o valor de uma parede muda: os campos da fortificação refazem os alvos.</summary>
        public int FortifyVersion { get; private set; }

        public bool IsFortifyMarked(int x, int y) => GetFortifyTarget(x, y) != 0;

        /// <summary>Material escolhido na marca (valor de <see cref="Fortification"/>); 0 sem marca.</summary>
        public byte GetFortifyTarget(int x, int y) => _fortifyTarget != null && InBounds(x, y) ? _fortifyTarget[y * Width + x] : (byte)0;

        /// <summary>Põe a marca de fortificação com o material escolhido, ou tira com 0 (qualquer célula). Devolve false se nada mudou.</summary>
        public bool SetFortifyTarget(int x, int y, byte target)
        {
            if (!InBounds(x, y) || target != 0 && !Fortification.IsValue(target))
                return false;
            bool marked = target != 0;
            if (_fortifyTarget == null)
            {
                if (!marked)
                    return false;
                _fortifyTarget = new byte[Width * Height];
            }
            int i = y * Width + x;
            if (_fortifyTarget[i] == target)
                return false;
            _fortifyTarget[i] = target;
            if (marked)
            {
                _fortifyMarkedCells.Add(i);
                NoteWorkMark(i);
            }
            else
                _fortifyMarkedCells.Remove(i);
            FortifyVersion++;
            DirtyRender(i);
            return true;
        }

        /// <summary>
        /// O pincel Fortificar aceita a célula para o material <paramref name="target"/>: parede de terra
        /// (<see cref="Fortification.CanFortify"/>) abaixo da superfície, encostada (8 direções) numa célula aberta, de onde a
        /// formiga a alcança, e que ainda não tem esse material. Fundo do túnel, céu, terra ainda fechada e parede já pronta
        /// ficam de fora; desmarcar continua livre.
        /// </summary>
        public bool CanPaintFortify(int x, int y, byte target)
        {
            if (!InBounds(x, y) || !Fortification.IsValue(target) || y > GetSurfaceY(x) ||
                !Fortification.CanFortify(_cells[y * Width + x]) || GetFortify(x, y) == target)
                return false;
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
                if ((dx != 0 || dy != 0) && InBounds(x + dx, y + dy) && _cells[(y + dy) * Width + x + dx] == CellMaterial.Empty)
                    return true;
            return false;
        }

        /// <summary>Valor da fortificação da célula (<see cref="Fortification"/>); 0 sem.</summary>
        public byte GetFortify(int x, int y) => _fortify != null && InBounds(x, y) ? _fortify[y * Width + x] : (byte)0;

        internal byte GetFortifyAt(int index) => _fortify != null ? _fortify[index] : (byte)0;

        /// <summary>
        /// Grava a fortificação de uma parede sólida (0 tira). Não muda a forma nem a navegação. Devolve false se não aceitou
        /// (célula vazia ou valor fora da tabela).
        /// </summary>
        public bool SetFortify(int x, int y, byte value)
        {
            if (!InBounds(x, y) || value > Fortification.MaxValue)
                return false;
            int i = y * Width + x;
            if (value != 0 && _cells[i] == CellMaterial.Empty)
                return false;
            if (_fortify == null)
            {
                if (value == 0)
                    return true;
                _fortify = new byte[Width * Height];
            }
            if (_fortify[i] == value)
                return true;
            FortifiedCount += (value != 0 ? 1 : 0) - (_fortify[i] != 0 ? 1 : 0);
            _fortify[i] = value;
            FortifyVersion++;
            DirtyRender(i);
            return true;
        }

        /// <summary>O material da célula mudou (<see cref="Set"/>): a fortificação some. Devolve o valor que ela tinha.</summary>
        byte ClearFortifyAt(int index)
        {
            if (_fortify == null || _fortify[index] == 0)
                return 0;
            byte value = _fortify[index];
            _fortify[index] = 0;
            FortifiedCount--;
            FortifyVersion++;
            return value;
        }
    }
}
