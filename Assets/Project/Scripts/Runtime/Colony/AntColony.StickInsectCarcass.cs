using System.Collections.Generic;
using Fabula.Incrementant.Audio;
using Fabula.Incrementant.World;
using UnityEngine;

namespace Fabula.Incrementant.Colony
{
    /// <summary>
    /// Corpo do bicho-pau morto (REQ-133, REQ-137, REQ-138): fica deitado no chão (ou, morto no cerco, metido no túnel como
    /// estava, REQ-139) como uma entidade (<see cref="StickInsectCorpse"/>), não como células da grade, e as formigas que
    /// retiram corpos o desmontam peça por
    /// peça, como os cupins mortos (<see cref="AntState.Dismembering"/>): cada mordida arranca uma peça, que a formiga leva
    /// como serapilheira (<see cref="CellMaterial.Litter"/>) ao depósito dela ou à fornalha. Sem nenhum desses destinos, o
    /// corpo espera no chão (documento 52, item 7). Antes de 2026-12-06 o corpo eram ~60 células de serapilheira sob o
    /// desenho, que nunca coincidiam com ele (pedido do desenvolvedor: a diferença entre a célula e a criatura).
    /// </summary>
    public sealed partial class AntColony
    {
        /// <summary>Corpo do bicho-pau no chão, ou null. Vai para o save (versão 45).</summary>
        public StickInsectCorpse StickCorpse { get; private set; }

        // O destino da serapilheira de antes: quando muda, o campo até o corpo é refeito.
        bool _stickCorpseWanted;

        /// <summary>A serapilheira do corpo tem para onde ir: vaga no depósito dela ou fornalha pedindo combustível.</summary>
        bool StickCorpseWanted => DepotFree(StorageKind.Litter) > 0 || SmelterWantsFuel;

        /// <summary>Peças do corpo que dá para tirar agora (todas, se a serapilheira tem destino; senão nenhuma).</summary>
        int StickCorpsePiecesAvailable =>
            StickCorpse != null && StickCorpse.PiecesLeft > 0 && _stickCorpseWanted ? StickCorpse.PiecesLeft : 0;

        /// <summary>
        /// Deita o corpo onde ele morreu (no cerco, fica no túnel como estava). Um corpo anterior ainda no chão soma as peças
        /// que restavam a este (não some com o que tinha).
        /// </summary>
        void LayStickInsectCorpse(StickInsect insect)
        {
            int pieces = RaidSettings.StickInsectCorpsePieces;
            int litter = RaidSettings.StickInsectLitterCells;
            if (pieces <= 0 || litter <= 0)
                return;
            StickInsectCorpse old = StickCorpse;
            StickCorpse = new StickInsectCorpse
            {
                X = insect.X,
                Direction = insect.Direction >= 0 ? 1 : -1,
                FeetY = insect.FeetY,
                Pieces = pieces,
                PiecesLeft = pieces,
                Litter = litter,
                HeadS = insect.HeadS,
            };
            if (insect.Sieging)
                LayInTunnel(StickCorpse, insect);
            if (old != null && old.PiecesLeft > 0)
                StickCorpse.Litter += old.LitterLeft;
            _raidDirty = true;
        }

        /// <summary>
        /// Morto no cerco: o corpo fica no túnel, mas a parte que estava em pé sobre o chão desce até ele (o começo do caminho
        /// cai para a linha das patas). A cabeça fica onde estava no túnel.
        /// </summary>
        static void LayInTunnel(StickInsectCorpse corpse, StickInsect insect)
        {
            corpse.DivePath.AddRange(insect.DivePath);
            Vector2 start = corpse.DivePath[0];
            float before = Vector2.Distance(start, corpse.DivePath[1]);
            corpse.DivePath[0] = new Vector2(start.x, insect.FeetY + 1f);
            float after = Vector2.Distance(corpse.DivePath[0], corpse.DivePath[1]);
            corpse.HeadS = Mathf.Max(0f, insect.HeadS - (before - after));
        }

        /// <summary>A cada passo: o destino da serapilheira mudou (depósito encheu, fornalha pediu) refaz o campo até o corpo.</summary>
        void TickStickCorpse()
        {
            bool wanted = StickCorpse != null && StickCorpseWanted;
            if (wanted == _stickCorpseWanted)
                return;
            _stickCorpseWanted = wanted;
            _raidDirty = true;
        }

        /// <summary>Colunas que o corpo deitado ocupa (o comprimento do bicho-pau, centrado nele), dentro da área ativa.</summary>
        void StickCorpseColumns(out int first, out int last)
        {
            RectInt area = _grid.Active;
            int length = RaidSettings.StickInsectSize.x;
            first = Mathf.Max(area.xMin, Mathf.FloorToInt(StickCorpse.X - length * 0.5f));
            last = Mathf.Min(area.xMax - 1, first + length - 1);
        }

        /// <summary>
        /// Origens do campo até o corpo: a célula logo acima do piso do mundo em cada coluna dele ou, no túnel, as células em
        /// volta do corpo.
        /// </summary>
        void CollectStickCorpseSources()
        {
            int pieces = StickCorpsePiecesAvailable;
            if (pieces <= 0)
                return;
            _corpsePieces += pieces;
            if (StickCorpse.InTunnel)
            {
                int samples = Mathf.CeilToInt(StickInsectBody.BodyLength);
                for (int i = 0; i <= samples; i++)
                {
                    Vector2 p = StickCorpse.TunnelPoint(i / (float)samples);
                    int px = Mathf.FloorToInt(p.x), py = Mathf.FloorToInt(p.y);
                    for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++)
                        AddRaidSource(px + dx, py + dy);
                }
                return;
            }
            StickCorpseColumns(out int first, out int last);
            for (int x = first; x <= last; x++)
                AddRaidSource(x, _grid.GetSurfaceY(x) + 1);
        }

        /// <summary>
        /// A formiga em (<paramref name="x"/>, <paramref name="y"/>) alcança o corpo: na faixa dele, rente ao piso, ou, no
        /// túnel, a até 2 células de um ponto dele.
        /// </summary>
        bool StickCorpseNear(int x, int y)
        {
            if (StickCorpsePiecesAvailable <= 0)
                return false;
            if (StickCorpse.InTunnel)
            {
                int samples = Mathf.CeilToInt(StickInsectBody.BodyLength);
                for (int i = 0; i <= samples; i++)
                {
                    Vector2 p = StickCorpse.TunnelPoint(i / (float)samples);
                    if (Mathf.Abs(Mathf.FloorToInt(p.x) - x) <= 2 && Mathf.Abs(Mathf.FloorToInt(p.y) - y) <= 2)
                        return true;
                }
                return false;
            }
            StickCorpseColumns(out int first, out int last);
            return x >= first - 1 && x <= last + 1 && Mathf.Abs(y - (_grid.GetSurfaceY(x) + 1)) <= 2;
        }

        /// <summary>
        /// Arranca a próxima peça (das pontas para o centro: a ordem é do desenho) e a põe na boca como serapilheira, quanto
        /// ela rende (<see cref="StickInsectCorpse.LitterOf"/>). A última peça tira o corpo do chão.
        /// </summary>
        bool TakeStickCorpsePiece(Ant ant)
        {
            StickInsectCorpse corpse = StickCorpse;
            if (corpse == null || corpse.PiecesLeft <= 0)
                return false;
            int piece = corpse.PiecesTaken;
            int litter = corpse.LitterOf(piece);
            for (int i = 0; i < litter; i++)
                ant.PickUp(CellMaterial.Litter, 128);
            corpse.PiecesLeft--;
            ant.StickPiece = piece;
            ant.StickPieces = corpse.Pieces;
            Emit(SfxId.Crumble, ant.X, ant.Y);
            if (corpse.PiecesLeft <= 0)
            {
                StickCorpse = null;
                _stickCorpseWanted = false;
            }
            _raidDirty = true;
            return litter > 0;
        }

        /// <summary>
        /// Restaura o corpo de um save (versão 45). A linha das patas sai do piso do mundo na coluna do centro. Morto no cerco
        /// (versão 46), <paramref name="divePath"/> e <paramref name="headS"/> o põem de volta no túnel.
        /// </summary>
        public void RestoreStickCorpse(bool has, float x, int direction, int pieces, int piecesLeft, int litter,
                                       IReadOnlyList<Vector2> divePath = null, float headS = 0f)
        {
            StickCorpse = null;
            _stickCorpseWanted = false;
            if (!has || pieces <= 0 || piecesLeft <= 0 || litter <= 0)
                return;
            RectInt area = _grid.Active;
            int column = Mathf.Clamp(Mathf.FloorToInt(x), area.xMin, area.xMax - 1);
            StickCorpse = new StickInsectCorpse
            {
                X = x,
                Direction = direction >= 0 ? 1 : -1,
                FeetY = _grid.GetSurfaceY(column) + 1,
                Pieces = pieces,
                PiecesLeft = Mathf.Min(piecesLeft, pieces),
                Litter = litter,
                HeadS = Mathf.Max(0f, headS),
            };
            if (divePath != null && divePath.Count >= 2)
                StickCorpse.DivePath.AddRange(divePath);
            _raidDirty = true;
        }

        /// <summary>
        /// Saves 42 a 44 deitavam o corpo como células de serapilheira (de folha solta na 43): as que ainda são do corpo saem
        /// do chão e viram um corpo inteiro no meio delas, com as peças na proporção das células que restavam.
        /// </summary>
        public void RestoreStickCarcass(int[] cells)
        {
            if (cells == null || cells.Length == 0)
                return;
            int size = _grid.Width * _grid.Height, found = 0, minX = int.MaxValue, maxX = int.MinValue;
            foreach (int index in cells)
            {
                if (index < 0 || index >= size)
                    continue;
                int x = index % _grid.Width, y = index / _grid.Width;
                CellMaterial material = _grid.Get(x, y);
                if (material != CellMaterial.Litter && material != CellMaterial.FallenLeaf)
                    continue;
                _grid.Set(x, y, CellMaterial.Empty, 0);
                found++;
                minX = Mathf.Min(minX, x);
                maxX = Mathf.Max(maxX, x);
            }
            int pieces = RaidSettings.StickInsectCorpsePieces, litter = RaidSettings.StickInsectLitterCells;
            if (found == 0 || pieces <= 0 || litter <= 0)
                return;
            int left = Mathf.Clamp(Mathf.CeilToInt(found * pieces / (float)litter), 1, pieces);
            RestoreStickCorpse(true, (minX + maxX + 1) * 0.5f, 1, pieces, left, litter);
        }
    }
}
