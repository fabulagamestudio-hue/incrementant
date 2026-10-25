namespace Fabula.Incrementant.World
{
    /// <summary>
    /// Marca de coleta (ferramenta Coletar) da água e da grama do topo da superfície. Água: área onde a água que estiver
    /// ali pode ser buscada pelas formigas; ela escorre, então a marca é do lugar, não do bloco: a célula marcada que secar
    /// volta a valer quando a água voltar (chuva enchendo o laguinho). Grama (<see cref="CellMaterial.Grass"/>): vai junto
    /// da marca comum (<see cref="IsMarked"/>, que acha o bloco para as formigas) e diz que ele é colhido como folha, não
    /// cavado como terra; sai quando o bloco deixa de ser grama. A marca de coleta das plantas é só a marca comum.
    /// </summary>
    public sealed partial class PixelGrid
    {
        // Criado no primeiro uso: a maioria dos mapas não marca água nenhuma.
        bool[] _collectMarked;

        /// <summary>Células com marca de coleta (água e grama).</summary>
        public int CollectMarkedCount { get; private set; }

        /// <summary>Muda quando uma marca de coleta é posta ou tirada (os campos da água refazem as origens).</summary>
        public int CollectMarkVersion { get; private set; }

        /// <summary>A célula tem marca de coleta (água ou grama).</summary>
        public bool IsCollectMarked(int x, int y) => _collectMarked != null && InBounds(x, y) && _collectMarked[y * Width + x];

        /// <summary>A ferramenta Coletar pode pôr a marca de coleta na célula: tem água agora, ou é grama, e não é depósito.</summary>
        public bool CanCollectMark(int x, int y) =>
            (HasWater(x, y) || Get(x, y) == CellMaterial.Grass) && GetStorageRoom(x, y) == StorageKind.None;

        /// <summary>Bloco de grama marcado para colher (a marca comum e a de coleta juntas).</summary>
        public bool IsTurfCollectMarked(int x, int y) => Get(x, y) == CellMaterial.Grass && IsMarked(x, y) && IsCollectMarked(x, y);

        /// <summary>A grama saiu da célula (cavada, colhida, coberta): a marca de coleta dela sai junto.</summary>
        void ClearTurfCollectAt(int index)
        {
            if (_collectMarked == null || !_collectMarked[index])
                return;
            _collectMarked[index] = false;
            CollectMarkedCount--;
            CollectMarkVersion++;
            MarkVersion++;
            DirtyRender(index);
        }

        /// <summary>
        /// Põe ou tira a marca de coleta. Marcar pede <see cref="CanCollectMark"/>; tirar vale sempre. Devolve false
        /// se nada mudou.
        /// </summary>
        public bool SetCollectMarked(int x, int y, bool marked, bool skipPlacementCheck = false)
        {
            if (!InBounds(x, y))
                return false;
            if (_collectMarked == null)
            {
                if (!marked)
                    return false;
                _collectMarked = new bool[Width * Height];
            }
            int i = y * Width + x;
            if (_collectMarked[i] == marked || marked && !skipPlacementCheck && !CanCollectMark(x, y))
                return false;
            _collectMarked[i] = marked;
            CollectMarkedCount += marked ? 1 : -1;
            CollectMarkVersion++;
            MarkVersion++;
            DirtyRender(i);
            return true;
        }
    }
}
