using System.Collections.Generic;
using Fabula.Incrementant.Audio;
using Fabula.Incrementant.Juice;
using Fabula.Incrementant.World;
using UnityEngine;

namespace Fabula.Incrementant.Colony
{
    /// <summary>Valor do reboco gravado na grade (<see cref="PixelGrid.GetLining"/>): o ambiente + 1, 0 = sem reboco. Vai para o save: não renumerar.</summary>
    public static class RoomLining
    {
        /// <summary>Os três modos da área de resíduos têm o mesmo reboco (o de <see cref="PaintRoom.Waste"/>): o valor cabe nos 4 bits do save.</summary>
        public static byte KindOf(PaintRoom room) =>
            (byte)((int)(room == PaintRoom.WasteLeaves || room == PaintRoom.WasteDirt || room == PaintRoom.WasteNutrient ||
                         room == PaintRoom.WasteSoil ? PaintRoom.Waste : room) + 1);

        public static bool TryGetRoom(byte kind, out PaintRoom room)
        {
            room = (PaintRoom)(kind - 1);
            return kind != 0 && kind <= PaintBudget.RoomCount;
        }

        /// <summary>
        /// Ambientes que produzem (REQ-110): fora de sala pronta correm a <see cref="ColonySettings.UnfinishedRoomRate"/>. Os
        /// postos de vigia ficam fora da regra; os demais (depósitos e armazéns) só perdem o bônus de capacidade da árvore.
        /// </summary>
        public static bool Produces(PaintRoom room) =>
            room == PaintRoom.Queen || room == PaintRoom.Nutrient || room == PaintRoom.Nursery || room == PaintRoom.Waste ||
            room == PaintRoom.WasteLeaves || room == PaintRoom.WasteDirt || room == PaintRoom.WasteNutrient || room == PaintRoom.WasteSoil ||
            room == PaintRoom.Dew ||
            room == PaintRoom.Farm || room == PaintRoom.Smelter || room == PaintRoom.Forge || room == PaintRoom.School ||
            room == PaintRoom.Kitchen || room == PaintRoom.Hospital;

        /// <summary>Postos de vigia: na superfície, sem reboco, fora da regra da sala pronta.</summary>
        public static bool IsGuardPost(PaintRoom room) => room == PaintRoom.SoldierPost || room == PaintRoom.SpitterPost;

        /// <summary>Terra que a formiga reboca: pedra, rocha-mãe, plantas, restos e o cogumelo ficam como estão.</summary>
        public static bool CanLine(CellMaterial material) =>
            material == CellMaterial.Dirt || material == CellMaterial.Grass || material == CellMaterial.Sand ||
            material == CellMaterial.Spoil || material == CellMaterial.PackedSpoil || material == CellMaterial.PackedSand ||
            material == CellMaterial.Mud;
    }

    /// <summary>
    /// Salas construídas (REQ-058, decisões do desenvolvedor em 2026-10-22). Os slots são as paredes de terra em contato com o
    /// vão de cada sala pintada, nas 8 direções: piso, teto, lados e quinas em volta da área pintada e a terra dentro dela que
    /// encosta no vão (correção do desenvolvedor no mesmo dia; antes o teto e o que ficava dentro da área eram naturais). A
    /// formiga leva um pixel de terra a cada um e o reboca, e a célula passa a desenhar o bloco do ambiente
    /// (<see cref="PixelGrid.GetLining"/>). Com o reboco completo e nada mais para cavar, o trecho conectado da sala (vizinhança
    /// de 4 lados, como no limite de pintura) fica pronto e o vão desenha o fundo do ambiente (<see cref="PixelGrid.IsRoomFinished"/>).
    /// O vão não perde células. Desde o REQ-110 (2026-12-04) a sala pronta também exige entradas de até
    /// <see cref="ColonySettings.MaxEntranceWidth"/> células, e a sala incompleta produz a <see cref="ColonySettings.UnfinishedRoomRate"/>
    /// (<see cref="RoomRate"/>); o depósito incompleto perde o bônus de capacidade da árvore. O reboco é obra (seção Obra): mesma terra
    /// (pilha de fora ou depósito de construção), mesmo transporte e mesmo encaixe das marcas de construção.
    /// </summary>
    /// <summary>O que falta para um trecho de sala ficar pronto (REQ-110); a dica do mapa mostra o motivo ao jogador.</summary>
    [System.Flags]
    public enum RoomIssue : byte
    {
        None = 0,
        /// <summary>A área pintada ainda não tem vão: falta cavar.</summary>
        NotDug = 1,
        /// <summary>Alguma célula do trecho tem marca de escavação.</summary>
        Digging = 2,
        /// <summary>Paredes em contato com o vão ainda sem reboco.</summary>
        Lining = 4,
        /// <summary>Uma entrada tem mais de <see cref="ColonySettings.MaxEntranceWidth"/> células.</summary>
        WideEntrance = 8,
    }

    public sealed partial class AntColony
    {
        // Slots sem reboco (índice da célula), refeitos quando a pintura, a estrutura ou o reboco mudam.
        readonly HashSet<int> _liningSlots = new HashSet<int>();
        // Varredura das salas: células já vistas e o trecho em curso.
        // Células já vistas na varredura atual: carimbo por célula em vez de HashSet (a varredura visita todas as células das
        // salas a cada rodada em que a estrutura muda; PerformanceGuide).
        int[] _roomSeenStamp;
        int _roomSeenCounter;

        bool RoomSeen(int cell) => _roomSeenStamp[cell] == _roomSeenCounter;

        void MarkRoomSeen(int cell) => _roomSeenStamp[cell] = _roomSeenCounter;
        readonly List<int> _roomPart = new List<int>();
        // Entradas do trecho em curso (células vazias de fora encostadas no vão) e o agrupamento delas (REQ-110).
        readonly HashSet<int> _roomOpenings = new HashSet<int>();
        readonly HashSet<int> _openingSeen = new HashSet<int>();
        readonly List<int> _openingGroup = new List<int>();
        // Motivo de cada trecho incompleto (índice em _roomIssues) por célula; refeitos com a varredura. Só para a dica do mapa.
        readonly Dictionary<int, int> _roomIssueAt = new Dictionary<int, int>();
        readonly List<(RoomIssue issues, int lining)> _roomIssues = new List<(RoomIssue, int)>();
        readonly HashSet<int> _partSlots = new HashSet<int>();
        // Células de sala pronta: as marcadas na grade e as da varredura nova.
        HashSet<int> _finishedRooms = new HashSet<int>();
        HashSet<int> _finishedNext = new HashSet<int>();
        int _liningStructure = -1, _liningMarks = -1, _liningGridVersion = -1;
        // Entradas da última varredura (A3, PerformanceGuide 0.2): blocos com sala e as duas versões de cada um (célula e
        // marca/reboco), versão da pintura, área ativa e ajustes. Se nenhuma mudou, a varredura daria o mesmo resultado.
        readonly List<int> _liningChunks = new List<int>();
        readonly List<int> _liningChunkVersions = new List<int>();
        readonly List<int> _liningChunkMarks = new List<int>();
        int _liningPaint;
        RectInt _liningArea;
        bool _liningPenalty;
        int _liningEntranceWidth;
        // Slots sem reboco que alguma formiga alcança (vizinho caminhável ligado à saída), contados na rodada da obra.
        int _liningReachable;

        /// <summary>
        /// Ritmo da produção na célula (REQ-110): 1 em sala pronta, <see cref="ColonySettings.UnfinishedRoomRate"/> (25%) fora
        /// dela (paredes sem reboco, entrada larga demais ou escavação pendente). Vale para a postura, as crias, os canteiros,
        /// o orvalho, a área de resíduos, a fazenda, a fundição e a forja.
        /// </summary>
        public float RoomRate(int x, int y) => _grid.IsRoomFinished(x, y) ? 1f : UnfinishedRoomRate;

        float RoomRate(int cell) => RoomRate(cell % _grid.Width, cell / _grid.Width);

        /// <summary>Ritmo da postura: a rainha numa sala dela pronta põe no ritmo normal; em sala incompleta ou fora dela, no corte.</summary>
        public float LayRate => QueenInRoom ? RoomRate(Queen.X, Queen.Y) : UnfinishedRoomRate;

        /// <summary>
        /// Por que o trecho de sala na célula não está pronto (REQ-110), da última varredura; <paramref name="lining"/> é o número
        /// de paredes dele ainda sem reboco. <see cref="RoomIssue.None"/> em sala pronta e fora de sala.
        /// </summary>
        public RoomIssue RoomIssuesAt(int x, int y, out int lining)
        {
            lining = 0;
            if (!_grid.InBounds(x, y) || !_roomIssueAt.TryGetValue(_grid.ToIndex(x, y), out int part))
                return RoomIssue.None;
            lining = _roomIssues[part].lining;
            return _roomIssues[part].issues;
        }

        /// <summary>
        /// Ritmo da sala incompleta (<see cref="ColonySettings.UnfinishedRoomRate"/>); 1 desliga a regra. No Fácil e no Aprendiz
        /// vale sempre 1 (pedido do desenvolvedor em 2026-12-11: ambiente não obrigatório, nunca produzindo a 25%).
        /// </summary>
        public float UnfinishedRoomRate => Menu.GameDifficultyScales.RoomRequired(Difficulty) ? _settings.UnfinishedRoomRate : 1f;

        /// <summary>Largura máxima de uma entrada de sala pronta (<see cref="ColonySettings.MaxEntranceWidth"/>).</summary>
        public int MaxEntranceWidth => _settings.MaxEntranceWidth;

        /// <summary>Slots de reboco ainda sem terra.</summary>
        public int LiningPending => _liningSlots.Count;

        /// <summary>A célula é um slot de reboco ainda sem terra (da última rodada de campos).</summary>
        public bool HasLiningSlot(int x, int y) => _grid.InBounds(x, y) && _liningSlots.Contains(_grid.ToIndex(x, y));

        // Célula da sala que já nasce pronta (a primeira sala de folhas do tutorial, REQ-182); -1 = nenhuma. Não vai para o save.
        int _readyRoomCell = -1;

        /// <summary>
        /// Torna pronto o trecho de sala que contém a célula (REQ-182, decisão do desenvolvedor em 2026-12-10: só a primeira sala
        /// de folhas do tutorial): a cada varredura, tudo dentro da área pintada é cavado na hora e o contorno vira parede rebocada,
        /// com uma entrada só (<see cref="ShapeReadyRoom"/>, 2026-12-11). Vale até o fim da sessão (não vai para o save; o reboco
        /// feito, sim).
        /// </summary>
        public void MakeRoomReady(int x, int y)
        {
            if (!_grid.InBounds(x, y) || !_grid.IsAnyRoom(x, y))
                return;
            _readyRoomCell = _grid.ToIndex(x, y);
            _liningArea = default; // força a próxima varredura
            _liningStructure = -1;
        }

        /// <summary>Slots rebocados pelas formigas nesta sessão (não vai para o save).</summary>
        public int CellsLined { get; private set; }

        /// <summary>Obra pedida: marcas de construção mais os slots de reboco que alguma formiga alcança.</summary>
        int BuildWorkCount => _grid.BuildMarkedCount + _liningReachable;

        bool LiningStale =>
            _grid.StructureVersion != _liningStructure || _grid.MarkVersion != _liningMarks || _grid.LiningVersion != _liningGridVersion;

        /// <summary>
        /// Refaz o reboco quando <see cref="LiningStale"/> e alguma entrada da varredura mudou (A3). As versões globais mudam com
        /// qualquer grão caindo em qualquer lugar; a varredura só lê as células das salas e a margem de 1 em volta. Sem mudança
        /// nelas, o resultado seria o mesmo: só as versões avançam, como a varredura faria, e o comportamento não muda.
        /// </summary>
        void RefreshRoomLining()
        {
            if (!LiningStale)
                return;
            if (LiningInputsChanged())
            {
                UpdateRoomLining();
                return;
            }
            _liningStructure = _grid.StructureVersion;
            _liningMarks = _grid.MarkVersion;
            _liningGridVersion = _grid.LiningVersion;
        }

        /// <summary>
        /// Alguma entrada da última varredura mudou. Ela lê as células das salas e a margem de 1 em volta: material, sólido,
        /// superfície e área ativa tocam o bloco (<see cref="PixelGrid.GetChunkVersion"/>, com 1 célula de folga); marca de
        /// escavação e reboco, a versão própria do bloco (<see cref="PixelGrid.GetChunkMarkLiningVersion"/>); a pintura de sala,
        /// a versão global dela, que também pega sala nova num bloco que não tinha sala. O estágio do canteiro não toca nada,
        /// mas não pesa: só a terra fofa tem canteiro, e ela já fica fora dos slots dentro da sala.
        /// </summary>
        bool LiningInputsChanged()
        {
            if (_liningArea.width == 0 || _grid.RoomPaintVersion != _liningPaint || _grid.Active != _liningArea ||
                (UnfinishedRoomRate < 1f) != _liningPenalty || _settings.MaxEntranceWidth != _liningEntranceWidth)
                return true;
            int columns = _grid.ChunkColumns;
            for (int k = 0; k < _liningChunks.Count; k++)
            {
                int c = _liningChunks[k], cx = c % columns, cy = c / columns;
                if (_grid.GetChunkVersion(cx, cy) != _liningChunkVersions[k] || _grid.GetChunkMarkLiningVersion(cx, cy) != _liningChunkMarks[k])
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Célula que pode receber reboco (quem chama confere o contato com o vão): terra (<see cref="RoomLining.CanLine"/>) no
        /// formigueiro, sem marca de escavação (vai virar túnel). Dentro de uma sala, a terra fofa fica de fora: é o canteiro ou
        /// o teto da sala Gotas de Orvalho, que as formigas puseram ali de propósito.
        /// </summary>
        bool IsLiningSlot(int x, int y)
        {
            if (!_grid.InBounds(x, y) || y > _grid.GetSurfaceY(x) || _grid.IsMarked(x, y))
                return false;
            CellMaterial material = _grid.Get(x, y);
            if (!RoomLining.CanLine(material))
                return false;
            return !_grid.IsAnyRoom(x, y) || material != CellMaterial.Spoil && _grid.GetBedStage(x, y) == BedStage.None;
        }

        /// <summary>
        /// Refaz os slots sem reboco e as salas prontas. Varre só os blocos com sala; cada trecho conectado de um ambiente é
        /// visto uma vez. Roda na rodada de campos quando a pintura, a estrutura ou o reboco mudam.
        /// </summary>
        void UpdateRoomLining()
        {
            _liningStructure = _grid.StructureVersion;
            _liningMarks = _grid.MarkVersion;
            _liningGridVersion = _grid.LiningVersion;
            _grid.UnfinishedRoomPenalty = UnfinishedRoomRate < 1f;
            _liningSlots.Clear();
            _roomSeenStamp ??= new int[_grid.Width * _grid.Height];
            _roomSeenCounter++;
            _roomIssueAt.Clear();
            _roomIssues.Clear();
            _finishedNext.Clear();

            int w = _grid.Width;
            RectInt area = _grid.Active;
            _liningArea = area;
            _liningPenalty = _grid.UnfinishedRoomPenalty;
            _liningEntranceWidth = _settings.MaxEntranceWidth;
            _liningPaint = _grid.RoomPaintVersion;
            _liningChunks.Clear();
            _liningChunkVersions.Clear();
            _liningChunkMarks.Clear();
            int cxMin = area.xMin >> PixelGrid.ChunkShift, cxMax = (area.xMax - 1) >> PixelGrid.ChunkShift;
            int cyMin = area.yMin >> PixelGrid.ChunkShift, cyMax = (area.yMax - 1) >> PixelGrid.ChunkShift;
            for (int cy = cyMin; cy <= cyMax; cy++)
            for (int cx = cxMin; cx <= cxMax; cx++)
            {
                if (_grid.GetChunkAnyRoomCount(cx, cy) == 0)
                    continue;
                _liningChunks.Add(cy * _grid.ChunkColumns + cx);
                _liningChunkVersions.Add(_grid.GetChunkVersion(cx, cy));
                _liningChunkMarks.Add(_grid.GetChunkMarkLiningVersion(cx, cy));
                int x0 = Mathf.Max(area.xMin, cx << PixelGrid.ChunkShift);
                int x1 = Mathf.Min(area.xMax, (cx + 1) << PixelGrid.ChunkShift);
                int y0 = Mathf.Max(area.yMin, cy << PixelGrid.ChunkShift);
                int y1 = Mathf.Min(area.yMax, (cy + 1) << PixelGrid.ChunkShift);
                for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++)
                {
                    int i = y * w + x;
                    if (!RoomSeen(i) && PaintBudget.TryGetRoomAt(_grid, x, y, out PaintRoom room))
                        ScanRoomPart(i, room);
                }
            }

            foreach (int i in _finishedRooms)
            {
                if (!_finishedNext.Contains(i))
                    _grid.SetRoomFinished(i % w, i / w, false);
            }
            foreach (int i in _finishedNext)
                _grid.SetRoomFinished(i % w, i / w, true);
            (_finishedRooms, _finishedNext) = (_finishedNext, _finishedRooms);
        }

        /// <summary>
        /// Percorre o trecho conectado do ambiente a partir de <paramref name="start"/>, junta os slots sem reboco em volta do vão
        /// e, se não sobrar nenhum nem marca de escavação no trecho, põe as células dele entre as de sala pronta.
        /// </summary>
        void ScanRoomPart(int start, PaintRoom room)
        {
            int w = _grid.Width;
            _roomPart.Clear();
            _roomPart.Add(start);
            MarkRoomSeen(start);
            _roomOpenings.Clear();
            _partSlots.Clear();
            bool open = false, digging = false;
            for (int head = 0; head < _roomPart.Count; head++)
            {
                int i = _roomPart[head];
                int x = i % w, y = i / w;
                digging |= _grid.IsMarked(x, y);
                if (!_grid.IsSolid(x, y))
                {
                    open = true;
                    for (int k = 0; k < 8; k++)
                    {
                        int nx = x + AntNavigation.Dx[k], ny = y + AntNavigation.Dy[k];
                        // Entrada: célula vazia fora do trecho que encosta no vão (boca de túnel, outra sala, céu).
                        if (_grid.InBounds(nx, ny) && !_grid.IsSolid(nx, ny) && !PaintBudget.IsRoom(_grid, room, nx, ny))
                            _roomOpenings.Add(ny * w + nx);
                        if (_grid.GetLining(nx, ny) != 0 || !IsLiningSlot(nx, ny))
                            continue;
                        _liningSlots.Add(ny * w + nx);
                        _partSlots.Add(ny * w + nx);
                    }
                }
                for (int k = 0; k < 4; k++)
                {
                    int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), ny = y + (k == 2 ? 1 : k == 3 ? -1 : 0);
                    if (!_grid.InBounds(nx, ny))
                        continue;
                    int ni = ny * w + nx;
                    if (!RoomSeen(ni) && PaintBudget.IsRoom(_grid, room, nx, ny))
                    {
                        MarkRoomSeen(ni);
                        _roomPart.Add(ni);
                    }
                }
            }
            if (_readyRoomCell >= 0 && RoomSeen(_readyRoomCell) && _roomPart.Contains(_readyRoomCell))
            {
                ShapeReadyRoom(room);
                foreach (int i in _roomPart)
                    _finishedNext.Add(i);
                return;
            }
            RoomIssue issues = (open ? RoomIssue.None : RoomIssue.NotDug) | (digging ? RoomIssue.Digging : RoomIssue.None) |
                (_partSlots.Count > 0 ? RoomIssue.Lining : RoomIssue.None) | (open && HasWideEntrance() ? RoomIssue.WideEntrance : RoomIssue.None);
            if (issues != RoomIssue.None)
            {
                int index = _roomIssues.Count;
                _roomIssues.Add((issues, _partSlots.Count));
                foreach (int i in _roomPart)
                    _roomIssueAt[i] = index;
                return;
            }
            foreach (int i in _roomPart)
                _finishedNext.Add(i);
        }

        // Contorno e entradas da sala pronta do tutorial (ShapeReadyRoom), reaproveitados entre varreduras.
        readonly HashSet<int> _readyPart = new HashSet<int>();
        readonly HashSet<int> _readyContour = new HashSet<int>();
        readonly HashSet<int> _readyGap = new HashSet<int>();
        readonly List<int> _readyQueue = new List<int>();

        /// <summary>
        /// Dá forma na hora ao trecho da sala pronta do tutorial (<see cref="MakeRoomReady"/>; pedido do desenvolvedor em
        /// 2026-12-11): tudo o que está dentro da área pintada é cavado (menos a rocha-mãe) e o contorno dela (as células de fora
        /// que encostam na área, nas 8 direções) vira parede rebocada, inclusive o túnel que passava por ali, para não sobrar
        /// parede dentro nem vão fora. Fica aberta só a entrada da sala: o grupo de células vazias do contorno mais perto da
        /// saída do formigueiro, com até <see cref="ColonySettings.MaxEntranceWidth"/> células.
        /// </summary>
        void ShapeReadyRoom(PaintRoom room)
        {
            int w = _grid.Width;
            byte kind = RoomLining.KindOf(room);
            _liningSlots.ExceptWith(_partSlots);

            foreach (int i in _roomPart)
            {
                int x = i % w, y = i / w;
                // Planta atrás da terra volta quando ela sai: mais de uma volta até a célula ficar vazia.
                for (int guard = 0; guard < 3 && _grid.IsSolid(x, y) && _grid.Get(x, y) != CellMaterial.Bedrock; guard++)
                    _grid.Set(x, y, CellMaterial.Empty);
                _grid.NoteDug(x, y);
                _grid.SetMarked(x, y, false);
            }

            _readyPart.Clear();
            _readyPart.UnionWith(_roomPart);
            _readyContour.Clear();
            foreach (int i in _roomPart)
            {
                int x = i % w, y = i / w;
                for (int k = 0; k < 8; k++)
                {
                    int nx = x + AntNavigation.Dx[k], ny = y + AntNavigation.Dy[k];
                    if (_grid.InBounds(nx, ny) && !_readyPart.Contains(ny * w + nx))
                        _readyContour.Add(ny * w + nx);
                }
            }

            PickReadyRoomEntrance();

            bool blocked = false;
            foreach (int c in _readyContour)
            {
                int x = c % w, y = c / w;
                if (_readyGap.Contains(c) || _reserved.Contains(c) || y > _grid.GetSurfaceY(x) || _grid.GetLining(x, y) != 0)
                    continue;
                if (!_grid.IsSolid(x, y))
                {
                    // Vão pintado de outro ambiente é dele: a parede não entra lá.
                    if (_grid.IsAnyRoom(x, y))
                        continue;
                    // Formiga no caminho: a parede fecha na próxima varredura, depois que ela sair.
                    if (IsAntAt(x, y))
                    {
                        blocked = true;
                        continue;
                    }
                    _grid.Set(x, y, CellMaterials.ToPacked(CellMaterial.Dirt));
                }
                else if (!RoomLining.CanLine(_grid.Get(x, y)))
                    continue; // pedra e afins já são parede
                else
                    _grid.Set(x, y, CellMaterials.ToPacked(_grid.Get(x, y)), _grid.GetShade(x, y));
                _grid.SetLining(x, y, kind);
            }
            if (blocked)
                _liningArea = default; // força outra varredura até a parede fechar
        }

        /// <summary>
        /// Escolhe a entrada da sala pronta (<see cref="_readyGap"/>): a célula vazia do contorno mais perto da saída do
        /// formigueiro (campo de saída) e as vazias do contorno ligadas a ela, até <see cref="ColonySettings.MaxEntranceWidth"/>.
        /// Sem nenhuma alcançável, fica a primeira vazia achada, para a sala nunca ficar fechada.
        /// </summary>
        void PickReadyRoomEntrance()
        {
            int w = _grid.Width, best = -1, bestDistance = int.MaxValue;
            foreach (int c in _readyContour)
            {
                int x = c % w, y = c / w;
                if (_grid.IsSolid(x, y))
                    continue;
                int d = _exitField.Get(x, y);
                if (d == FlowField.Unreachable)
                    d = int.MaxValue - 1;
                if (d < bestDistance || d == bestDistance && c < best)
                {
                    bestDistance = d;
                    best = c;
                }
            }
            _readyGap.Clear();
            if (best < 0)
                return;
            _readyGap.Add(best);
            _readyQueue.Clear();
            _readyQueue.Add(best);
            int max = Mathf.Max(1, _settings.MaxEntranceWidth);
            for (int head = 0; head < _readyQueue.Count && _readyGap.Count < max; head++)
            {
                int i = _readyQueue[head];
                for (int k = 0; k < 8 && _readyGap.Count < max; k++)
                {
                    int nx = i % w + AntNavigation.Dx[k], ny = i / w + AntNavigation.Dy[k];
                    int ni = ny * w + nx;
                    if (!_grid.InBounds(nx, ny) || !_readyContour.Contains(ni) || _grid.IsSolid(nx, ny) || !_readyGap.Add(ni))
                        continue;
                    _readyQueue.Add(ni);
                }
            }
        }

        /// <summary>
        /// REQ-110 (2026-12-04): as entradas da sala são as células vazias de fora que encostam no vão (<see cref="_roomOpenings"/>),
        /// agrupadas nas 8 direções. Um grupo maior que <see cref="ColonySettings.MaxEntranceWidth"/> é buraco na parede, não
        /// entrada: a sala não fica pronta. O número de entradas não tem limite.
        /// </summary>
        bool HasWideEntrance()
        {
            int w = _grid.Width, max = _settings.MaxEntranceWidth;
            _openingSeen.Clear();
            foreach (int start in _roomOpenings)
            {
                if (!_openingSeen.Add(start))
                    continue;
                _openingGroup.Clear();
                _openingGroup.Add(start);
                for (int head = 0; head < _openingGroup.Count; head++)
                {
                    int i = _openingGroup[head];
                    for (int k = 0; k < 8; k++)
                    {
                        int ni = i + AntNavigation.Dy[k] * w + AntNavigation.Dx[k];
                        int nx = i % w + AntNavigation.Dx[k];
                        if (nx < 0 || nx >= w || !_roomOpenings.Contains(ni) || !_openingSeen.Add(ni))
                            continue;
                        _openingGroup.Add(ni);
                    }
                    if (_openingGroup.Count > max)
                        return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Rodada da obra: as células caminháveis ligadas à saída ao lado de um slot sem reboco viram origem do campo da obra
        /// (as do slot já reservado, só da fila de espera). Conta os slots alcançáveis, que entram na obra pedida. O reboco é
        /// construção como a obra marcada e vem antes das automatizações (canteiros, teto do orvalho, área de resíduos,
        /// abastecimento dos depósitos): decisão do desenvolvedor em 2026-10-22, depois de a sala não ser rebocada em jogo
        /// quando esperava por elas.
        /// </summary>
        void AddLiningSources()
        {
            _liningReachable = 0;
            int w = _grid.Width;
            foreach (int slot in _liningSlots)
            {
                int x = slot % w, y = slot / w;
                bool reserved = _reserved.Contains(slot);
                bool reachable = false;
                for (int k = 0; k < 8; k++)
                {
                    int nx = x + AntNavigation.Dx[k], ny = y + AntNavigation.Dy[k];
                    if (!_walkability.IsWalkable(nx, ny) || _grid.IsSolid(nx, ny) || _exitField.Get(nx, ny) == FlowField.Unreachable)
                        continue;
                    reachable = true;
                    if (!reserved)
                        _buildSources.Add(ny * w + nx);
                    _siteSources.Add(ny * w + nx);
                }
                if (reachable)
                    _liningReachable++;
            }
        }

        /// <summary>Slot sem reboco e livre: a formiga com terra ao lado dele pode rebocá-lo.</summary>
        bool IsLiningOpen(int x, int y)
        {
            if (!_grid.InBounds(x, y))
                return false;
            int i = _grid.ToIndex(x, y);
            return _liningSlots.Contains(i) && !_reserved.Contains(i) && _grid.GetLining(x, y) == 0 && IsLiningSlot(x, y);
        }

        /// <summary>Ambiente do reboco do slot: o da própria célula (parede dentro da área pintada) ou o do vão que encosta nela.</summary>
        byte LiningKindAt(int x, int y)
        {
            if (PaintBudget.TryGetRoomAt(_grid, x, y, out PaintRoom room))
                return RoomLining.KindOf(room);
            for (int k = 0; k < 8; k++)
            {
                int rx = x + AntNavigation.Dx[k], ry = y + AntNavigation.Dy[k];
                if (!_grid.IsSolid(rx, ry) && PaintBudget.TryGetRoomAt(_grid, rx, ry, out room))
                    return RoomLining.KindOf(room);
            }
            return 0;
        }

        /// <summary>Reboca o slot reservado pela formiga com o pixel de cima da carga; se ele deixou de valer, ela segue com a terra.</summary>
        void FinishLining(Ant ant)
        {
            int x = ant.DigX, y = ant.DigY;
            if (ant.Carried == CellMaterial.GlowMushroom || !_grid.InBounds(x, y) || !_liningSlots.Contains(_grid.ToIndex(x, y)) ||
                _grid.GetLining(x, y) != 0 || !IsLiningSlot(x, y))
                return;
            byte kind = LiningKindAt(x, y);
            if (kind == 0)
                return;
            _grid.Set(x, y, CellMaterials.ToPacked(ant.Carried), ant.CarriedShade);
            _grid.SetLining(x, y, kind);
            CellsLined++;
            Emit(SfxId.Build, x, y);
            EmitFx(FxId.Build, x, y, ant.Carried);
            ant.DropTop();
            ant.State = ant.CarriedCount > 0 ? AntState.Hauling : AntState.Idle;
        }
    }
}
