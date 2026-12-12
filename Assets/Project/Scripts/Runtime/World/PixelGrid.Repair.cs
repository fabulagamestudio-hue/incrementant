namespace Fabula.Incrementant.World
{
    /// <summary>
    /// Marca do pincel Reparar (pedido do desenvolvedor em 2026-10-26): área onde as formigas levam areia aos blocos com dano
    /// (<see cref="GetDamage"/>) para zerá-lo. É do lugar, não do bloco, como a marca de coleta da água: vale para o bloco que
    /// for danificado depois de marcado e fica quando o bloco é reparado ou some.
    /// </summary>
    public sealed partial class PixelGrid
    {
        // Criado no primeiro uso: a maioria dos mapas não marca reparo nenhum.
        bool[] _repairMarked;

        /// <summary>Células com marca de reparo.</summary>
        public int RepairMarkedCount { get; private set; }

        /// <summary>
        /// Muda quando uma marca de reparo é posta ou tirada, ou quando uma célula marcada ganha ou perde o dano (não a cada
        /// golpe): os campos do reparo refazem os alvos.
        /// </summary>
        public int RepairVersion { get; private set; }

        /// <summary>A célula tem marca de reparo.</summary>
        public bool IsRepairMarked(int x, int y) => _repairMarked != null && InBounds(x, y) && _repairMarked[y * Width + x];

        /// <summary>Põe ou tira a marca de reparo (qualquer célula). Devolve false se nada mudou.</summary>
        public bool SetRepairMarked(int x, int y, bool marked)
        {
            if (!InBounds(x, y))
                return false;
            if (_repairMarked == null)
            {
                if (!marked)
                    return false;
                _repairMarked = new bool[Width * Height];
            }
            int i = y * Width + x;
            if (_repairMarked[i] == marked)
                return false;
            _repairMarked[i] = marked;
            if (marked)
                NoteWorkMark(i);
            RepairMarkedCount += marked ? 1 : -1;
            RepairVersion++;
            DirtyRender(i);
            return true;
        }

        /// <summary>A célula ganhou ou perdeu o dano: se está marcada para reparo, os alvos do reparo mudaram.</summary>
        void NoteRepairTarget(int index)
        {
            if (_repairMarked != null && _repairMarked[index])
                RepairVersion++;
        }
    }
}
